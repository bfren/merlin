// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using Merlin.Domain;
using Merlin.Routes.Templates;
using Wrap;

namespace Merlin.Routes.Building;

/// <summary>
/// A route template with no methods yet, where the route's hooks are added - returned by <see cref="Router.Map(string, Maybe{string})"/>,
/// <see cref="GroupBuilder.Map"/> and <see cref="RouteBuilder.Map"/>.
/// </summary>
/// <remarks>
/// Add the route's hooks with <c>Use</c>, then its methods, e.g. <c>router.Map("/").Use(hook).Get(handler)</c>.
/// A method returns a plain <see cref="RouteBuilder"/>, which has no <c>Use</c>, so <c>.Get(handler).Use(hook)</c> does not compile:
/// a route's hooks wrap every method of its template, and after a method they would read as if they wrapped only that method.
/// </remarks>
// Use, rather than a params argument to Map and Group: that clashes with Map's optional route name, and can't hold a
// hook made from a service (#41)
public sealed class HookableRouteBuilder : RouteBuilder
{
	/// <summary>
	/// Create a builder for a route - internal, so a route is only started through <see cref="Router.Map(string, Maybe{string})"/>,
	/// <see cref="GroupBuilder.Map"/> or <see cref="RouteBuilder.Map"/>, which parse and check the template.
	/// </summary>
	/// <param name="router">Router the handlers are added to.</param>
	/// <param name="outer">Hooks of the group the route was mapped in, or of the router if it is not in a group.</param>
	/// <param name="group">Path prefix of the group the route was mapped in, without leading or trailing slashes - <c>None</c> if it is not in a group.</param>
	/// <param name="template">Parsed route template.</param>
	internal HookableRouteBuilder(Router router, Hooks outer, Maybe<string> group, Template template) :
		base(router, outer, group, template)
	{ }

	/// <summary>
	/// Wrap the handler of every method of this route with a hook.
	/// </summary>
	/// <remarks>
	/// It also wraps a method added before it through the same builder, e.g. one held in a variable.
	/// The hook belongs to this builder, so it doesn't wrap a route chained with <see cref="RouteBuilder.Map"/>, or the same template mapped
	/// with another call to <c>Map</c>.
	/// On a request, the route's own hooks run last, inside the router's and any group's.
	/// Of the hooks used on this route, the first one used runs first.
	/// </remarks>
	/// <param name="hook">Hook to wrap each method's handler with, called once for each when the app starts.</param>
	/// <returns>This builder, to add more methods.</returns>
	/// <exception cref="InvalidOperationException">The router is locked.</exception>
	public HookableRouteBuilder Use(Hook hook)
	{
		// hooks cannot be added once the application has started
		Router.EnsureUnlocked();
		Hooks.Add(hook);
		return this;
	}

	/// <summary>
	/// Wrap the handler of every method of this route with a hook made from a service.
	/// </summary>
	/// <remarks>
	/// It also wraps a method added before it through the same builder, e.g. one held in a variable.
	/// <typeparamref name="T"/> is resolved from the app's services when the app starts, so it must be registered as a singleton.
	/// <paramref name="hook"/> is called once for each method, and twice for a template with an optional param, which is added as two routes.
	/// If it throws, or <typeparamref name="T"/> is not a singleton, the app fails to start, with an error naming the route.
	/// </remarks>
	/// <typeparam name="T">Service the hook needs, registered as a singleton.</typeparam>
	/// <param name="hook">Makes the hook from the service, e.g. <c>audit => next => …</c>.</param>
	/// <returns>This builder, to add more methods.</returns>
	/// <exception cref="InvalidOperationException">The router is locked.</exception>
	public HookableRouteBuilder Use<T>(Func<T, Hook> hook)
		where T : notnull
	{
		// hooks cannot be added once the application has started
		Router.EnsureUnlocked();
		Hooks.Add(hook);
		return this;
	}
}
