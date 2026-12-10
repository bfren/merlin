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
	/// Gets the handler used for requests, or <see langword="null"/> while this is still a <see cref="HandlerFactory"/>
	/// (before the router is locked).
	/// </summary>
	/// <remarks>
	/// <see cref="Routes.Router.Match"/> treats a route with no resolved handler as no match. Nullable rather than a
	/// <see cref="Maybe{T}"/>, because this is read on every match and a <see cref="Some{T}"/> would allocate each time
	/// (24 B per request, measured in issue #100); <see cref="RequestHandler"/> is a struct, so the nullable allocates nothing.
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
