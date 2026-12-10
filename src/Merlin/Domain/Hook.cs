// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace Merlin.Domain;

/// <summary>
/// Wrap the handler of a matched route, to run code before and after it (e.g. timing), or instead of it (e.g. refusing a
/// request that isn't signed in).
/// </summary>
/// <remarks>
/// A hook is called once for each route it applies to, when the router is locked at startup, not on each request.
/// Hooks run only for a route that matched, never for a 404 or 405 reply.
/// </remarks>
/// <param name="next">The rest of the request: the next hook, or the route's handler (a synchronous handler is passed as an
/// asynchronous one).</param>
/// <returns>The handler to run in place of <paramref name="next"/>: it can call <paramref name="next"/> or not, and can
/// change its reply.</returns>
public delegate HandlerAsync Hook(HandlerAsync next);
