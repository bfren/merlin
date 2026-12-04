// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Domain;
using Merlin.Routes.Matching;
using Microsoft.Extensions.DependencyInjection;

namespace Merlin.Routes.Router_Tests;

public class Group_Tests
{
	private static RouteMatch LockAndMatch(Router router, string path)
	{
		router.Lock(Substitute.For<IServiceProvider>(), new ServiceCollection());
		return router.Match(Method.Get, path);
	}

	[Fact]
	public void Maps_Routes_Under_Prefix()
	{
		// Arrange
		var router = new Router();
		var handler = Substitute.For<HandlerAsync>();

		// Act
		router.Group("/api").Map("/posts").Get(handler);

		// Assert
		var matched = Assert.IsType<Matched>(LockAndMatch(router, "/api/posts"));
		Assert.Same(handler, matched.Handler.Value);
	}

	[Fact]
	public void Route_Is_Not_Mapped_Without_Prefix()
	{
		// Arrange
		var router = new Router();

		// Act
		router.Group("/api").Map("/posts").Get(Substitute.For<HandlerAsync>());

		// Assert
		Assert.IsType<NotFound>(LockAndMatch(router, "/posts"));
	}

	[Fact]
	public void Does_Not_Prefix_Routes_Mapped_On_Router_Afterwards()
	{
		// Arrange
		var router = new Router();
		var handler = Substitute.For<HandlerAsync>();
		router.Group("/api").Map("/posts").Get(Substitute.For<HandlerAsync>());

		// Act
		router.Map("/").Get(handler);

		// Assert
		var matched = Assert.IsType<Matched>(LockAndMatch(router, "/"));
		Assert.Same(handler, matched.Handler.Value);
	}

	[Fact]
	public void Allows_More_Than_One_Group()
	{
		// Arrange
		var router = new Router();
		var api = Substitute.For<HandlerAsync>();
		var admin = Substitute.For<HandlerAsync>();
		router.Group("/api").Map("/posts").Get(api);

		// Act
		var result = Record.Exception(() => router.Group("/admin").Map("/posts").Get(admin));

		// Assert
		Assert.Null(result);
		router.Lock(Substitute.For<IServiceProvider>(), new ServiceCollection());
		Assert.Same(api, Assert.IsType<Matched>(router.Match(Method.Get, "/api/posts")).Handler.Value);
		Assert.Same(admin, Assert.IsType<Matched>(router.Match(Method.Get, "/admin/posts")).Handler.Value);
	}

	[Fact]
	public void Groups_With_Same_Prefix_Share_It()
	{
		// Arrange
		var router = new Router();
		var posts = Substitute.For<HandlerAsync>();
		var users = Substitute.For<HandlerAsync>();
		router.Group("/api").Map("/posts").Get(posts);

		// Act
		router.Group("/api").Map("/users").Get(users);

		// Assert
		router.Lock(Substitute.For<IServiceProvider>(), new ServiceCollection());
		Assert.Same(posts, Assert.IsType<Matched>(router.Match(Method.Get, "/api/posts")).Handler.Value);
		Assert.Same(users, Assert.IsType<Matched>(router.Match(Method.Get, "/api/users")).Handler.Value);
	}

	[Fact]
	public void Same_Route_In_Two_Groups_With_Same_Prefix_Throws()
	{
		// Arrange
		var router = new Router();
		router.Group("/api").Map("/posts").Get(Substitute.For<HandlerAsync>());

		// Act
		var result = Record.Exception(() => router.Group("/api").Map("/posts").Get(Substitute.For<HandlerAsync>()));

		// Assert
		Assert.IsType<InvalidOperationException>(result);
	}

	[Fact]
	public void Duplicate_Error_Shows_Full_Template_With_Leading_Slash()
	{
		// Arrange
		var router = new Router();
		router.Group("/api").Map("/posts").Get(Substitute.For<HandlerAsync>());

		// Act
		var result = Record.Exception(() => router.Group("/api").Map("/posts").Get(Substitute.For<HandlerAsync>()));

		// Assert
		var ex = Assert.IsType<InvalidOperationException>(result);
		Assert.Contains(" /api/posts ", ex.Message);
	}

	[Fact]
	public void Grouped_Route_Conflicts_With_Same_Route_Mapped_In_Full()
	{
		// Arrange
		var router = new Router();
		router.Map("/api/posts").Get(Substitute.For<HandlerAsync>());

		// Act
		var result = Record.Exception(() => router.Group("/api").Map("/posts").Get(Substitute.For<HandlerAsync>()));

		// Assert
		Assert.IsType<InvalidOperationException>(result);
	}

	[Theory]
	[InlineData("")]
	[InlineData("/")]
	[InlineData("//")]
	[InlineData(" ")]
	[InlineData(" / ")]
	[InlineData("/ /")]
	[InlineData("/ / /")]
	[InlineData(" / /\t/ ")]
	public void Empty_Prefix_Throws(string prefix)
	{
		// Arrange
		var router = new Router();

		// Act
		var result = Record.Exception(() => router.Group(prefix));

		// Assert
		Assert.IsType<InvalidOperationException>(result);
	}

	[Fact]
	public void Null_Prefix_Throws()
	{
		// Arrange
		var router = new Router();

		// Act
		var result = Record.Exception(() => router.Group(null!));

		// Assert
		Assert.IsType<InvalidOperationException>(result);
	}

	[Fact]
	public void Map_Throws_When_Locked()
	{
		// Arrange
		var router = new Router();
		var group = router.Group("/api");
		router.Lock(Substitute.For<IServiceProvider>(), new ServiceCollection());

		// Act
		var result = Record.Exception(() => group.Map("/posts"));

		// Assert
		var ex = Assert.IsType<InvalidOperationException>(result);
		Assert.Contains("locked", ex.Message);
	}
}
