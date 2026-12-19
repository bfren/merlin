// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Merlin.Domain;
using Merlin.Replies;
using Merlin.Routes;
using Merlin.Routes.Matching;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Primitives;
using Wrap;
using Wrap.Extensions;

namespace Merlin;

public sealed partial class App
{
	/// <summary>
	/// Create the delegate that handles every request, with what the requests share built once.
	/// </summary>
	/// <param name="logger">Application logger.</param>
	/// <returns>A delegate that calls <see cref="Adapter"/>.</returns>
	private RequestDelegate CreateAdapter(ILogger logger)
	{
		var shared = new ReqShared(logger, Router, Json);
		return ctx => Adapter(ctx, shared);
	}

	/// <summary>
	/// Handle one request: match it against the routes, run the handler and write its reply.
	/// </summary>
	/// <remarks>
	/// An exception thrown while matching the request (e.g. by a param type's parser) or by the handler becomes a failure
	/// (see <see cref="GetRoute"/> and <see cref="GetReply"/>). A failure from the handler, or from writing its reply, is
	/// handled by <see cref="ReplaceWithErrorAsync"/>, whatever its kind: a <see cref="FailureKind.Cancelled"/> failure is
	/// no exception. A request whose client has gone (<see cref="HttpContext.RequestAborted"/> is cancelled) is not logged
	/// and gets no reply, whether the client goes before or during the write. A HEAD request gets the headers without
	/// the body.
	/// </remarks>
	/// <param name="ctx">HTTP context of the request.</param>
	/// <param name="shared">The application's logger, router and JSON options.</param>
	/// <returns>A task that completes when the request has been handled.</returns>
	private async Task Adapter(HttpContext ctx, ReqShared shared)
	{
		// headers set before Merlin ran (e.g. by CORS), put back if the reply fails: usually none, so nothing is copied
		var before = ctx.Response.Headers.Count == 0
			? null
			: ctx.Response.Headers.ToArray();

		// use Router to match request against registered routes
		var method = Method.StandardOrWrap(ctx.Request.Method);
		var path = ctx.Request.Path.Value ?? "/";
		var reply = GetRoute(method, path) switch
		{
			Ok<RouteMatch>(var route) =>
				await GetReply(route, ctx, shared),

			Failure f =>
				f
		};

		// a client that has gone is not an error, nobody is there to read a reply
		if (ctx.RequestAborted.IsCancellationRequested)
		{
			return;
		}

		// HEAD requires no body
		if (method == Method.Head)
		{
			ctx.Response.Body = Stream.Null;
		}

		// write reply to the HTTP response
		// (pattern matching rather than BindAsync, so a request allocates no closures)
		var written = reply switch
		{
			Ok<Reply>(var r) =>
				await r.WriteAsync(ctx.Response, Json, ctx.RequestAborted),

			Failure f =>
				f
		};

		// the same rule again: a client that goes part way through the write is not an error either
		if (written is not Failure failure || ctx.RequestAborted.IsCancellationRequested)
		{
			return;
		}

		// log and replace the reply with the write error
		await ReplaceWithErrorAsync(reply, ctx, shared.Logger, failure, before);
	}

	/// <summary>
	/// Match the request against the routes.
	/// </summary>
	/// <remarks>
	/// Anything thrown while matching (e.g. by a param type's parser) is caught and returned as a failure holding the
	/// exception, so it is logged and replaced with an error reply rather than escaping to Kestrel.
	/// A thrown parser exception is not treated as no match, so other routes are not tried.
	/// </remarks>
	/// <param name="method">HTTP method of the request.</param>
	/// <param name="path">Path of the request.</param>
	/// <returns>
	/// The router's match (a matched route, or a 404 or 405), or a failure holding the exception that was thrown.
	/// </returns>
	private Result<RouteMatch> GetRoute(Method method, string path)
	{
		try
		{
			return Router.Match(method, path);
		}
		catch (Exception ex)
		{
			return MatchError(ex);
		}
	}

