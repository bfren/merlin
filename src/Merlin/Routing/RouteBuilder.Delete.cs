// Merlin: .NET HTTP Server.
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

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
}
