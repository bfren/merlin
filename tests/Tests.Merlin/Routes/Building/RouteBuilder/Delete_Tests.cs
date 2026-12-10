// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Domain;
using Merlin.Routes.Matching;
using Merlin.Routes.Templates;
using Microsoft.Extensions.DependencyInjection;
using Wrap;

namespace Merlin.Routes.Building.RouteBuilder_Tests;

public class Delete_Tests
{
	// adding a second handler for the same method and template throws only if the builder added the first
	private static Exception? AddAgain(Router router, Template template, Method method) =>
		Record.Exception(() => router.Add(method, template, new(M.None), _ => Substitute.For<HandlerAsync>()));

	[Fact]
	public void Adds_Async_Handler_For_DELETE()
	{
		// Arrange
		var router = new Router();
		var template = Template.Parse("/posts", router.Types);
		var builder = new RouteBuilder(router, new(M.None), M.None, template);

		// Act
		builder.Delete(Substitute.For<HandlerAsync>());

		// Assert
		Assert.IsType<InvalidOperationException>(AddAgain(router, template, Method.Delete));
	}

	[Fact]
	public void Adds_Sync_Handler_For_DELETE()
	{
		// Arrange
		var router = new Router();
		var template = Template.Parse("/posts", router.Types);
		var builder = new RouteBuilder(router, new(M.None), M.None, template);

		// Act
		builder.Delete(Substitute.For<Handler>());

		// Assert
		Assert.IsType<InvalidOperationException>(AddAgain(router, template, Method.Delete));
	}

	[Fact]
	public void Does_Not_Add_Handler_For_Other_Methods()
	{
		// Arrange
		var router = new Router();
		var template = Template.Parse("/posts", router.Types);
		var builder = new RouteBuilder(router, new(M.None), M.None, template);
		var other = Method.Delete == Method.Get ? Method.Post : Method.Get;

		// Act
		builder.Delete(Substitute.For<HandlerAsync>());

		// Assert
		Assert.Null(AddAgain(router, template, other));
	}

	[Fact]
	public void Returns_Same_Builder()
	{
		// Arrange
		var router = new Router();
		var builder = router.Map("/posts");

		// Act
		var async = builder.Delete(Substitute.For<HandlerAsync>());

		// Assert
		Assert.Same(builder, async);
	}

	[Fact]
	public void Sync_Overload_Returns_Same_Builder()
	{
		// Arrange
		var router = new Router();
		var builder = router.Map("/posts");

		// Act
		var sync = builder.Delete(Substitute.For<Handler>());

		// Assert
		Assert.Same(builder, sync);
	}





	[Fact]
	public void Adds_Endpoint_Handler_For_DELETE()
	{
		// Arrange
		var router = new Router();
		var template = Template.Parse("/posts", router.Types);
		var builder = new RouteBuilder(router, new(M.None), M.None, template);

		// Act
		builder.Delete<TestEndpoints>(e => e.Handle);

		// Assert
		Assert.IsType<InvalidOperationException>(AddAgain(router, template, Method.Delete));
	}

	[Fact]
	public void Endpoint_Overload_Returns_Same_Builder()
	{
		// Arrange
		var router = new Router();
		var builder = router.Map("/posts");

		// Act
		var endpoint = builder.Delete<TestEndpoints>(e => e.Handle);

		// Assert
		Assert.Same(builder, endpoint);
	}

	[Fact]
	public void Does_Not_Call_Endpoint_Selector()
	{
		// Arrange
		var router = new Router();
		var select = Substitute.For<Func<TestEndpoints, HandlerAsync>>();

		// Act
		router.Map("/posts").Delete(select);

		// Assert
		Assert.Empty(select.ReceivedCalls());
	}

	[Fact]
	public void Lock_Passes_Endpoint_From_Provider_To_Selector()
	{
		// Arrange
		var router = new Router();
		var endpoints = new TestEndpoints();
		var services = new ServiceCollection().AddSingleton(endpoints);
		TestEndpoints? received = null;
		router.Map("/posts").Delete<TestEndpoints>(e => { received = e; return e.Handle; });

		// Act
		router.Lock(services.BuildServiceProvider(), services);

		// Assert
		Assert.Same(endpoints, received);
	}

	[Fact]
	public void Lock_Throws_When_Endpoint_Is_Not_Singleton()
	{
		// Arrange
		var router = new Router();
		var services = new ServiceCollection().AddScoped<TestEndpoints>();
		router.Map("/posts").Delete<TestEndpoints>(e => e.Handle);

		// Act
		var ex = Record.Exception(() => router.Lock(services.BuildServiceProvider(), services));

		// Assert
		var ioe = Assert.IsType<InvalidOperationException>(ex);
		Assert.Contains(nameof(TestEndpoints), ioe.InnerException?.Message);
	}

	[Fact]
	public void Adds_Sync_Endpoint_Handler_For_DELETE()
	{
		// Arrange
		var router = new Router();
		var template = Template.Parse("/posts", router.Types);
		var builder = new RouteBuilder(router, new(M.None), M.None, template);

		// Act
		builder.Delete<TestEndpoints>(e => e.HandleSync);

		// Assert
		Assert.IsType<InvalidOperationException>(AddAgain(router, template, Method.Delete));
	}

	[Fact]
	public void Sync_Endpoint_Overload_Returns_Same_Builder()
	{
		// Arrange
		var router = new Router();
		var builder = router.Map("/posts");

		// Act
		var endpoint = builder.Delete<TestEndpoints>(e => e.HandleSync);

		// Assert
		Assert.Same(builder, endpoint);
	}

	[Fact]
	public void Does_Not_Call_Sync_Endpoint_Selector()
	{
		// Arrange
		var router = new Router();
		var select = Substitute.For<Func<TestEndpoints, Handler>>();

		// Act
		router.Map("/posts").Delete(select);

		// Assert
		Assert.Empty(select.ReceivedCalls());
	}

	[Fact]
	public void Lock_Passes_Endpoint_From_Provider_To_Sync_Selector()
	{
		// Arrange
		var router = new Router();
		var endpoints = new TestEndpoints();
		var services = new ServiceCollection().AddSingleton(endpoints);
		TestEndpoints? received = null;
		router.Map("/posts").Delete<TestEndpoints>(e => { received = e; return e.HandleSync; });

		// Act
		router.Lock(services.BuildServiceProvider(), services);

		// Assert
		Assert.Same(endpoints, received);
	}

	[Fact]
	public void Sync_Method_Group_Is_Matched_As_Sync_Handler()
	{
		// Arrange
		var router = new Router();
		var services = new ServiceCollection().AddSingleton(new TestEndpoints());
		router.Map("/posts").Delete<TestEndpoints>(e => e.HandleSync);
		router.Lock(services.BuildServiceProvider(), services);

		// Act
		var result = router.Match(Method.Delete, "/posts");

		// Assert
		Assert.True(Assert.IsType<Matched>(result).Handler is Handler);
	}

	[Fact]
	public void Async_Method_Group_Is_Matched_As_Async_Handler()
	{
		// Arrange
		var router = new Router();
		var services = new ServiceCollection().AddSingleton(new TestEndpoints());
		router.Map("/posts").Delete<TestEndpoints>(e => e.Handle);
		router.Lock(services.BuildServiceProvider(), services);

		// Act
		var result = router.Match(Method.Delete, "/posts");

		// Assert
		Assert.True(Assert.IsType<Matched>(result).Handler is HandlerAsync);
	}
}