	/// <summary>
	/// Get the reply for a route match: the handler's result for a matched route, or the router's 404 or 405 reply
	/// (with the router's hooks around it, if it has any).
	/// </summary>
	/// <remarks>
	/// Anything thrown by the handler is caught and returned as a failure holding the exception, so it is logged and
	/// replaced with an error reply rather than escaping to Kestrel.
	/// </remarks>
	/// <param name="route">Route match from <see cref="GetRoute"/>.</param>
	/// <param name="ctx">HTTP context of the request.</param>
	/// <param name="shared">The application's logger, router and JSON options, passed to the handler's <see cref="Req"/>.</param>
	/// <returns>The reply, the handler's failure, or a failure holding the exception that was thrown.</returns>
	private async ValueTask<Result<Reply>> GetReply(RouteMatch route, HttpContext ctx, ReqShared shared)
	{
		// caught apart from GetRoute, so the log says which failed; building the Req can't throw, so anything caught here
		// came from a handler or hook (#5, #32)
		try
		{
			return route switch
			{
				Matched m =>
					(new Req(ctx, shared, m.Values), m.Handler) switch
					{
						(Req req, Handler h) =>
							h(req),

						(Req req, HandlerAsync h) =>
							await h(req)
					},

				// no route matched, but the router's hooks still run
				MethodNotAllowed or NotFound when Router.Unmatched is Some<HandlerAsync>(var h) =>
					await h(new(ctx, shared, RouteValuesDictionary.Empty)),

				MethodNotAllowed n =>
					Reply.MethodNotAllowed(n.Allowed),

				NotFound =>
					NotFoundReply
			};
		}
		catch (Exception ex)
		{
			return HandlerError(ex);
		}
	}

	/// <summary>
	/// The reply for a path no route matches, shared because replies are immutable.
	/// </summary>
	private static readonly Result<Reply> NotFoundReply =
		Reply.NotFound();

	/// <summary>
	/// Log a failure, then write an error reply (<see cref="Reply.Error"/>) in place of the reply, if it can still be
	/// replaced.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Nothing here throws: the logger is called through <see cref="Wrap.Extensions.LoggerExtensions.TryLog"/>,
	/// <see cref="Reply.Error"/> doesn't throw, and <see cref="Reply.WriteAsync"/> returns anything thrown as a failure.
	/// </para>
	/// <para>
	/// If the response has started, it can't be replaced: a handler that wrote the body itself keeps what it sent, but
	/// a reply that failed part way is aborted, so the client sees a broken connection rather than a clean, cut-off body.
	/// If the failed reply left bytes in the body writer without flushing them, they can't be taken back and would be
	/// sent ahead of the error reply, so the request is aborted instead. Otherwise the headers are put back as they were
	/// before Merlin ran (so a header set by middleware, such as CORS, keeps its value even if the failed reply replaced
	/// it) and the error reply is written, with its own status and headers; a failure writing it is logged
	/// too, unless the client has gone.
	/// </para>
	/// </remarks>
	/// <param name="original">The handler's result: a reply that failed to write, or the handler's own failure.</param>
	/// <param name="ctx">HTTP context of the request.</param>
	/// <param name="logger">Application logger.</param>
	/// <param name="failure">Failure from the handler or from writing its reply.</param>
	/// <param name="before">The response headers when Merlin started, or null if there were none.</param>
	/// <returns>A task that completes when the failure has been handled.</returns>
	private async Task ReplaceWithErrorAsync(Result<Reply> original, HttpContext ctx, ILogger logger, Failure failure, KeyValuePair<string, StringValues>[]? before)
	{
		logger.TryLog(failure);

		// a started response can't be replaced: abort a reply that failed part way, so it doesn't end cleanly
		if (ctx.Response.HasStarted)
		{
			if (original is Ok<Reply>)
			{
				ctx.Abort();
			}

			return;
		}

		// unflushed bytes from the failed reply would go out ahead of the error reply, making a broken body
		var writer = ctx.Response.BodyWriter;
		if (writer.CanGetUnflushedBytes && writer.UnflushedBytes > 0)
		{
			ctx.Abort();
			return;
		}

		if (Reply.Error(failure) is not Ok<Reply>(var error))
		{
			return;
		}

		// put the headers back as they were before Merlin ran (e.g. CORS);
		// the error reply sets its own status and headers when it is written
		ctx.Response.Headers.Clear();
		foreach (var (name, value) in before ?? [])
		{
			ctx.Response.Headers[name] = value;
		}

		// attempt to write the error reply
		var written = await error.WriteAsync(ctx.Response, Json, ctx.RequestAborted);
		if (written is Failure f && !ctx.RequestAborted.IsCancellationRequested)
		{
			logger.TryLog(f);
		}
	}

	[Failure("An exception occurred while matching the route.")]
	private static partial Failure MatchError(Exception ex);

	/// <summary>
	/// Create the failure for an exception thrown by a handler or hook, shared with the <c>ErrorPages</c> hook so both log the same.
	/// </summary>
	/// <param name="ex">Exception that was thrown.</param>
	/// <returns>A failure holding <paramref name="ex"/>.</returns>
	[Failure("An exception occurred while handling the request.")]
	internal static partial Failure HandlerError(Exception ex);
}
