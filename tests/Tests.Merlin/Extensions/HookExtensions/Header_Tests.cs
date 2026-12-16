// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.App_Tests;
using Merlin.Domain;
using Merlin.Replies;
using Wrap;

namespace Merlin.Extensions.HookExtensions_Tests;

/// <summary>
/// <c>Hook.Header</c> sets any header on every reply (issue #105).
/// </summary>
public class Header_Tests
{
	private const string Name = "X-Frame-Options";

	[Fact]
	public async Task Sets_Header_On_Reply()
	{
		// Arrange
		var value = Rnd.Str;
		await using var host = await TestHost.StartAsync(r => r.Map("/").Use(Hook.Header(Name, value)).Get(_ => Reply.Text(Rnd.Str)));

		// Act
		var (response, _, _) = await host.SendAsync(Method.Get, "/");

		// Assert
		Assert.Equal([value], response.Headers.GetValues(Name));
	}

	[Fact]
	public async Task Sets_Header_On_Error_Reply()
	{
		// Arrange
		var value = Rnd.Str;
		await using var host = await TestHost.StartAsync(r => r.Map("/").Use(Hook.Header(Name, value)).Get(_ => Reply.NotFound()));

		// Act
		var (response, _, _) = await host.SendAsync(Method.Get, "/");

		// Assert
		Assert.Equal(404, (int)response.StatusCode);
		Assert.Equal([value], response.Headers.GetValues(Name));
	}

	[Theory]
	[InlineData("X-Frame-Options")]
	[InlineData("x-frame-options")]
	[InlineData("X-FRAME-OPTIONS")]
	public async Task Outer_Hook_Replaces_Header_Whatever_Its_Case(string name)
	{
		// Arrange
		var value = Rnd.Str;
		var reply = Reply.Text(Rnd.Str);

		// Act
		var result = await Hook.Header(name, value)(Hook.Header(Name, Rnd.Str)(_ => Task.FromResult(reply)))(null!);

		// Assert
		var header = Assert.Single(result.Unwrap().Headers, x => string.Equals(x.Key, Name, StringComparison.OrdinalIgnoreCase));
		Assert.Equal(value, header.Value);
	}

	[Fact]
	public async Task Failure_Is_Passed_On_Without_Header()
	{
		// Arrange
		await using var host = await TestHost.StartAsync(r => r.Map("/").Use(Hook.Header(Name, Rnd.Str)).Get(_ => R.Fail(Rnd.Str)));

		// Act
		var (response, _, _) = await host.SendAsync(Method.Get, "/");

		// Assert
		Assert.Equal(500, (int)response.StatusCode);
		Assert.False(response.Headers.Contains(Name));
	}
}
