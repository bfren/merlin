// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Wrap;

namespace Merlin.Domain;

/// <summary>
/// A route's handler as mapped: a synchronous <see cref="Handler"/> or an asynchronous <see cref="HandlerAsync"/>.
/// Until the router is locked it can also be a <see cref="HandlerFactory"/>, which an endpoint class route uses
/// to resolve its class at startup; after that it is always one of the two handlers.
/// </summary>
internal readonly union MappedHandler(Handler, HandlerAsync, HandlerFactory)
{
	/// <summary>
	/// Gets the handler used for requests, or <see cref="None"/> while this is still a <see cref="HandlerFactory"/>
	/// (before the router is locked).
	/// </summary>
	/// <remarks>
	/// <see cref="Routing.Router.Match"/> treats a route with no resolved handler as no match.
	/// </remarks>
	internal Maybe<RequestHandler> Resolved =>
		this switch
		{
			Handler h =>
				(RequestHandler)h,

			HandlerAsync h =>
				(RequestHandler)h,

			HandlerFactory =>
				M.None
		};
}
