// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Globalization;
using Merlin.Domain;
using Merlin.Routes.Matching;
using Microsoft.Extensions.DependencyInjection;

namespace Merlin.Routes.Building.GroupBuilder_Tests;

public class Group_Tests
{
	[Fact]
	public void Joins_Prefixes()
	{
		// Arrange
		var router = new Router();
		var handler = Substitute.For<HandlerAsync>();

		// Act
		router.Group("/api").Group("/v1").Map("/posts").Get(handler);

		// Assert
		router.Lock(Substitute.For<IServiceProvider>(), new ServiceCollection());
		var matched = Assert.IsType<Matched>(router.Match(Method.Get, "/api/v1/posts"));
		Assert.Same(handler, matched.Handler.Value);
	}

	[Fact]
	public void Joins_Prefixes_Of_Any_Depth()
	{
		// Arrange
		var router = new Router();
		var handler = Substitute.For<HandlerAsync>();

		// Act
		router.Group("/a/").Group("b").Group("/c/").Map("d").Get(handler);

		// Assert
		router.Lock(Substitute.For<IServiceProvider>(), new ServiceCollection());
		var matched = Assert.IsType<Matched>(router.Match(Method.Get, "/a/b/c/d"));
		Assert.Same(handler, matched.Handler.Value);
	}

	[Fact]
	public void Does_Not_Change_Outer_Group()
	{
		// Arrange
		var router = new Router();
		var handler = Substitute.For<HandlerAsync>();
		var api = router.Group("/api");
		api.Group("/v1").Map("/posts").Get(Substitute.For<HandlerAsync>());

		// Act
		api.Map("/users").Get(handler);

		// Assert
		router.Lock(Substitute.For<IServiceProvider>(), new ServiceCollection());
		var matched = Assert.IsType<Matched>(router.Match(Method.Get, "/api/users"));
		Assert.Same(handler, matched.Handler.Value);
		Assert.IsType<NotFound>(router.Match(Method.Get, "/api/v1/users"));
	}

	[Fact]
	public void Captures_Params_From_Every_Prefix()
	{
		// Arrange
		var router = new Router();
		var org = Rnd.Str;
		var id = Rnd.Int;

		// Act
		router.Group("/orgs/{org}").Group("/users/{id:int}").Map("/posts").Get(Substitute.For<HandlerAsync>());

		// Assert
		router.Lock(Substitute.For<IServiceProvider>(), new ServiceCollection());
		var matched = Assert.IsType<Matched>(router.Match(Method.Get, string.Create(CultureInfo.InvariantCulture, $"/orgs/{org}/users/{id}/posts")));
		Assert.Equal(org, matched.Values["org"]);
		Assert.Equal(id, matched.Values["id"]);
	}

	[Theory]
	[InlineData("")]
	[InlineData("/")]
	[InlineData(" / ")]
	[InlineData("/ /")]
	[InlineData("/ / /")]
	public void Empty_Nested_Prefix_Throws(string prefix)
	{
		// Arrange
		var api = new Router().Group("/api");

		// Act
		var result = Record.Exception(() => api.Group(prefix));

		// Assert
		Assert.IsType<InvalidOperationException>(result);
	}

	[Fact]
	public void Empty_Nested_Prefix_On_Locked_Router_Says_Locked()
	{
		// Arrange
		var router = new Router();
		var api = router.Group("/api");
		router.Lock(Substitute.For<IServiceProvider>(), new ServiceCollection());

		// Act
		var result = Record.Exception(() => api.Group(""));

		// Assert
		var ex = Assert.IsType<InvalidOperationException>(result);
		Assert.Contains("locked", ex.Message);
	}

	[Fact]
	public void Repeating_Param_Name_In_Inner_Prefix_Throws_On_Map()
	{
		// Arrange
		var router = new Router();
		var group = router.Group("/users/{id:int}").Group("/posts/{id:int}");

		// Act
		var result = Record.Exception(() => group.Map("/"));

		// Assert
		var ex = Assert.IsType<InvalidOperationException>(result);
		Assert.Contains("repeats a parameter name", ex.Message);
	}
}
