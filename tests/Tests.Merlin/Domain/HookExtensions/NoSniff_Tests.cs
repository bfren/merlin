// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.App_Tests;
using Merlin.Replies;

namespace Merlin.Domain.HookExtensions_Tests;

/// <summary>
/// <c>Hook.NoSniff</c> stops browsers guessing a reply's type, errors included (issue #255).
/// </summary>
public class NoSniff_Tests
{
	[Fact]
	public async Task Sets_Header_On_Reply()
	{
		// Arrange
		await using var host = await TestHost.StartAsync(r => r.Map("/").Use(Hook.NoSniff()).Get(_ => Reply.Text(Rnd.Str)));

		// Act
		var (response, _, _) = await host.SendAsync(Method.Get, "/");

		// Assert
		Assert.Equal(["nosniff"], response.Headers.GetValues("X-Content-Type-Options"));
	}

	[Fact]
	public async Task Sets_Header_On_Error_Reply()
	{
		// Arrange
		await using var host = await TestHost.StartAsync(r => r.Map("/").Use(Hook.NoSniff()).Get(_ => Reply.NotFound()));

		// Act
		var (response, _, _) = await host.SendAsync(Method.Get, "/");

		// Assert
		Assert.Equal(404, (int)response.StatusCode);
		Assert.Equal(["nosniff"], response.Headers.GetValues("X-Content-Type-Options"));
	}
}
