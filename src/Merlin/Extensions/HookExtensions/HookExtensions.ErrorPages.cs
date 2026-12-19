// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.Threading.Tasks;
using Merlin.Domain;
using Merlin.Replies;
using Wrap;
using Wrap.Extensions;

namespace Merlin.Extensions;

public static partial class HookExtensions
{
	extension(Hook)
	{
		/// <summary>
		/// Make a hook that shows browsers a page in place of a problem reply, and leaves the JSON for other clients.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Use it on the router, so that it also covers the router's 404 and 405 replies. A client gets the page if its
		/// <c>Accept</c> header includes <c>text/html</c>. The page is sent with the problem's status and headers, but a header
		/// the page sets itself, such as <c>Content-Type</c>, replaces the problem's. <c>Accept</c> is added to the
		/// <c>Vary</c> header of both the page and the JSON, so a cache keeps them apart.
		/// </para>
		/// <para>
		/// A failure or exception from the handler is logged and becomes a problem first, so hooks outside this one get
		/// a reply, not a failure. If <paramref name="page"/> fails or throws, that is logged and the problem is sent as JSON.
		/// If the client has gone, nothing is logged and no page is made.
		/// An exception thrown while matching the route runs no hooks, so it always gets JSON.
		/// </para>
		/// </remarks>
		/// <param name="page">Makes the page for a problem, e.g. <c>p => Reply.Html(Views.Error(p))</c>.</param>
		/// <returns>A hook that replaces problem replies with pages for browsers.</returns>
		// takes a function that returns a reply, not Html, so that any renderer works: the function encodes its own
		// values (#105)
		public static Hook ErrorPages(Func<Problem, Result<Reply>> page) =>
			next => async req =>
			{
				var result = await RunAsync(next, req);

				// nobody is there to read a page, and the adapter logs nothing for a client that has gone
				if (req.Cancellation.IsCancellationRequested)
				{
					return result;
				}

				// a failure isn't a problem yet, so log it and make it one, as the adapter would
				if (result is Failure f)
				{
					req.Logger.TryLog(f);
					result = Reply.Error(f);
				}

				if (result is not Ok<Reply>(ProblemReply problem))
				{
					return result;
				}

				if (AcceptsHtml(req))
				{
					var made = GetPage(page, problem);
					if (made is not Failure e)
					{
						return made.Map(VaryByAccept);
					}

					// the page can't be made, so log why and send the problem itself
					req.Logger.TryLog(e);
				}

				return VaryByAccept(problem);
			};
	}

	/// <summary>
	/// Run the rest of the request, returning anything thrown as a failure, as the adapter does.
	/// </summary>
	/// <param name="next">The rest of the request.</param>
	/// <param name="req">Request.</param>
	/// <returns>The result of <paramref name="next"/>, or a failure holding the exception that was thrown.</returns>
	private static async Task<Result<Reply>> RunAsync(HandlerAsync next, Req req)
	{
		try
		{
			return await next(req);
		}
		catch (Exception ex)
		{
			return App.HandlerError(ex);
		}
	}

	/// <summary>
	/// Make the page for a problem, with the problem's status and headers.
	/// </summary>
	/// <param name="page">Makes the page.</param>
	/// <param name="problem">Problem reply to replace.</param>
	/// <returns>The page, the failure from <paramref name="page"/>, or a failure holding the exception it threw.</returns>
	private static Result<Reply> GetPage(Func<Problem, Result<Reply>> page, ProblemReply problem)
	{
		try
		{
			return page(problem.Content).Map(reply => reply with
			{
				Status = problem.Status,
				Headers = problem.Headers.SetItems(reply.Headers)
			});
		}
		catch (Exception ex)
		{
			return ErrorPageError(ex);
		}
	}

	/// <summary>
	/// Add <c>Accept</c> to a reply's <c>Vary</c> header, so a cache doesn't give one client's version to another.
	/// </summary>
	/// <param name="reply">Reply.</param>
	/// <returns>The reply with the header.</returns>
	private static Reply VaryByAccept(Reply reply) =>
		reply with
		{
			Headers = reply.Headers.SetItem("Vary", reply.Headers.TryGetValue("Vary", out var vary) ? $"{vary}, Accept" : "Accept")
		};

	/// <summary>
	/// Whether the client's <c>Accept</c> header includes <c>text/html</c>, as a browser's does.
	/// </summary>
	/// <param name="req">Request.</param>
	/// <returns><see langword="true"/> if the client should get a page.</returns>
	private static bool AcceptsHtml(Req req) =>
		req.HeaderOrNone<string>("Accept") is Ok<Maybe<string>>(Some<string>(var accept))
		&& accept.Contains("text/html", StringComparison.OrdinalIgnoreCase);

	[Failure("An exception occurred while making the error page.")]
	private static partial Failure ErrorPageError(Exception ex);
}
