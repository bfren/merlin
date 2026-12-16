// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Globalization;
using System.Text.RegularExpressions;
using Merlin.App_Tests;
using Merlin.Domain;
using Merlin.Replies;
using Wrap;

namespace Merlin.Extensions.HookExtensions_Tests;

/// <summary>
/// <c>Hook.Timer</c> adds the time the rest of the request took to its reply (issue #105).
/// </summary>
public partial class Timer_Tests
{
	// the standard name, which browsers show in their developer tools
	private const string Header = "Server-Timing";

	[GeneratedRegex(@"^app;dur=(\d+\.\d{2})$")]
	private static partial Regex Value();

	private static double Milliseconds(HttpResponseMessage response)
	{
		var match = Value().Match(Assert.Single(response.Headers.GetValues(Header)));
		Assert.True(match.Success);
		return double.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
	}

	[Fact]
	public async Task Adds_Time_Taken_By_Handler_In_Milliseconds()
	{
		// Arrange
		var text = Rnd.Str;
		await using var host = await TestHost.StartAsync(r =>
		{
			r.Use(Hook.Timer());
			r.Map("/").Get(async _ =>
			{
				await Task.Delay(100);
				return Reply.Text(text);
			});
		});

		// Act
		var (response, body, _) = await host.SendAsync(Method.Get, "/");

		// Assert
		Assert.Equal(200, (int)response.StatusCode);
		Assert.Equal(text, body);
		// a delay can end slightly early, and a busy machine can make it much longer
		Assert.InRange(Milliseconds(response), 80, 30_000);
	}

	[Fact]
	public async Task Unmatched_Path_Is_Timed()
	{
		// Arrange
		await using var host = await TestHost.StartAsync(r =>
		{
			r.Use(Hook.Timer());
			r.Map("/other").Get(_ => Reply.Text(Rnd.Str));
		});

		// Act
		var (response, _, _) = await host.SendAsync(Method.Get, "/");

		// Assert
		Assert.Equal(404, (int)response.StatusCode);
		Assert.True(Milliseconds(response) >= 0);
	}

	[Fact]
	public async Task Failure_Is_Passed_On_Without_Header()
	{
		// Arrange
		await using var host = await TestHost.StartAsync(r =>
		{
			r.Use(Hook.Timer());
			r.Map("/").Get(_ => R.Fail(Rnd.Str).WithKind(HttpKind.Conflict));
		});

		// Act
		var (response, _, _) = await host.SendAsync(Method.Get, "/");

		// Assert
		Assert.Equal(409, (int)response.StatusCode);
		Assert.False(response.Headers.Contains(Header));
	}

	[Fact]
	public async Task Failure_Is_Timed_When_ErrorPages_Is_Inside()
	{
		// Arrange
		await using var host = await TestHost.StartAsync(r =>
		{
			r.Use(Hook.Timer());
			r.Use(Hook.ErrorPages(_ => Reply.RawHtml(Rnd.Str)));
			r.Map("/").Get(_ => R.Fail(Rnd.Str).WithKind(HttpKind.Conflict));
		});

		// Act
		var (response, _, _) = await host.SendAsync(Method.Get, "/");

		// Assert
		Assert.Equal(409, (int)response.StatusCode);
		Assert.True(Milliseconds(response) >= 0);
	}
}
