// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.IO;
using System.Threading.Tasks;
using Merlin.Domain;
using Merlin.Extensions;
using Merlin.Replies;
using Merlin.Routes;
using Merlin.Routes.Matching;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Wrap;

namespace Merlin;

public sealed partial class App
{
	/// <summary>
	/// Handle one request: match it against the routes, run the handler and write its reply.
	/// </summary>
	/// <remarks>
	/// An exception thrown while matching the request (e.g. by a param type's parser) or by the handler becomes a failure
	/// (see <see cref="GetRoute"/> and <see cref="GetReply"/>). A failure from the handler, or from writing its reply, is
	/// handled by <see cref="ReplaceWithErrorAsync"/>. A cancelled request (a <see cref="FailureKind.Cancelled"/> failure,
	/// or a client that has gone) is not logged and gets no reply, whether it is cancelled before or during the write.
	/// A HEAD request gets the headers without the body.
	/// </remarks>
	/// <param name="ctx">HTTP context of the request.</param>
	/// <param name="logger">Application logger.</param>
	/// <returns>A task that completes when the request has been handled.</returns>
	private async Task Adapter(HttpContext ctx, ILogger logger)
	{
		// use Router to match request against registered routes
		var method = Method.StandardOrWrap(ctx.Request.Method);
		var path = ctx.Request.Path.Value ?? "/";
		var reply = GetRoute(method, path) switch
		{
			Ok<RouteMatch>(var route) =>
				await GetReply(route, ctx, logger),

			Failure f =>
				f
		};

		// a cancelled request is not an error, nobody is there to read a reply
		if (IsCancelled(reply, ctx))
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

		// the same rule again: a write cancelled part way through is not an error either
		if (written is not Failure failure || IsCancelled(written, ctx))
		{
			return;
		}

		// log and replace the reply with the write error
		await ReplaceWithErrorAsync(reply, ctx, logger, failure);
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
	/// Get the reply for a route match: the handler's result for a matched route, or the router's 404 or 405 reply.
	/// </summary>
	/// <remarks>
	/// Anything thrown by the handler is caught and returned as a failure holding the exception, so it is logged and
	/// replaced with an error reply rather than escaping to Kestrel.
	/// </remarks>
	/// <param name="route">Route match from <see cref="GetRoute"/>.</param>
	/// <param name="ctx">HTTP context of the request.</param>
	/// <param name="logger">Application logger, passed to the handler's <see cref="Req"/>.</param>
	/// <returns>The reply, the handler's failure, or a failure holding the exception that was thrown.</returns>
	private async ValueTask<Result<Reply>> GetReply(RouteMatch route, HttpContext ctx, ILogger logger)
	{
		try
		{
			return route switch
			{
				Matched m =>
					(new Req(ctx, logger, Router, m.Values, Json), m.Handler) switch
					{
						(Req req, Handler h) =>
							h(req),

						(Req req, HandlerAsync h) =>
							await h(req)
					},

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

#pragma warning disable IDE0001 // the short name is ambiguous with Microsoft.Extensions.Logging.LoggerExtensions
	/// <summary>
	/// Log a failure, then write an error reply (<see cref="Reply.Error"/>) in place of the reply, if it can still be
	/// replaced.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Nothing here throws: the logger is called through <see cref="Extensions.LoggerExtensions.TryLog"/>,
	/// <see cref="Reply.Error"/> doesn't throw, and <see cref="Reply.WriteAsync"/> returns anything thrown as a failure.
	/// </para>
	/// <para>
	/// If the response has started, what has been sent is kept. If the failed reply left bytes in the body writer
	/// without flushing them, they can't be taken back and would be sent ahead of the error reply, so the request is
	/// aborted instead. Otherwise the headers the failed reply set are removed (headers set before Merlin ran, such as
	/// CORS, are kept) and the error reply is written, with its own status and headers; a failure writing it is logged
	/// too, unless the client has gone.
	/// </para>
	/// </remarks>
	/// <param name="original">The handler's result: a reply that failed to write, or the handler's own failure.</param>
	/// <param name="ctx">HTTP context of the request.</param>
	/// <param name="logger">Application logger.</param>
	/// <param name="failure">Failure from the handler or from writing its reply.</param>
	/// <returns>A task that completes when the failure has been handled.</returns>
#pragma warning restore IDE0001
	private async Task ReplaceWithErrorAsync(Result<Reply> original, HttpContext ctx, ILogger logger, Failure failure)
	{
		logger.TryLog(failure);

		// what has already been sent stays sent
		if (ctx.Response.HasStarted)
		{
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

		// take off the headers the failed reply set, keeping any set before Merlin ran (e.g. CORS);
		// the error reply sets its own status and headers when it is written
		if (original is Ok<Reply>(var failed))
		{
			foreach (var name in failed.Headers.Keys)
			{
				_ = ctx.Response.Headers.Remove(name);
			}
		}

		// attempt to write the error reply
		var written = await error.WriteAsync(ctx.Response, Json, ctx.RequestAborted);
		if (written is Failure f && !IsCancelled(written, ctx))
		{
			logger.TryLog(f);
		}
	}

	/// <summary>
	/// Check whether a request has been cancelled: the result is a <see cref="FailureKind.Cancelled"/> failure, or the
	/// client has gone.
	/// </summary>
	/// <typeparam name="T">Result value type.</typeparam>
	/// <param name="result">Result of a step in handling the request.</param>
	/// <param name="ctx">HTTP context of the request.</param>
	/// <returns><see langword="true"/> if the request has been cancelled.</returns>
	private static bool IsCancelled<T>(Result<T> result, HttpContext ctx) =>
		result.IsCancelled() || ctx.RequestAborted.IsCancellationRequested;

	[Failure("An exception occurred while matching the route.")]
	private static partial Failure MatchError(Exception ex);

	[Failure("An exception occurred while handling the request.")]
	private static partial Failure HandlerError(Exception ex);
}
