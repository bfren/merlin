// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.App_Tests;
using Merlin.Domain;
using Merlin.Replies;
using Wrap;

namespace Merlin.Extensions.HookExtensions_Tests;

/// <summary>
/// <c>Hook.CacheControl</c> sets the <c>Cache-Control</c> header, but not on errors, so a brief error isn't cached (issue #105).
/// </summary>
public class CacheControl_Tests
{
	private const string Value = "public, max-age=3600";

	[Fact]
	public async Task Sets_Header_To_Value()
	{
		// Arrange
		await using var host = await TestHost.StartAsync(r => r.Map("/").Use(Hook.CacheControl(Value)).Get(_ => Reply.Text(Rnd.Str)));

		// Act
		var (response, _, _) = await host.SendAsync(Method.Get, "/");

		// Assert
		Assert.Equal([Value], response.Headers.GetValues("Cache-Control"));
	}

	[Fact]
	public async Task Replaces_Header_Of_Reply()
	{
		// Arrange
		await using var host = await TestHost.StartAsync(r => r.Map("/").Use(Hook.CacheControl(Value)).Use(Hook.NoStore()).Get(_ => Reply.Text(Rnd.Str)));

		// Act
		var (response, _, _) = await host.SendAsync(Method.Get, "/");

		// Assert
		Assert.Equal([Value], response.Headers.GetValues("Cache-Control"));
	}

	[Fact]
	public async Task Error_Reply_Is_Unchanged()
	{
		// Arrange
		await using var host = await TestHost.StartAsync(r => r.Map("/").Use(Hook.CacheControl(Value)).Get(_ => Reply.NotFound()));

		// Act
		var (response, _, _) = await host.SendAsync(Method.Get, "/");

		// Assert
		Assert.Equal(404, (int)response.StatusCode);
		Assert.Null(response.Headers.CacheControl);
	}

	[Fact]
	public async Task Failure_Made_A_Reply_By_ErrorPages_Is_Unchanged()
	{
		// Arrange
		await using var host = await TestHost.StartAsync(r =>
		{
			r.Use(Hook.CacheControl(Value));
			r.Use(Hook.ErrorPages(_ => Reply.RawHtml(Rnd.Str)));
			r.Map("/").Get(_ => R.Fail(Rnd.Str));
		});

		// Act
		var (response, _, _) = await host.SendAsync(Method.Get, "/");

		// Assert
		Assert.Equal(500, (int)response.StatusCode);
		Assert.Null(response.Headers.CacheControl);
	}
}
