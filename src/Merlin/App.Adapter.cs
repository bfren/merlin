// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.IO;
using System.Threading.Tasks;
using Merlin.Domain;
using Merlin.Extensions;
using Merlin.Replies;
using Merlin.Routing;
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
	/// (e.g. by a param type's parser) or by the handler becomes a failure too (see <see cref="GetReply"/>). A cancelled request
	/// (a <see cref="FailureKind.Cancelled"/> failure, or a client that has gone) is not logged and gets no reply.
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
		var reply = await GetReply(method, path, ctx, logger);

		// a cancelled request is not an error, nobody is there to read a reply
		if ((reply is Failure f && f.Kind == FailureKind.Cancelled) || ctx.RequestAborted.IsCancellationRequested)
		{
			return;
		}

		// HEAD requires no body
		if (method == Method.Head)
		{
			ctx.Response.Body = Stream.Null;
		}

		// write reply to the HTTP response and log any Failure values
		// (pattern matching rather than BindAsync, so a request allocates no closures)
		var written = reply switch
		{
			Ok<Reply>(var r) =>
				await r.WriteAsync(ctx.Response, Json, ctx.RequestAborted),

			Failure handlerFailure =>
				handlerFailure
		};

		if (written is Failure failed)
		{
			logger.Log(failed);
			if (!ctx.Response.HasStarted && Reply.Error(failed) is Ok<Reply>(var error))
			{
				_ = await error.WriteAsync(ctx.Response, Json, ctx.RequestAborted);
			}
		}
	}

	/// <summary>
	/// Match the request against the routes and get its reply: the handler's result for a matched route,
	/// or the router's 404 or 405 reply.
	/// </summary>
	/// <remarks>
	/// Anything thrown while matching (e.g. by a param type's parser) or by the handler is caught and returned as a failure
	/// holding the exception, so it is logged and replaced with an error reply rather than escaping to Kestrel.
	/// A thrown parser exception is not treated as no match, so other routes are not tried.
	/// </remarks>
	/// <param name="method">HTTP method of the request.</param>
	/// <param name="path">Path of the request.</param>
	/// <param name="ctx">HTTP context of the request.</param>
	/// <param name="logger">Application logger, passed to the handler's <see cref="Req"/>.</param>
	/// <returns>The reply, the handler's failure, or a failure holding the exception that was thrown.</returns>
	private async ValueTask<Result<Reply>> GetReply(Method method, string path, HttpContext ctx, ILogger logger)
	{
		try
		{
			return Router.Match(method, path) switch
			{
				Matched m =>
					(new Req(ctx, logger, m.Values, Json), m.Handler) switch
					{
						(Req req, Handler h) =>
							h(req),

						(Req req, HandlerAsync h) =>
							await h(req),

						// should never get here because Lock() resolves HandlerFactory objects into either
						// Handler or HandlerAsync
						(_, HandlerFactory) =>
							InvalidHandler(method, path)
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

	[Failure("Invalid handler for {Method}: {Path}.")]
	private static partial Failure InvalidHandler(Method method, string path);

	[Failure("An exception occurred while handling the request.")]
	private static partial Failure HandlerError(Exception ex);
}
