// Merlin: .NET HTTP Server.
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using Merlin.Domain;
using Wrap;

namespace Merlin.Routing;

/// <summary>
/// Adds handlers for HTTP methods to a route template - returned by <see cref="Router.Map"/>.
/// </summary>
/// <remarks>
/// Each method has four overloads: a synchronous <see cref="Handler"/>, an asynchronous <see cref="HandlerAsync"/>,
/// a <see cref="HandlerFactory"/>, which is called once with the app's services when the router is locked, and a
/// generic one that selects the handler from an endpoint class, a singleton also resolved when the router is locked.
/// Every method returns this builder, and <see cref="Map"/> starts the next route, so routes can be chained.
/// </remarks>
/// <param name="router">Router the handlers are added to.</param>
/// <param name="template">Parsed route template.</param>
public sealed partial class RouteBuilder(Router router, Template template)
{
	/// <summary>
	/// Handle requests to this route with the given HTTP method.
	/// </summary>
	/// <param name="method">HTTP method.</param>
	/// <param name="h">Request handler.</param>
	/// <returns>This builder, to add more methods.</returns>
	private RouteBuilder On(Method method, RequestHandler h)
	{
		router.Add(method, template, h);
		return this;
	}

	/// <summary>
	/// Start mapping another route template, so routes can be chained.
	/// </summary>
	/// <param name="source">Route template, e.g. <c>/posts/{id:int}</c>.</param>
	/// <param name="name">[Optional] Unique route name, for generating URLs - <c>None</c> if the route has no name.</param>
	/// <returns>A builder for the new route template.</returns>
	/// <exception cref="InvalidOperationException">The router is locked, the template is invalid, or the name is already in use.</exception>
	public RouteBuilder Map(string source, Maybe<string> name = default) =>
		router.Map(source, name);
}
