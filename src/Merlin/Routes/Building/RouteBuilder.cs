// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using Merlin.Domain;
using Merlin.Routes.Templates;
using Wrap;
using Wrap.Extensions;

namespace Merlin.Routes.Building;

/// <summary>
/// Adds handlers for HTTP methods to a route template - returned by <see cref="Router.Map(string, Maybe{string})"/>
/// and <see cref="GroupBuilder.Map"/>.
/// </summary>
/// <remarks>
/// Each method has four overloads: a synchronous <see cref="Handler"/>, an asynchronous <see cref="HandlerAsync"/>,
/// and two generic ones that select a synchronous or asynchronous handler from an endpoint class, a singleton
/// resolved when the router is locked.
/// Every method returns this builder, and <see cref="Map"/> starts the next route in the same group, so routes can be chained.
/// </remarks>
public sealed partial class RouteBuilder
{
	private readonly Router router;

	private readonly Maybe<string> group;

	private readonly Template template;

	/// <summary>
	/// Create a builder for a route - internal, so a route is only started through <see cref="Router.Map(string, Maybe{string})"/>,
	/// <see cref="GroupBuilder.Map"/> or <see cref="Map"/>, which parse and check the template.
	/// </summary>
	/// <param name="router">Router the handlers are added to.</param>
	/// <param name="group">Path prefix of the group the route was mapped in, without leading or trailing slashes - <c>None</c> if it is not in a group.</param>
	/// <param name="template">Parsed route template.</param>
	internal RouteBuilder(Router router, Maybe<string> group, Template template) =>
		(this.router, this.group, this.template) = (router, group, template);

	/// <summary>
	/// Handle requests to this route with the given HTTP method.
	/// </summary>
	/// <param name="method">HTTP method.</param>
	/// <param name="h">Request handler.</param>
	/// <returns>This builder, to add more methods.</returns>
	private RouteBuilder On(Method method, MappedHandler h)
	{
		router.Add(method, template, h);
		return this;
	}

	/// <summary>
	/// Handle requests to this route with the given HTTP method, using a handler resolved when the router is locked.
	/// </summary>
	/// <remarks>
	/// A lambda can't convert to the <see cref="MappedHandler"/> union, so this gives <c>c => …</c> a delegate type.
	/// </remarks>
	/// <param name="method">HTTP method.</param>
	/// <param name="f">Request handler factory.</param>
	/// <returns>This builder, to add more methods.</returns>
	private RouteBuilder On(Method method, HandlerFactory f) =>
		On(method, h: f);

	/// <summary>
	/// Start a group of routes, so groups can be chained: nested in this route's group if it has one, otherwise at the top of the router.
	/// </summary>
	/// <param name="path">Path prefix, e.g. <c>/api</c> - leading and trailing whitespace and slashes are ignored.</param>
	/// <returns>A builder to map routes in the group.</returns>
	/// <exception cref="InvalidOperationException">The router is locked, or <paramref name="path"/> is <see langword="null"/>, empty or only whitespace and slashes.</exception>
	public GroupBuilder Group(string path) =>
		group.Match(
			fNone: () => router.Group(path),
			fSome: x => router.Group(x, path)
		);

	/// <summary>
	/// Start mapping another route template in the same group as this one (if any), so routes can be chained.
	/// </summary>
	/// <param name="template">Route template, e.g. <c>/posts/{id:int}</c>.</param>
	/// <param name="name">[Optional] Unique route name, for generating URLs - <c>None</c> if the route has no name.</param>
	/// <returns>A builder for the new route template.</returns>
	/// <exception cref="InvalidOperationException">The router is locked, the template is invalid, or the name is already in use.</exception>
	public RouteBuilder Map(string template, Maybe<string> name = default) =>
		router.Map(group, template, name);
}
