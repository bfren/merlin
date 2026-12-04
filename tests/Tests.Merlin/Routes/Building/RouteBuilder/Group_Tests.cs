// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Domain;
using Merlin.Routes.Matching;
using Microsoft.Extensions.DependencyInjection;

namespace Merlin.Routes.Building.RouteBuilder_Tests;

public class Group_Tests
{
	[Fact]
	public void Starts_Top_Level_Group_From_Route_Not_In_Group()
	{
		// Arrange
		var router = new Router();
		var handler = Substitute.For<HandlerAsync>();

		// Act
		router.Map("/a").Get(Substitute.For<HandlerAsync>())
			.Group("/api")
				.Map("/b").Get(handler);

		// Assert
		router.Lock(Substitute.For<IServiceProvider>(), new ServiceCollection());
		Assert.Same(handler, Assert.IsType<Matched>(router.Match(Method.Get, "/api/b")).Handler.Value);
		Assert.IsType<NotFound>(router.Match(Method.Get, "/b"));
	}

	[Fact]
	public void Nests_In_Route_Group()
	{
		// Arrange
		var router = new Router();
		var handler = Substitute.For<HandlerAsync>();

		// Act
		router.Group("/api")
			.Map("/a").Get(Substitute.For<HandlerAsync>())
			.Group("/v1")
				.Map("/b").Get(handler);

		// Assert
		router.Lock(Substitute.For<IServiceProvider>(), new ServiceCollection());
		Assert.Same(handler, Assert.IsType<Matched>(router.Match(Method.Get, "/api/v1/b")).Handler.Value);
		Assert.IsType<NotFound>(router.Match(Method.Get, "/v1/b"));
	}

	[Fact]
	public void Nests_In_Nested_Route_Group()
	{
		// Arrange
		var router = new Router();
		var handler = Substitute.For<HandlerAsync>();

		// Act
		router.Group("/api").Group("/v1")
			.Map("/a").Get(Substitute.For<HandlerAsync>())
			.Group("/admin")
				.Map("/b").Get(handler);

		// Assert
		router.Lock(Substitute.For<IServiceProvider>(), new ServiceCollection());
		Assert.Same(handler, Assert.IsType<Matched>(router.Match(Method.Get, "/api/v1/admin/b")).Handler.Value);
	}

	[Fact]
	public void Group_Comes_After_Base_Path()
	{
		// Arrange
		var router = new Router();
		var handler = Substitute.For<HandlerAsync>();

		// Act
		router.Base("/v1")
			.Map("/a").Get(Substitute.For<HandlerAsync>())
			.Group("/api")
				.Map("/b").Get(handler);

		// Assert
		router.Lock(Substitute.For<IServiceProvider>(), new ServiceCollection());
		Assert.Same(handler, Assert.IsType<Matched>(router.Match(Method.Get, "/v1/api/b")).Handler.Value);
	}

	[Theory]
	[InlineData("")]
	[InlineData("/")]
	public void Empty_Prefix_Throws_From_Route_Not_In_Group(string prefix)
	{
		// Arrange
		var builder = new Router().Map("/a");

		// Act
		var result = Record.Exception(() => builder.Group(prefix));

		// Assert
		Assert.IsType<InvalidOperationException>(result);
	}

	[Theory]
	[InlineData("")]
	[InlineData("/")]
	public void Empty_Prefix_Throws_From_Route_In_Group(string prefix)
	{
		// Arrange
		var builder = new Router().Group("/api").Map("/a");

		// Act
		var result = Record.Exception(() => builder.Group(prefix));

		// Assert
		Assert.IsType<InvalidOperationException>(result);
	}

	[Fact]
	public void Throws_When_Router_Is_Locked()
	{
		// Arrange
		var router = new Router();
		var builder = router.Map("/a");
		router.Lock(Substitute.For<IServiceProvider>(), new ServiceCollection());

		// Act
		var result = Record.Exception(() => builder.Group("/api"));

		// Assert
		Assert.IsType<InvalidOperationException>(result);
	}
}
