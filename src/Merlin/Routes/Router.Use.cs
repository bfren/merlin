// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using Merlin.Domain;
using Merlin.Routes.Building;
using Wrap;

namespace Merlin.Routes;

public sealed partial class Router
{
	private readonly Hooks hooks =
		new(M.None);

	/// <summary>
	/// Wrap the handler of every route with a hook, including routes in groups and routes mapped before this is called.
	/// </summary>
	/// <remarks>
	/// The hook also runs when no route matches, around the 404 or 405 reply; group and route hooks don't.
	/// The router's hooks run first on a request, then each group's from the outermost in, then the route's own.
	/// Of the hooks used on the router, the first one used runs first.
	/// </remarks>
	/// <param name="hook">Hook to wrap each route's handler with, called once for each route, and once for unmatched requests, when the app starts.</param>
	/// <returns>This router, so routes can be chained.</returns>
	/// <exception cref="InvalidOperationException">The router is locked.</exception>
	/// <seealso cref="App.Use(Action{Microsoft.AspNetCore.Builder.IApplicationBuilder})"/>
	public Router Use(Hook hook)
	{
		// hooks cannot be added once the application has started
		EnsureUnlocked();
		hooks.Add(hook);
		return this;
	}

	/// <summary>
	/// Wrap the handler of every route with a hook made from a service, including routes in groups and routes mapped before this is called.
	/// </summary>
	/// <remarks>
	/// <typeparamref name="T"/> is resolved from the app's services when the app starts, so it must be registered as a singleton.
	/// <paramref name="hook"/> is called once for each route, so twice for a route with an optional param, which is added as two routes,
	/// and once more for requests no route matches: the hook runs around their 404 or 405 reply.
	/// If it throws, or <typeparamref name="T"/> is not a singleton, the app fails to start, with an error naming the route (or unmatched requests).
	/// </remarks>
	/// <typeparam name="T">Service the hook needs, registered as a singleton.</typeparam>
	/// <param name="hook">Makes the hook from the service, e.g. <c>log => next => …</c>.</param>
	/// <returns>This router, so routes can be chained.</returns>
	/// <exception cref="InvalidOperationException">The router is locked.</exception>
	/// <seealso cref="App.Use(Action{Microsoft.AspNetCore.Builder.IApplicationBuilder})"/>
	public Router Use<T>(Func<T, Hook> hook)
		where T : notnull
	{
		// hooks cannot be added once the application has started
		EnsureUnlocked();
		hooks.Add(hook);
		return this;
	}
}
