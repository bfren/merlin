// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using Merlin.Domain;
using Merlin.Replies;
using Merlin.Routes.Matching;
using Wrap;

namespace Merlin.Routes;

public sealed partial class Router
{
	/// <summary>
	/// Gets the handler for a request no route matches, with the router's hooks around it - <c>None</c> if the router has
	/// no hooks, or until it is locked.
	/// </summary>
	internal Maybe<HandlerAsync> Unmatched { get; private set; }

	/// <summary>
	/// Wrap <see cref="ReplyUnmatched"/> with the router's hooks.
	/// </summary>
	/// <param name="container">Singleton-only services, passed to hook factories.</param>
	/// <returns>The handler with the router's hooks around it, or <c>None</c> if there are no hooks.</returns>
	/// <exception cref="InvalidOperationException">A hook factory threw; the original exception is the inner exception.</exception>
	private Maybe<HandlerAsync> ResolveUnmatched(Container container)
	{
		try
		{
			return hooks.Compose((Handler)ReplyUnmatched, container) switch
			{
				HandlerAsync h =>
					h,

				// Compose gives the handler back as it was, so there are no hooks to run
				Handler =>
					M.None
			};
		}
		catch (Exception ex)
		{
			throw new InvalidOperationException("Unmatched requests: the hook factory failed.", ex);
		}
	}

	/// <summary>
	/// Get the 404 or 405 reply for a request no route matches.
	/// </summary>
	/// <remarks>
	/// The request is matched again to find the methods a 405 allows, because hooks are composed once, at startup, and a
	/// <see cref="Req"/> doesn't hold its match. Only an unmatched request in an app with router hooks pays for it.
	/// </remarks>
	/// <param name="req">The request.</param>
	/// <returns>A 405 reply if the path matches a route for other methods, otherwise a 404 reply.</returns>
	private Result<Reply> ReplyUnmatched(Req req) =>
		Match(req.Method, req.Path) switch
		{
			MethodNotAllowed n =>
				Reply.MethodNotAllowed(n.Allowed),

			// the adapter only runs this for a request that didn't match, so Matched is here to complete the switch
			NotFound or Matched =>
				Reply.NotFound()
		};
}
