// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace Merlin.Domain;

/// <summary>
/// Wrap the handler of a route, to run code before and after it (e.g. timing), or instead of it (e.g. refusing a
/// request that isn't signed in).
/// </summary>
/// <remarks>
/// A hook is called once for each route it applies to, when the router is locked at startup, not on each request.
/// Group and route hooks run only for a route that matched. The router's hooks also run when none did: <paramref name="next"/>
/// then returns the 404 or 405 reply, and the request has no route values. So a router hook is called once more at startup,
/// for those requests.
/// <para>
/// The router's hooks are outermost, then each group's from the outermost in, then the route's own. A hook can pass a
/// changed request to <paramref name="next"/> (e.g. <c>next(req with { User = user })</c>), and only the inner hooks and
/// the handler get that copy: a hook sees what outer hooks did, never what inner hooks did, even after
/// <paramref name="next"/> returns. So use a hook that sets the user outside any hook that reads it.
/// </para>
/// </remarks>
/// <param name="next">The rest of the request: the inner hooks and the route's handler as one handler, or just the handler
/// if there are no inner hooks (a synchronous handler is passed as an asynchronous one). If no route matched, the handler
/// returns the 404 or 405 reply.</param>
/// <returns>The handler to run in place of <paramref name="next"/>: it can call <paramref name="next"/> or not, and can
/// change its reply.</returns>
// one function covers work before, after and instead of a handler, and can be tested alone. Separate before and after
// hooks would need state carried between them (e.g. for timing), and ASP.NET middleware can't be attached to a group
// and never sees a Req or a Result (#41)
public delegate HandlerAsync Hook(HandlerAsync next);
