// Merlin: Test Apps
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Globalization;
using Merlin.Domain;
using Merlin.Extensions;
using Merlin.Replies;
using Wrap;
using Wrap.Extensions;

namespace AppBasic;

/// <summary>
/// Hooks used in the demo: one on the router, one on a group and one on a route, to show each level.
/// </summary>
/// <remarks>
/// A <see cref="Hook"/> takes the next handler (another hook, or the route's handler) and returns the handler to run in its
/// place. Hooks are called once for each route when the app starts, not on each request. Group and route hooks run only for a
/// route that matched; the router's also run for a 404 or 405. On a request the router's hooks run first, then each group's, then the route's own.
/// </remarks>
internal static class Hooks
{
	/// <summary>
	/// Make a hook that times the rest of the request and adds a <c>Server-Timing</c> header (e.g. <c>app;dur=1.23</c>) to its reply.
	/// </summary>
	/// <remarks>
	/// Used on the router with <c>app.Router.Use&lt;Clock&gt;(Hooks.Timing)</c>, so it wraps every route and the router's 404 and 405 replies, and shows a hook made from
	/// a service: <see cref="Clock"/> is resolved from the app's services when the app starts, so it must be a singleton.
	/// It runs outside the group and route hooks, so the time includes them, and a request that a group hook refuses is still timed.
	/// A Failure is passed on unchanged, so it still becomes an error reply, with no header.
	/// </remarks>
	/// <param name="clock">Gives the time, so the hook can be tested with a fake <see cref="TimeProvider"/>.</param>
	/// <returns>A hook that adds a <c>Server-Timing</c> header to the reply.</returns>
	internal static Hook Timing(Clock clock) =>
		next => async req =>
		{
			var start = clock.Time.GetTimestamp();
			var result = await next(req);
			var ms = clock.Time.GetElapsedTime(start).TotalMilliseconds;
			return result.Map(reply => reply with
			{
				Headers = reply.Headers.SetItem("Server-Timing", string.Create(CultureInfo.InvariantCulture, $"app;dur={ms:0.00}"))
			});
		};

	/// <summary>
	/// Make a hook that refuses a request unless its <c>X-Api-Key</c> header is <paramref name="key"/>.
	/// </summary>
	/// <remarks>
	/// Used on the <c>/calculate</c> group, so it wraps every route in the group and no others. A refused request never reaches
	/// the handler: the hook returns its own reply instead of calling <c>next</c>. That reply is a 401 problem reply rather
	/// than a Failure, so a missing or wrong key is not logged as an error. The key is compared exactly, so it is case-sensitive.
	/// </remarks>
	/// <param name="key">Value the <c>X-Api-Key</c> header must have.</param>
	/// <returns>A hook that runs the rest of the request when the key matches, and otherwise replies 401 Unauthorized.</returns>
	internal static Hook RequireKey(string key) =>
		next => req => req.HeaderOrNone<string>("X-Api-Key") switch
		{
			Ok<Maybe<string>>(Some<string>(var k)) when k == key =>
				next(req),

			_ =>
				Reply.Error(R.Fail("A valid X-Api-Key header is required").WithKind(HttpKind.Unauthorised)).AsTask()
		};

	/// <summary>
	/// Add <c>Cache-Control: no-store</c> to the reply, so clients don't cache it.
	/// </summary>
	/// <remarks>
	/// Used on a route with <c>.Map("/").Use(Hooks.NoStore)</c>, before its methods, so it wraps every method of that route's
	/// template (GET and POST on <c>/hello/{name}</c>), but not the next route chained with <c>.Map</c>. A route's <c>Use</c>
	/// can't follow a method, so it can't be read as wrapping only that method. It is a method with the <see cref="Hook"/> signature rather than a method that returns a
	/// hook, because it needs nothing to make it, so it is passed as a method group.
	/// </remarks>
	/// <param name="next">The rest of the request: here, the route's handler.</param>
	/// <returns>A handler that runs <paramref name="next"/> and adds the header to its reply.</returns>
	internal static HandlerAsync NoStore(HandlerAsync next) =>
		async req =>
			(await next(req)).Map(reply => reply with { Headers = reply.Headers.SetItem("Cache-Control", "no-store") });
}
