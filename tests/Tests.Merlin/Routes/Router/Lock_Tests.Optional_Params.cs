// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Domain;
using Merlin.Routes.Matching;
using Microsoft.Extensions.DependencyInjection;

namespace Merlin.Routes.Router_Tests;

public partial class Lock_Tests
{
	public class Optional_Params
	{
		// an optional param is added as two routes (without and with its segment), so its factory is called for each
		[Fact]
		public void Calls_Factory_Once_For_Each_Route()
		{
			// Arrange
			var router = new Router();
			var (factory, _) = NewFactory();
			AddFactory(router, Method.Get, "/posts/{id:int?}", factory);

			// Act
			router.Lock(NewProvider(), new ServiceCollection());

			// Assert
			_ = factory.Received(2).Invoke(Arg.Any<Container>());
		}

		[Fact]
		public void Resolves_Handler_With_And_Without_Segment()
		{
			// Arrange
			var router = new Router();
			var (factory, handler) = NewFactory();
			AddFactory(router, Method.Get, "/posts/{id:int?}", factory);

			// Act
			router.Lock(NewProvider(), new ServiceCollection());

			// Assert
			Assert.Same(handler, Assert.IsType<Matched>(router.Match(Method.Get, "/posts")).Handler.Value);
			Assert.Same(handler, Assert.IsType<Matched>(router.Match(Method.Get, "/posts/42")).Handler.Value);
		}

		[Fact]
		public void Factory_Error_Names_Optional_Template()
		{
			// Arrange
			var router = new Router();
			var factory = Substitute.For<HandlerFactory>();
			_ = factory(Arg.Any<Container>()).Returns(_ => throw new InvalidOperationException(Rnd.Str));
			AddFactory(router, Method.Get, "/posts/{id:int?}", factory);

			// Act
			var result = Record.Exception(() => router.Lock(NewProvider(), new ServiceCollection()));

			// Assert
			var ex = Assert.IsType<InvalidOperationException>(result);
			Assert.Equal("GET /posts/{id:int?}: the handler factory failed.", ex.Message);
		}
	}
}
