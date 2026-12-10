// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using Merlin.Domain;
using Merlin.Routes.Templates;
using Wrap;
using Wrap.Extensions;

namespace Merlin.Routes.Building;

/// <summary>
/// Adds handlers for HTTP methods to a route template - returned by each method, starting from the
/// <see cref="HookableRouteBuilder"/> that <c>Map</c> returns.
/// </summary>
/// <remarks>
/// Each method has four overloads: a synchronous <see cref="Handler"/>, an asynchronous <see cref="HandlerAsync"/>,
/// and two generic ones that select a synchronous or asynchronous handler from an endpoint class, a singleton
/// resolved when the router is locked.
/// Every method returns this builder, which has no <c>Use</c>: a route's hooks wrap every method of its template, so they are
/// added before the first method, on the <see cref="HookableRouteBuilder"/>.
/// <see cref="Map"/> starts the next route in the same group, and <see cref="Group"/> a group, so routes can be chained.
/// </remarks>
public partial class RouteBuilder
{
	private protected Router Router { get; }

	private readonly Maybe<string> group;

	// the group's hooks (or the router's): passed on to routes and groups chained from this one, which don't get this route's own
	private protected Hooks Parent { get; }

	private protected Hooks Hooks { get; }

	private readonly Template template;

	/// <summary>
	/// Create a builder for a route - internal, so a route is only started through <see cref="Router.Map(string, Maybe{string})"/>,
	/// <see cref="GroupBuilder.Map"/> or <see cref="Map"/>, which parse and check the template.
	/// </summary>
	/// <param name="router">Router the handlers are added to.</param>
	/// <param name="parent">Hooks of the group the route was mapped in, or of the router if it is not in a group - passed on to routes and groups chained from this one, which don't get this route's own.</param>
	/// <param name="group">Path prefix of the group the route was mapped in, without leading or trailing slashes - <c>None</c> if it is not in a group.</param>
	/// <param name="template">Parsed route template.</param>
	internal RouteBuilder(Router router, Hooks parent, Maybe<string> group, Template template) =>
		(Router, Parent, Hooks, this.group, this.template) = (router, parent, new(parent), group, template);

	/// <summary>
	/// Handle requests to this route with the given HTTP method.
	/// </summary>
	/// <remarks>
	/// The handler is added in a factory that returns it, so every route's handler is resolved the same way when the router is locked.
	/// </remarks>
	/// <param name="method">HTTP method.</param>
	/// <param name="h">Request handler.</param>
	/// <returns>This builder, to add more methods.</returns>
	private RouteBuilder On(Method method, RequestHandler h)
	{
		Router.Add(method, template, Hooks, _ => h);
		return this;
	}

	/// <summary>
	/// Handle requests to this route with the given HTTP method, using a handler resolved when the router is locked.
	/// </summary>
	/// <remarks>
	/// A lambda can't convert to the <see cref="RequestHandler"/> union, so <c>c => …</c> picks this overload and gets its delegate type.
	/// </remarks>
	/// <param name="method">HTTP method.</param>
	/// <param name="f">Request handler factory.</param>
	/// <returns>This builder, to add more methods.</returns>
	private RouteBuilder On(Method method, HandlerFactory f)
	{
		Router.Add(method, template, Hooks, f);
		return this;
	}

	/// <summary>
	/// Start a group of routes, so groups can be chained: nested in this route's group if it has one, otherwise at the top of the router.
	/// </summary>
	/// <param name="path">Path prefix, e.g. <c>/api</c> - leading and trailing whitespace and slashes are ignored.</param>
	/// <returns>A builder to map routes in the group.</returns>
	/// <exception cref="InvalidOperationException">The router is locked, or <paramref name="path"/> is <see langword="null"/>, empty or only whitespace and slashes.</exception>
	public GroupBuilder Group(string path) =>
		group.Match(
			fNone: () => Router.Group(path),
			fSome: x => Router.Group(x, Parent, path)
		);

	/// <summary>
	/// Start mapping another route template in the same group as this one (if any), so routes can be chained.
	/// </summary>
	/// <param name="template">Route template, e.g. <c>/posts/{id:int}</c>.</param>
	/// <param name="name">[Optional] Unique route name, for generating URLs - <c>None</c> if the route has no name.</param>
	/// <returns>A builder for the new route template.</returns>
	/// <exception cref="InvalidOperationException">The router is locked, the template is invalid, or the name is already in use.</exception>
	public HookableRouteBuilder Map(string template, Maybe<string> name = default) =>
		Router.Map(group, Parent, template, name);
}
