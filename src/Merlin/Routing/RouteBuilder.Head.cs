// Merlin: .NET HTTP Server.
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Domain;

namespace Merlin.Routing;

public sealed partial class RouteBuilder
{
	/// <summary>
	/// Handle HEAD requests to this route with a synchronous handler.
	/// </summary>
	/// <param name="h">Synchronous request handler.</param>
	/// <returns>This builder, to add more methods.</returns>
	public RouteBuilder Head(Handler h) =>
		On(Method.Head, h);

	/// <summary>
	/// Handle HEAD requests to this route with an asynchronous handler.
	/// </summary>
	/// <param name="h">Asynchronous request handler.</param>
	/// <returns>This builder, to add more methods.</returns>
	public RouteBuilder Head(HandlerAsync h) =>
		On(Method.Head, h);

	/// <summary>
	/// Handle HEAD requests to this route with a handler factory.
	/// </summary>
	/// <param name="f">Request handler factory.</param>
	/// <returns>This builder, to add more methods.</returns>
	public RouteBuilder Head(HandlerFactory f) =>
		On(Method.Head, f);
}
