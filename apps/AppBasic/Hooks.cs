// Merlin: Test Apps
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Security.Cryptography;
using System.Text;
using Merlin.Domain;
using Merlin;
using Merlin.Replies;
using Wrap;

namespace AppBasic;

/// <summary>
/// The app's own hook, used on a group. The router and route hooks in Program.cs are Merlin's standard ones.
/// </summary>
/// <remarks>
/// A <see cref="Hook"/> takes the next handler (another hook, or the route's handler) and returns the handler to run in its
/// place. Hooks are called once for each route when the app starts, not on each request. Group and route hooks run only for a
/// route that matched; the router's also run for a 404 or 405. On a request the router's hooks run first, then each group's, then the route's own.
/// </remarks>
internal static class Hooks
{
	/// <summary>
	/// Make a hook that refuses a request unless its <c>X-Api-Key</c> header is <paramref name="key"/>.
	/// </summary>
	/// <remarks>
	/// Used on the <c>/calculate</c> group, so it wraps every route in the group and no others. A refused request never reaches
	/// the handler: the hook returns its own reply instead of calling <c>next</c>. That reply is a 401 problem reply rather
	/// than a Failure, so a missing or wrong key is not logged as an error. The key is compared exactly, so it is
	/// case-sensitive, and in constant time, so how long a reply takes does not give away how much of a wrong key
	/// was right.
	/// </remarks>
	/// <param name="key">Value the <c>X-Api-Key</c> header must have.</param>
	/// <returns>A hook that runs the rest of the request when the key matches, and otherwise replies 401 Unauthorized.</returns>
	internal static Hook RequireKey(string key) =>
		next => req => req.HeaderOrNone<string>("X-Api-Key") switch
		{
			Ok<Maybe<string>>(Some<string>(var k))
				when CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(k), Encoding.UTF8.GetBytes(key)) =>
				next(req),

			_ =>
				Reply.Error(R.Fail("A valid X-Api-Key header is required").WithKind(HttpKind.Unauthorised)).AsTask()
		};
}
