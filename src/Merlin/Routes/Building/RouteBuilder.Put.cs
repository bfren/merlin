// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using Merlin.Domain;

namespace Merlin.Routes.Building;

public sealed partial class RouteBuilder
{
	/// <summary>
	/// Handle PUT requests to this route with a synchronous handler.
	/// </summary>
	/// <param name="h">Synchronous request handler.</param>
	/// <returns>This builder, to add more methods.</returns>
	public RouteBuilder Put(Handler h) =>
		On(Method.Put, h);

	/// <summary>
	/// Handle PUT requests to this route with an asynchronous handler.
	/// </summary>
	/// <param name="h">Asynchronous request handler.</param>
	/// <returns>This builder, to add more methods.</returns>
	public RouteBuilder Put(HandlerAsync h) =>
		On(Method.Put, h);

	/// <summary>
	/// Handle PUT requests to this route with a method of an endpoint class, resolved once when the router is locked.
	/// </summary>
	/// <remarks>
	/// <typeparamref name="T"/> is resolved from the app's services when the router is locked, so it must be registered as a singleton.
	/// </remarks>
	/// <typeparam name="T">Endpoint class, registered as a singleton.</typeparam>
	/// <param name="select">Selects the handler from the endpoint class, e.g. <c>e => e.Put</c>.</param>
	/// <returns>This builder, to add more methods.</returns>
	public RouteBuilder Put<T>(Func<T, Handler> select)
		where T : notnull =>
		On(Method.Put, c => select(c.Get<T>()));

	/// <summary>
	/// Handle PUT requests to this route with a method of an endpoint class, resolved once when the router is locked.
	/// </summary>
	/// <remarks>
	/// <typeparamref name="T"/> is resolved from the app's services when the router is locked, so it must be registered as a singleton.
	/// </remarks>
	/// <typeparam name="T">Endpoint class, registered as a singleton.</typeparam>
	/// <param name="select">Selects the handler from the endpoint class, e.g. <c>e => e.Put</c>.</param>
	/// <returns>This builder, to add more methods.</returns>
	public RouteBuilder Put<T>(Func<T, HandlerAsync> select)
		where T : notnull =>
		On(Method.Put, c => select(c.Get<T>()));
}
