// Merlin: Test Apps
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin;
using Merlin.Domain;
using Merlin.Extensions;
using Merlin.Replies;
using Wrap;
using Wrap.Linq;

namespace AppBasic;

/// <summary>
/// Handlers used in the demo, one of each kind Merlin accepts.
/// </summary>
internal static class Handlers
{
	/// <summary>
	/// Reply with the text <c>Home</c>.
	/// </summary>
	/// <remarks>
	/// An asynchronous handler (<see cref="HandlerAsync"/>) that has nothing to wait for, so it wraps its reply in a finished task.
	/// </remarks>
	/// <param name="_">The request (not used).</param>
	/// <returns>A text reply.</returns>
	internal static Task<Result<Reply>> Home(Req _) =>
		Reply.Text("Home").AsTask();

	/// <summary>
	/// Make a handler that greets the <c>{name}</c> route value, using <paramref name="speak"/>.
	/// </summary>
	/// <remarks>
	/// A handler factory, mapped with <c>.Get&lt;Speak&gt;(Handlers.SayHello)</c>: <see cref="Speak"/> is resolved from the
	/// app's services once, when the app starts, and the handler keeps it by closure, so it must be a singleton.
	/// </remarks>
	/// <param name="speak">Makes the greeting.</param>
	/// <returns>A handler that replies with the greeting, or a Failure if the route has no <c>name</c> value or the greeting fails.</returns>
	internal static HandlerAsync SayHello(ISpeak speak) =>
		req => from name in req.Route<string>("name")
			   from text in R.TryAsync(() => speak.SayHello(name))
			   from reply in Reply.Text(text)
			   select reply;

	/// <summary>
	/// Reply with how many days old someone born on the <c>{dob:dateonly}</c> route value is today.
	/// </summary>
	/// <remarks>
	/// A synchronous handler (<see cref="Handler"/>). The route value is already a <see cref="DateOnly"/>, parsed while matching:
	/// a <c>dateonly</c> param matches only <c>yyyy-MM-dd</c>, so <c>/age/1983-04-15</c> matches and <c>/age/1983-04-15T00:00</c>
	/// is a 404. Today is the server's local date.
	/// </remarks>
	/// <param name="req">The request, holding the <c>dob</c> route value.</param>
	/// <returns>A text reply, or a Failure if the route has no <c>dob</c> value of type <see cref="DateOnly"/>.</returns>
	internal static Result<Reply> CalculateAgeInDays(Req req) =>
		from dob in req.Route<DateOnly>("dob")
		from age in R.Try(() => DateOnly.FromDateTime(DateTime.Now).DayNumber - dob.DayNumber)
		from text in R.Try(() => $"You are {age} days old.")
		from reply in Reply.Text(text)
		select reply;
}
