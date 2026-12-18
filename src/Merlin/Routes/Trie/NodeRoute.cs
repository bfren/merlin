// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using Merlin.Domain;
using Merlin.Routes.Building;
using Merlin.Routes.Matching;
using Wrap;

namespace Merlin.Routes.Trie;

/// <summary>
/// A route that ends at a <see cref="Node"/>: the template it came from, its hooks, and the factory for its handler.
/// </summary>
/// <param name="Source">Route template, for error messages.</param>
/// <param name="Hooks">The route's own hooks, which lead through its groups' to the router's.</param>
/// <param name="Factory">Creates the route's handler when the router is locked; a handler mapped directly is wrapped in one that returns it.</param>
internal readonly record struct NodeRoute(string Source, Hooks Hooks, HandlerFactory Factory)
{
	/// <summary>
	/// Gets the match for a request that captures no values, which holds the handler used for requests, with the route's
	/// hooks around it - <c>None</c> until the router is locked.
	/// </summary>
	/// <remarks>
	/// <see cref="Router.Match"/> treats a route with none as no match. It is built once and shared, so matching a route
	/// that has no params allocates nothing (issue #48); a route with params needs a <see cref="Matching.Matched"/> of its
	/// own for each request, with the same handler.
	/// </remarks>
	internal Maybe<Matched> Matched { get; init; }

	/// <summary>
	/// Resolve this route's handler, by calling its factory and wrapping the result with its hooks.
	/// </summary>
	/// <param name="method">HTTP method, for error messages.</param>
	/// <param name="container">Singleton-only services, passed to the handler factory and hook factories.</param>
	/// <returns>This route with its match set.</returns>
	/// <exception cref="InvalidOperationException">The handler factory threw or did not return a handler, or a hook factory threw;
	/// the original exception is the inner exception.</exception>
	public NodeRoute Resolve(Method method, Container container) =>
		this with { Matched = new Matched(AddHooks(method, container), RouteValuesDictionary.Empty) };

	/// <summary>
	/// Get the route's handler from its factory and wrap it with the route's hooks.
	/// </summary>
	/// <param name="method">HTTP method, for error messages.</param>
	/// <param name="container">Singleton-only services, passed to the handler factory and hook factories.</param>
	/// <returns>The handler from the factory itself if the route has no hooks, otherwise the handler with its hooks around it.</returns>
	/// <exception cref="InvalidOperationException">The handler factory threw or did not return a handler, or a hook factory threw;
	/// the original exception is the inner exception.</exception>
	private RequestHandler AddHooks(Method method, Container container)
	{
		// outside the try, so a failing handler factory keeps its own message rather than being reported as a hook failure
		var handler = GetHandler(method, container);

		try
		{
			return Hooks.Compose(handler, container);
		}
		catch (Exception ex)
		{
			throw new InvalidOperationException($"{method.Value} {Source}: the hook factory failed.", ex);
		}
	}

	/// <summary>
	/// Get the handler used for requests from the route's factory.
	/// </summary>
	/// <param name="method">HTTP method, for error messages.</param>
	/// <param name="container">Singleton-only services, passed to the handler factory.</param>
	/// <returns>The synchronous or asynchronous handler.</returns>
	/// <exception cref="InvalidOperationException">The handler factory threw or did not return a handler; the original exception is the inner exception.</exception>
	private RequestHandler GetHandler(Method method, Container container)
	{
		try
		{
			return Factory(container) switch
			{
				// a factory can return default(RequestHandler), which holds no handler
				{ Value: not null } h =>
					h,

				_ =>
					throw new InvalidOperationException("The handler factory did not return a handler.")
			};
		}
		catch (Exception ex)
		{
			throw new InvalidOperationException($"{method.Value} {Source}: the handler factory failed.", ex);
		}
	}
}
