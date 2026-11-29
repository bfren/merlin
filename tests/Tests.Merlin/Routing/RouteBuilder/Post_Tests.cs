// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Domain;
using Merlin.Replies;
using Microsoft.Extensions.DependencyInjection;
using Wrap;

namespace Merlin.Routing.RouteBuilder_Tests;

public class Post_Tests
{
	// adding a second handler for the same method and template throws only if the builder added the first
	private static Exception? AddAgain(Router router, Template template, Method method) =>
		Record.Exception(() => router.Add(method, template, Substitute.For<HandlerAsync>()));

	[Fact]
	public void Adds_Async_Handler_For_POST()
	{
		// Arrange
		var router = new Router();
		var template = Template.Parse("/posts", router.Types);
		var builder = new RouteBuilder(router, template);

		// Act
		builder.Post(Substitute.For<HandlerAsync>());

		// Assert
		Assert.IsType<InvalidOperationException>(AddAgain(router, template, Method.Post));
	}

	[Fact]
	public void Adds_Sync_Handler_For_POST()
	{
		// Arrange
		var router = new Router();
		var template = Template.Parse("/posts", router.Types);
		var builder = new RouteBuilder(router, template);

		// Act
		builder.Post(Substitute.For<Handler>());

		// Assert
		Assert.IsType<InvalidOperationException>(AddAgain(router, template, Method.Post));
	}

	[Fact]
	public void Does_Not_Add_Handler_For_Other_Methods()
	{
		// Arrange
		var router = new Router();
		var template = Template.Parse("/posts", router.Types);
		var builder = new RouteBuilder(router, template);
		var other = Method.Post == Method.Get ? Method.Post : Method.Get;

		// Act
		builder.Post(Substitute.For<HandlerAsync>());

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
		var async = builder.Post(Substitute.For<HandlerAsync>());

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
		var sync = builder.Post(Substitute.For<Handler>());

		// Assert
		Assert.Same(builder, sync);
	}

	[Fact]
	public void Adds_Factory_For_POST()
	{
		// Arrange
		var router = new Router();
		var template = Template.Parse("/posts", router.Types);
		var builder = new RouteBuilder(router, template);

		// Act
		builder.Post(Substitute.For<HandlerFactory>());

		// Assert
		Assert.IsType<InvalidOperationException>(AddAgain(router, template, Method.Post));
	}

	[Fact]
	public void Factory_Overload_Returns_Same_Builder()
	{
		// Arrange
		var router = new Router();
		var builder = router.Map("/posts");

		// Act
		var factory = builder.Post(Substitute.For<HandlerFactory>());

		// Assert
		Assert.Same(builder, factory);
	}

	[Fact]
	public void Does_Not_Call_Factory()
	{
		// Arrange
		var router = new Router();
		var factory = Substitute.For<HandlerFactory>();

		// Act
		router.Map("/posts").Post(factory);

		// Assert
		Assert.Empty(factory.ReceivedCalls());
	}

	[Fact]
	public void Lambda_Taking_Container_Is_Added_As_Factory()
	{
		// Arrange
		var router = new Router();
		var sp = Substitute.For<IServiceProvider>();
		Container? received = null;

		// Act
		router.Map("/posts").Post(c => { received = c; return Substitute.For<HandlerAsync>(); });
		router.Lock(sp, new ServiceCollection());

		// Assert
		Assert.NotNull(received);
	}

	[Fact]
	public void Adds_Endpoint_Handler_For_POST()
	{
		// Arrange
		var router = new Router();
		var template = Template.Parse("/posts", router.Types);
		var builder = new RouteBuilder(router, template);

		// Act
		builder.Post<TestEndpoints>(e => e.Handle);

		// Assert
		Assert.IsType<InvalidOperationException>(AddAgain(router, template, Method.Post));
	}

	[Fact]
	public void Endpoint_Overload_Returns_Same_Builder()
	{
		// Arrange
		var router = new Router();
		var builder = router.Map("/posts");

		// Act
		var endpoint = builder.Post<TestEndpoints>(e => e.Handle);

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
		router.Map("/posts").Post(select);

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
		router.Map("/posts").Post<TestEndpoints>(e => { received = e; return e.Handle; });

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
		router.Map("/posts").Post<TestEndpoints>(e => e.Handle);

		// Act
		var ex = Record.Exception(() => router.Lock(services.BuildServiceProvider(), services));

		// Assert
		var ioe = Assert.IsType<InvalidOperationException>(ex);
		Assert.Contains(nameof(TestEndpoints), ioe.InnerException?.Message);
	}
}
