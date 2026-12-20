// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Text.Json;
using Merlin.App_Tests;
using Merlin.Replies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.DependencyInjection;

namespace Merlin.Domain.HookExtensions_Tests;

/// <summary>
/// <c>Hook.Csrf</c> refuses requests from other sites that could change something (issue #185).
/// </summary>
public class Csrf_Tests
{
	private const string FetchSite = "Sec-Fetch-Site";

	private static string Origin() =>
		$"https://{Rnd.Str.ToLowerInvariant()}.test";

	private static HttpRequestMessage Request(string method, string path, params (string Name, string Value)[] headers)
	{
		var request = new HttpRequestMessage(new(method), path);
		foreach (var (name, value) in headers)
		{
			request.Headers.Add(name, value);
		}

		return request;
	}

	/// <summary>
	/// Start an app with the hook on the router, and a route at <c>/</c> for GET and POST.
	/// </summary>
	private static Task<TestHost> StartAsync(Action<App>? setup = null) =>
		TestHost.StartAsync(
			r => r.Use(Hook.Csrf()).Map("/").Get(_ => Reply.Text(Rnd.Str)).Post(_ => Reply.Text(Rnd.Str)),
			setup: setup
		);

	[Theory]
	[InlineData("POST")]
	[InlineData("PUT")]
	[InlineData("PATCH")]
	[InlineData("DELETE")]
	public async Task Request_From_Another_Site_Is_Refused_Before_The_Handler(string method)
	{
		// Arrange
		var ran = false;
		Handler handler = _ =>
		{
			ran = true;
			return Reply.Text(Rnd.Str);
		};
		await using var host = await TestHost.StartAsync(
			r => r.Use(Hook.Csrf()).Map("/").Post(handler).Put(handler).Patch(handler).Delete(handler)
		);

		// Act
		var (response, body, _) = await host.SendAsync(Request(method, "/", (FetchSite, "cross-site")));

		// Assert
		Assert.Equal(403, (int)response.StatusCode);
		Assert.Equal("Requests from other sites are not allowed.", JsonElement.Parse(body).GetProperty("detail").GetString());
		Assert.False(ran);
	}

	// a subdomain may be run by someone else, so it counts as another site
	[Theory]
	[InlineData("same-origin", 200)]
	[InlineData("none", 200)]
	[InlineData("same-site", 403)]
	[InlineData("cross-site", 403)]
	public async Task Post_Depends_On_Where_The_Browser_Says_It_Is_From(string site, int status)
	{
		// Arrange
		await using var host = await StartAsync();

		// Act
		var (response, _, _) = await host.SendAsync(Request("POST", "/", (FetchSite, site)));

		// Assert
		Assert.Equal(status, (int)response.StatusCode);
	}

	// these only read, and a link from another site has to work. The route has no HEAD, OPTIONS or TRACE of its own, but
	// the router's hooks run for a 405 too
	[Theory]
	[InlineData("GET")]
	[InlineData("HEAD")]
	[InlineData("OPTIONS")]
	[InlineData("TRACE")]
	public async Task Method_That_Only_Reads_Is_Allowed_From_Another_Site(string method)
	{
		// Arrange
		await using var host = await StartAsync();

		// Act
		var (response, _, _) = await host.SendAsync(Request(method, "/", (FetchSite, "cross-site")));

		// Assert
		Assert.NotEqual(403, (int)response.StatusCode);
	}

	// only a browser signs a user in by itself, and it sends at least one of the headers
	[Fact]
	public async Task Post_With_Neither_Header_Is_Allowed()
	{
		// Arrange
		await using var host = await StartAsync();

		// Act
		var (response, _, _) = await host.SendAsync(Request("POST", "/"));

		// Assert
		Assert.Equal(200, (int)response.StatusCode);
	}

	[Fact]
	public async Task Post_From_An_Older_Browser_Is_Allowed_If_Origin_Matches_The_App()
	{
		// Arrange
		await using var host = await StartAsync();
		var origin = host.Client.BaseAddress!.GetLeftPart(UriPartial.Authority);

		// Act
		var (same, _, _) = await host.SendAsync(Request("POST", "/", ("Origin", origin)));
		var (other, _, _) = await host.SendAsync(Request("POST", "/", ("Origin", Origin())));

		// Assert
		Assert.Equal(200, (int)same.StatusCode);
		Assert.Equal(403, (int)other.StatusCode);
	}

	[Theory]
	[InlineData(true, 200)]
	[InlineData(false, 403)]
	public async Task Origin_In_Default_Cors_Policy_Is_Allowed_Only_With_Credentials(bool credentials, int status)
	{
		// Arrange
		var origin = Origin();
		await using var host = await StartAsync(app => app.Use(
			s => s.AddCors(o => o.AddDefaultPolicy(p =>
				_ = credentials ? p.WithOrigins(origin).AllowCredentials() : p.WithOrigins(origin)
			)),
			b => b.UseCors()
		));

		// Act
		var (response, _, _) = await host.SendAsync(Request("POST", "/", (FetchSite, "cross-site"), ("Origin", origin)));

		// Assert
		Assert.Equal(status, (int)response.StatusCode);
	}

	// a proxy that handles HTTPS passes requests on over HTTP, so the app's own origin looks like another one until the
	// forwarded headers middleware puts the scheme back
	[Theory]
	[InlineData(true, 200)]
	[InlineData(false, 403)]
	public async Task Older_Browser_Behind_Https_Proxy_Needs_Forwarded_Headers(bool forwarded, int status)
	{
		// Arrange
		var origin = Origin();
		await using var host = await StartAsync(app =>
		{
			if (forwarded)
			{
				_ = app.Use(b => b.UseForwardedHeaders(new() { ForwardedHeaders = ForwardedHeaders.XForwardedProto }));
			}
		});
		var request = Request("POST", "/", ("Origin", origin), ("X-Forwarded-Proto", "https"));
		request.Headers.Host = new Uri(origin).Host;

		// Act
		var (response, _, _) = await host.SendAsync(request);

		// Assert
		Assert.Equal(status, (int)response.StatusCode);
	}

	// the check is opt-in, so that an app's code shows what it does. Always on, it would refuse a front end on another
	// origin unless the CORS policy allows it with credentials (#185)
	[Fact]
	public async Task Group_Hook_Checks_Only_The_Group()
	{
		// Arrange
		await using var host = await TestHost.StartAsync(r =>
		{
			_ = r.Group("/checked").Use(Hook.Csrf()).Map("/").Post(_ => Reply.Text(Rnd.Str));
			_ = r.Map("/open").Post(_ => Reply.Text(Rnd.Str));
		});

		// Act
		var (inside, _, _) = await host.SendAsync(Request("POST", "/checked", (FetchSite, "cross-site")));
		var (outside, _, _) = await host.SendAsync(Request("POST", "/open", (FetchSite, "cross-site")));

		// Assert
		Assert.Equal(403, (int)inside.StatusCode);
		Assert.Equal(200, (int)outside.StatusCode);
	}
}
