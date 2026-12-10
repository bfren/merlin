// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using Merlin.Domain;
using Wrap;

namespace Merlin.Routes.Building;

/// <summary>
/// Maps routes under a shared path prefix, and adds the group's hooks - returned by <see cref="Router.Group(string)"/>,
/// <see cref="Group"/> and <see cref="RouteBuilder.Group"/>.
/// </summary>
/// <remarks>
/// A group's hooks wrap every route in it, so <c>Use</c> can come before or after <c>Map</c>; a route's own hooks come before
/// its methods (see <see cref="HookableRouteBuilder"/>).
/// The prefix is joined to each route template with one <c>/</c>, so leading and trailing whitespace and slashes on either are ignored,
/// and the joined template is parsed and checked as if it had been mapped in full.
/// Routes chained with <see cref="RouteBuilder.Map"/> from a route mapped here stay in this group.
/// </remarks>
public class GroupBuilder
{
	private protected Router Router { get; }

	private readonly string group;

	private protected Hooks Hooks { get; }

	/// <summary>
	/// Create a builder for a group - internal, so a group is only started through <see cref="Router.Group(string)"/>,
	/// which checks the lock and rejects a prefix with no segments.
	/// </summary>
	/// <param name="router">Router the routes are added to.</param>
	/// <param name="parent">Hooks of the router, or of the group this one is nested in.</param>
	/// <param name="group">Path prefix, without leading or trailing slashes.</param>
	internal GroupBuilder(Router router, Hooks parent, string group) =>
		(Router, Hooks, this.group) = (router, new(parent), group);

	/// <summary>
	/// Start a group nested in this one: its prefix is this group's prefix followed by <paramref name="path"/>.
	/// </summary>
	/// <param name="path">Path prefix to add, e.g. <c>/v1</c> - leading and trailing whitespace and slashes are ignored.</param>
	/// <returns>A builder to map routes in the nested group.</returns>
	/// <exception cref="InvalidOperationException">The router is locked, or <paramref name="path"/> is <see langword="null"/>, empty or only whitespace and slashes.</exception>
	public GroupBuilder Group(string path) =>
		Router.Group(group, Hooks, path);

	/// <summary>
	/// Start mapping a route template under this group's prefix - add handlers for each HTTP method with the returned builder.
	/// </summary>
	/// <param name="template">Route template, e.g. <c>/posts/{id:int}</c>.</param>
	/// <param name="name">[Optional] Unique route name, for generating URLs - <c>None</c> if the route has no name.</param>
	/// <returns>A builder for the new route template, whose <see cref="RouteBuilder.Map"/> stays in this group.</returns>
	/// <exception cref="InvalidOperationException">The router is locked, the template is <see langword="null"/>, the prefix or template is invalid, or the name is already in use.</exception>
	public HookableRouteBuilder Map(string template, Maybe<string> name = default) =>
		Router.Map(group, Hooks, template, name);

	/// <summary>
	/// Wrap the handler of every route in this group with a hook, including routes mapped before this is called,
	/// routes in nested groups, and routes and groups chained from a route in this group.
	/// </summary>
	/// <remarks>
	/// The hook belongs to this builder, not to its prefix: a group started with another call to <see cref="Router.Group(string)"/>
	/// with the same prefix doesn't get it.
	/// On a request, the router's hooks run first, then this group's (after any outer group's), then any nested group's and the route's own.
	/// Of the hooks used on this group, the first one used runs first.
	/// </remarks>
	/// <param name="hook">Hook to wrap each route's handler with, called once for each route when the app starts.</param>
	/// <returns>This builder, to map routes in the group.</returns>
	/// <exception cref="InvalidOperationException">The router is locked.</exception>
	public GroupBuilder Use(Hook hook)
	{
		// hooks cannot be added once the application has started
		Router.EnsureUnlocked();
		Hooks.Add(hook);
		return this;
	}

	/// <summary>
	/// Wrap the handler of every route in this group with a hook made from a service, including routes mapped before this is called,
	/// routes in nested groups, and routes and groups chained from a route in this group.
	/// </summary>
	/// <remarks>
	/// <typeparamref name="T"/> is resolved from the app's services when the app starts, so it must be registered as a singleton.
	/// <paramref name="hook"/> is called once for each route, so twice for a route with an optional param, which is added as two routes.
	/// If it throws, or <typeparamref name="T"/> is not a singleton, the app fails to start, with an error naming the route.
	/// </remarks>
	/// <typeparam name="T">Service the hook needs, registered as a singleton.</typeparam>
	/// <param name="hook">Makes the hook from the service, e.g. <c>auth => next => …</c>.</param>
	/// <returns>This builder, to map routes in the group.</returns>
	/// <exception cref="InvalidOperationException">The router is locked.</exception>
	public GroupBuilder Use<T>(Func<T, Hook> hook)
		where T : notnull
	{
		// hooks cannot be added once the application has started
		Router.EnsureUnlocked();
		Hooks.Add(hook);
		return this;
	}
}
