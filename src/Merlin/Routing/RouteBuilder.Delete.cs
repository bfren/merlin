// Merlin: .NET HTTP Server.
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using Merlin.Domain;

namespace Merlin.Routing;

public sealed partial class RouteBuilder
{
	/// <summary>
	/// Handle DELETE requests to this route with a synchronous handler.
	/// </summary>
	/// <param name="h">Synchronous request handler.</param>
	/// <returns>This builder, to add more methods.</returns>
	public RouteBuilder Delete(Handler h) =>
		On(Method.Delete, h);

	/// <summary>
	/// Handle DELETE requests to this route with an asynchronous handler.
	/// </summary>
	/// <param name="h">Asynchronous request handler.</param>
	/// <returns>This builder, to add more methods.</returns>
	public RouteBuilder Delete(HandlerAsync h) =>
		On(Method.Delete, h);

	/// <summary>
	/// Handle DELETE requests to this route with a handler factory.
	/// </summary>
	/// <param name="f">Request handler factory.</param>
	/// <returns>This builder, to add more methods.</returns>
	public RouteBuilder Delete(HandlerFactory f) =>
		On(Method.Delete, f);

	/// <summary>
	/// Handle DELETE requests to this route with a method of an endpoint class, resolved once when the router is locked.
	/// </summary>
	/// <remarks>
	/// The same as <c>Delete(c => select(c.Get&lt;T&gt;()))</c>, so <typeparamref name="T"/> must be registered as a singleton.
	/// </remarks>
	/// <typeparam name="T">Endpoint class, registered as a singleton.</typeparam>
	/// <param name="select">Selects the handler from the endpoint class, e.g. <c>e => e.Delete</c>.</param>
	/// <returns>This builder, to add more methods.</returns>
	public RouteBuilder Delete<T>(Func<T, HandlerAsync> select)
		where T : notnull =>
		Delete(c => select(c.Get<T>()));
}
