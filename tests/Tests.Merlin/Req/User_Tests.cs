// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Security.Claims;
using System.Text.Json;
using Merlin.Domain;
using Merlin.Routes;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features.Authentication;

namespace Merlin.Req_Tests;

/// <summary>
/// <see cref="Req.User"/> starts as the context's user, and a hook replaces it with <c>with</c> (issue #104).
/// </summary>
public class User_Tests
{
	private static ClaimsPrincipal Principal(string name) =>
		new(new ClaimsIdentity([new Claim(ClaimTypes.Name, name)], "Test"));

	private static Req NewReq(HttpContext http) =>
		new(http, null!, new Router(), RouteValuesDictionary.Empty, new JsonSerializerOptions());

	[Fact]
	public void Is_HttpContext_User()
	{
		// Arrange
		var user = Principal(Rnd.Str);
		var http = new DefaultHttpContext { User = user };

		// Act
		var result = NewReq(http).User;

		// Assert
		Assert.Same(user, result);
	}

	[Fact]
	public void Building_Req_Does_Not_Create_A_User()
	{
		// Arrange
		// with no user set, reading HttpContext.User creates and stores an empty one
		var http = new DefaultHttpContext();

		// Act
		_ = NewReq(http);

		// Assert
		Assert.Null(http.Features.Get<IHttpAuthenticationFeature>()?.User);
	}

	[Fact]
	public void With_Without_User_Keeps_HttpContext_User()
	{
		// Arrange
		var user = Principal(Rnd.Str);
		var http = new DefaultHttpContext { User = user };
		var req = NewReq(http);

		// Act
		var result = req with { };

		// Assert
		Assert.Same(user, result.User);
	}

	[Fact]
	public void With_Sets_User_On_The_Copy_Only()
	{
		// Arrange
		var original = Principal(Rnd.Str);
		var replacement = Principal(Rnd.Str);
		var http = new DefaultHttpContext { User = original };
		var req = NewReq(http);

		// Act
		var result = req with { User = replacement };

		// Assert
		Assert.Same(replacement, result.User);
		Assert.Same(original, req.User);
		Assert.Same(original, http.User);
	}
}
