// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Domain;
using Merlin.Routes.Matching;
using Merlin.Routes.Templates;
using Microsoft.Extensions.DependencyInjection;
using Wrap;

namespace Merlin.Routes.Building.RouteBuilder_Tests;

public class Map_Tests
{
	[Fact]
	public void Maps_On_Same_Router()
	{
		// Arrange
		var router = new Router();
		var first = router.Map("/a");
		var name = Rnd.Str;

		// Act
		var second = first.Map("/b", name);

		// Assert
		Assert.NotSame(first, second);
		Assert.Throws<InvalidOperationException>(() => router.Map("/c", name));
	}

	[Fact]
	public void Chains_Routes()
	{
		// Arrange
		var router = new Router();
		var a = Template.Parse("/a", router.Types);
		var b = Template.Parse("/b", router.Types);

		// Act
		router.Map("/a").Get(Substitute.For<HandlerAsync>())
			.Map("/b").Post(Substitute.For<HandlerAsync>());

		// Assert
		Assert.Throws<InvalidOperationException>(() => router.Add(Method.Get, a, new(M.None), _ => Substitute.For<HandlerAsync>()));
		Assert.Throws<InvalidOperationException>(() => router.Add(Method.Post, b, new(M.None), _ => Substitute.For<HandlerAsync>()));
	}

	[Fact]
	public void Chains_Routes_In_Same_Group()
	{
		// Arrange
		var router = new Router();
		var a = Substitute.For<HandlerAsync>();
		var b = Substitute.For<HandlerAsync>();

		// Act
		router.Group("/api")
			.Map("/a").Get(a)
			.Map("/b").Get(b);

		// Assert
		router.Lock(Substitute.For<IServiceProvider>(), new ServiceCollection());
		Assert.Same(a, Assert.IsType<Matched>(router.Match(Method.Get, "/api/a")).Handler.Value);
		Assert.Same(b, Assert.IsType<Matched>(router.Match(Method.Get, "/api/b")).Handler.Value);
		Assert.IsType<NotFound>(router.Match(Method.Get, "/b"));
	}

	[Fact]
	public void Chains_Routes_In_Same_Nested_Group()
	{
		// Arrange
		var router = new Router();
		var handler = Substitute.For<HandlerAsync>();

		// Act
		router.Group("/api").Group("/v1")
			.Map("/a").Get(Substitute.For<HandlerAsync>())
			.Map("/b").Get(handler);

		// Assert
		router.Lock(Substitute.For<IServiceProvider>(), new ServiceCollection());
		Assert.Same(handler, Assert.IsType<Matched>(router.Match(Method.Get, "/api/v1/b")).Handler.Value);
	}

	[Fact]
	public void Chained_Name_Is_Shared_With_Router()
	{
		// Arrange
		var router = new Router();
		var name = Rnd.Str;
		router.Group("/api").Map("/a").Map("/b", name);

		// Act
		var result = Record.Exception(() => router.Map("/c", name));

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
		var result = Record.Exception(() => builder.Map("/b"));

		// Assert
		Assert.IsType<InvalidOperationException>(result);
	}
}
