// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.App_Tests;
using Merlin.Domain;
using Merlin.Replies;

namespace Merlin.Extensions.HookExtensions_Tests;

/// <summary>
/// <c>Hook.NoStore</c> stops any reply being cached, errors included (issue #105).
/// </summary>
public class NoStore_Tests
{
	[Fact]
	public async Task Sets_Header_On_Reply()
	{
		// Arrange
		await using var host = await TestHost.StartAsync(r => r.Map("/").Use(Hook.NoStore()).Get(_ => Reply.Text(Rnd.Str)));

		// Act
		var (response, _, _) = await host.SendAsync(Method.Get, "/");

		// Assert
		Assert.Equal(["no-store"], response.Headers.GetValues("Cache-Control"));
	}

	[Fact]
	public async Task Sets_Header_On_Error_Reply()
	{
		// Arrange
		await using var host = await TestHost.StartAsync(r => r.Map("/").Use(Hook.NoStore()).Get(_ => Reply.NotFound()));

		// Act
		var (response, _, _) = await host.SendAsync(Method.Get, "/");

		// Assert
		Assert.Equal(404, (int)response.StatusCode);
		Assert.Equal(["no-store"], response.Headers.GetValues("Cache-Control"));
	}
}
