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
	/// A failure from the handler, or from writing its reply, is logged and replaced with an error reply
	/// (<see cref="Reply.Error"/>), unless the response has already started. An exception thrown while matching the request
	/// (e.g. by a param type's parser) or by the handler becomes a failure too (see <see cref="GetRoute"/> and
	/// <see cref="GetReply"/>). A cancelled request
	/// (a <see cref="FailureKind.Cancelled"/> failure, or a client that has gone) is not logged and gets no reply.
	/// A HEAD request gets the headers without the body. Nothing thrown while handling a failure escapes: a logger that
	/// throws is ignored, and <see cref="Reply.Error"/> doesn't throw.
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

			Failure matchFailure =>
				matchFailure
		};

		// a cancelled request is not an error, nobody is there to read a reply
		if (reply.IsCancelled() || ctx.RequestAborted.IsCancellationRequested)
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
				await Write(r),

			Failure f =>
				f
		};

		// if the reply was written successfully, we're done
		if (written is not Failure writeFailure)
		{
			return;
		}

		// log the failure, then stop if the response has started or no error reply can be built
		TryLog(writeFailure);
		if (ctx.Response.HasStarted || Reply.Error(writeFailure) is not Ok<Reply>(var error))
		{
			return;
		}

		// replace the failed reply with an error reply, and log any further failure from writing it
		ctx.Response.Clear();
		if (await Write(error) is Failure errorFailure)
		{
			TryLog(errorFailure);
		}

		// write a reply to this request's response with the app's JSON options, stopping if the client goes;
		// WriteAsync returns anything thrown as a failure, so this doesn't throw
		// (a local function called directly, not a delegate, so it allocates no closure)
		Task<Result<bool>> Write(Reply reply) =>
			reply.WriteAsync(ctx.Response, Json, ctx.RequestAborted);

		// log a failure unless the client has gone: a write that fails because the request was aborted is a
		// cancelled request, not an error (see the check above), and anything the logger throws is ignored
		void TryLog(Failure failure)
		{
			if (!ctx.RequestAborted.IsCancellationRequested)
			{
				logger.TryLog(failure);
			}
		}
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
					(new Req(ctx, logger, m.Values, Json), m.Handler) switch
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

	[Failure("An exception occurred while matching the route.")]
	private static partial Failure MatchError(Exception ex);

	[Failure("An exception occurred while handling the request.")]
	private static partial Failure HandlerError(Exception ex);
}
