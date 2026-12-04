// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Replies;
using Wrap;

namespace Merlin.Routes.Building.RouteBuilder_Tests;

/// <summary>
/// An endpoint class for the generic overloads, e.g. <c>Get&lt;TestEndpoints&gt;(e => e.Handle)</c>.
/// </summary>
public sealed class TestEndpoints
{
	public Task<Result<Reply>> Handle(Req _) =>
		Task.FromResult(Reply.Text(Rnd.Str));

	public Result<Reply> HandleSync(Req _) =>
		Reply.Text(Rnd.Str);
}
