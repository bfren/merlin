// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace Merlin.Domain;

/// <summary>
/// Create a route's handler from the application's services. It is called once, when the router is locked
/// at startup, so a handler gets its dependencies (e.g. a database connection factory) by closure. The generic
/// <see cref="Routes.Building.RouteBuilder"/> overloads (e.g. <c>Get&lt;T&gt;(e => e.Get)</c>) use one to resolve an endpoint class,
/// and a handler mapped directly is added in one that returns it, so every route's handler is resolved the same way.
/// </summary>
/// <remarks>
/// Only singletons can be resolved: a scoped or transient service fails at startup, because the handler would keep
/// one instance for good. For per-request things, resolve a singleton that creates them, such as a
/// <c>DbDataSource</c>, an <c>IDbContextFactory&lt;T&gt;</c> or a <c>Func&lt;T&gt;</c>.
/// </remarks>
/// <param name="c">The application's services, limited to singletons.</param>
/// <returns>The synchronous or asynchronous handler used for every request to the route.</returns>
// internal, because an endpoint class does all an app would use one for, and shows its dependency in the type argument
internal delegate RequestHandler HandlerFactory(Container c);
