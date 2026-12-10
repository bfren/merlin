// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Domain;
using Merlin.Routes.Matching;
using Merlin.Routes.Templates;
using Microsoft.Extensions.DependencyInjection;
using Wrap;

namespace Merlin.Routes.Router_Tests;

public partial class Lock_Tests
{
	private static IServiceProvider NewProvider() =>
		Substitute.For<IServiceProvider>();

	// factories are internal now, so add them to the router directly rather than through RouteBuilder
	private static void AddFactory(Router router, Method method, string source, HandlerFactory factory) =>
		router.Add(method, Template.Parse(source, router.Types), new(M.None), factory);

	// a factory returning a new handler, so the handler's origin can be checked
	private static (HandlerFactory Factory, HandlerAsync Handler) NewFactory()
	{
		var handler = Substitute.For<HandlerAsync>();
		var factory = Substitute.For<HandlerFactory>();
		_ = factory(Arg.Any<Container>()).Returns(handler);
		return (factory, handler);
	}

	// a factory returning default(RequestHandler), which holds no handler
	private static HandlerFactory NoHandlerFactory()
	{
		var factory = Substitute.For<HandlerFactory>();
		_ = factory(Arg.Any<Container>()).Returns(default(RequestHandler));
		return factory;
	}

	public interface IThing;

	public sealed class Thing : IThing;

	// a router with one route whose factory resolves Thing, recording what it got
	private static (Router Router, Func<object?> Resolved) MapResolvingThing()
	{
		var router = new Router();
		object? resolved = null;
		AddFactory(router, Method.Get, "/things", c => { resolved = c.Get<Thing>(); return Substitute.For<HandlerAsync>(); });
		return (router, () => resolved);
	}

	private static IServiceProvider ProviderWith(Thing thing)
	{
		var sp = NewProvider();
		_ = sp.GetService(typeof(Thing)).Returns(thing);
		return sp;
	}

	public class Singletons
	{
		[Fact]
		public void Singleton_Is_Resolved()
		{
			// Arrange
			var (router, resolved) = MapResolvingThing();
			var thing = new Thing();
			var services = new ServiceCollection().AddSingleton(thing);

			// Act
			router.Lock(ProviderWith(thing), services);

			// Assert
			Assert.Same(thing, resolved());
		}

		[Theory]
		[InlineData(ServiceLifetime.Transient)]
		[InlineData(ServiceLifetime.Scoped)]
		public void Other_Lifetime_Throws_Naming_Type_And_Lifetime(ServiceLifetime lifetime)
		{
			// Arrange
			var (router, _) = MapResolvingThing();
			IServiceCollection services = new ServiceCollection();
			services.Add(new ServiceDescriptor(typeof(Thing), typeof(Thing), lifetime));

			// Act
			var result = Record.Exception(() => router.Lock(ProviderWith(new()), services));

			// Assert
			var ex = Assert.IsType<InvalidOperationException>(result);
			Assert.Contains("GET", ex.Message);
			Assert.Contains("/things", ex.Message);
			var inner = Assert.IsType<InvalidOperationException>(ex.InnerException);
			Assert.Contains(nameof(Thing), inner.Message);
			Assert.Contains(lifetime.ToString(), inner.Message);
		}

		[Fact]
		public void Last_Registration_Decides_Lifetime()
		{
			// Arrange
			var (singletonLast, _) = MapResolvingThing();
			var (transientLast, _) = MapResolvingThing();
			var thing = new Thing();

			// Act
			var a = Record.Exception(() => singletonLast.Lock(ProviderWith(thing), new ServiceCollection().AddTransient<Thing>().AddSingleton(thing)));
			var b = Record.Exception(() => transientLast.Lock(ProviderWith(thing), new ServiceCollection().AddSingleton(thing).AddTransient<Thing>()));

			// Assert
			Assert.Null(a);
			_ = Assert.IsType<InvalidOperationException>(b);
		}

		[Fact]
		public void Unregistered_Type_Throws_Naming_Type_Without_Asking_Provider()
		{
			// Arrange
			var (router, _) = MapResolvingThing();
			var sp = ProviderWith(new());
			sp.ClearReceivedCalls();

			// Act
			var result = Record.Exception(() => router.Lock(sp, new ServiceCollection()));

			// Assert
			var ex = Assert.IsType<InvalidOperationException>(result);
			var inner = Assert.IsType<InvalidOperationException>(ex.InnerException);
			Assert.Contains(nameof(Thing), inner.Message);
			Assert.Contains("not registered", inner.Message);
			Assert.Empty(sp.ReceivedCalls());
		}

		[Fact]
		public void Type_Registered_Only_As_Implementation_Of_Another_Service_Throws_Not_Registered()
		{
			// Arrange
			var (router, _) = MapResolvingThing();
			var services = new ServiceCollection();
			_ = services.AddSingleton<IThing, Thing>();

			// Act
			var result = Record.Exception(() => router.Lock(services.BuildServiceProvider(), services));

			// Assert
			var ex = Assert.IsType<InvalidOperationException>(result);
			var inner = Assert.IsType<InvalidOperationException>(ex.InnerException);
			Assert.Contains(nameof(Thing), inner.Message);
			Assert.Contains("not registered: handler factories", inner.Message);
		}

		[Fact]
		public void Plain_Handlers_Do_Not_Use_Provider()
		{
			// Arrange
			var router = new Router();
			var sp = NewProvider();
			router.Map("/a").Get(Substitute.For<Handler>());
			router.Map("/b").Get(Substitute.For<HandlerAsync>());

			// Act
			router.Lock(sp, new ServiceCollection());

			// Assert
			Assert.Empty(sp.ReceivedCalls());
		}

		// services the DI container provides for itself, which would get around the singleton check
		private static readonly Dictionary<string, Func<Container, object>> ContainerServices = new()
		{
			[nameof(IServiceProvider)] = c => c.Get<IServiceProvider>(),
			[nameof(IServiceScopeFactory)] = c => c.Get<IServiceScopeFactory>(),
			[nameof(IKeyedServiceProvider)] = c => c.Get<IKeyedServiceProvider>(),
			[nameof(IServiceProviderIsService)] = c => c.Get<IServiceProviderIsService>(),
		};

		[Theory]
		[InlineData(nameof(IServiceProvider))]
		[InlineData(nameof(IServiceScopeFactory))]
		[InlineData(nameof(IKeyedServiceProvider))]
		[InlineData(nameof(IServiceProviderIsService))]
		public void Container_Service_Throws_Not_Registered(string name)
		{
			// Arrange: a real provider, which does provide these services
			var router = new Router();
			var services = new ServiceCollection().AddScoped<Thing>();
			var sp = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
			AddFactory(router, Method.Get, "/things", c => { _ = ContainerServices[name](c); return Substitute.For<HandlerAsync>(); });

			// Act
			var result = Record.Exception(() => router.Lock(sp, services));

			// Assert
			var ex = Assert.IsType<InvalidOperationException>(result);
			var inner = Assert.IsType<InvalidOperationException>(ex.InnerException);
			Assert.Contains(name, inner.Message);
			Assert.Contains("not registered", inner.Message);
		}

		public interface IBox<T>;

		public sealed class Box<T> : IBox<T>;

		[Fact]
		public void Open_Generic_Singleton_Is_Resolved()
		{
			// Arrange
			var router = new Router();
			var services = new ServiceCollection().AddSingleton(typeof(IBox<>), typeof(Box<>));
			object? resolved = null;
			AddFactory(router, Method.Get, "/things", c => { resolved = c.Get<IBox<Thing>>(); return Substitute.For<HandlerAsync>(); });

			// Act
			router.Lock(services.BuildServiceProvider(), services);

			// Assert
			_ = Assert.IsType<Box<Thing>>(resolved);
		}

		[Fact]
		public void Open_Generic_With_Other_Lifetime_Throws_Naming_Lifetime()
		{
			// Arrange
			var router = new Router();
			var services = new ServiceCollection().AddTransient(typeof(IBox<>), typeof(Box<>));
			AddFactory(router, Method.Get, "/things", c => { _ = c.Get<IBox<Thing>>(); return Substitute.For<HandlerAsync>(); });

			// Act
			var result = Record.Exception(() => router.Lock(services.BuildServiceProvider(), services));

			// Assert
			var ex = Assert.IsType<InvalidOperationException>(result);
			var inner = Assert.IsType<InvalidOperationException>(ex.InnerException);
			Assert.Contains(nameof(ServiceLifetime.Transient), inner.Message);
		}

		[Fact]
		public void Closed_Registration_Beats_Open_Generic()
		{
			// Arrange: the open generic is transient, but the closed type is a singleton
			var router = new Router();
			var box = new Box<Thing>();
			var services = new ServiceCollection().AddTransient(typeof(IBox<>), typeof(Box<>)).AddSingleton<IBox<Thing>>(box);
			object? resolved = null;
			AddFactory(router, Method.Get, "/things", c => { resolved = c.Get<IBox<Thing>>(); return Substitute.For<HandlerAsync>(); });

			// Act
			router.Lock(services.BuildServiceProvider(), services);

			// Assert
			Assert.Same(box, resolved);
		}

		[Fact]
		public void Collection_Of_Singletons_Throws_Not_Registered()
		{
			// Arrange: IEnumerable<T> has no registration of its own (decided: not supported)
			var router = new Router();
			var services = new ServiceCollection().AddSingleton<Thing>();
			AddFactory(router, Method.Get, "/things", c => { _ = c.Get<IEnumerable<Thing>>(); return Substitute.For<HandlerAsync>(); });

			// Act
			var result = Record.Exception(() => router.Lock(services.BuildServiceProvider(), services));

			// Assert
			var ex = Assert.IsType<InvalidOperationException>(result);
			var inner = Assert.IsType<InvalidOperationException>(ex.InnerException);
			Assert.Contains("not registered", inner.Message);
		}
	}

	public class Factories
	{
		private static readonly string[] All =
			[Method.Get.Value, Method.Head.Value, Method.Post.Value, Method.Put.Value, Method.Patch.Value, Method.Delete.Value, Method.Trace.Value];

		public static TheoryData<string> Methods =>
			[.. All];

		[Theory]
		[MemberData(nameof(Methods))]
		public void Calls_Each_Factory_Once(string method)
		{
			// Arrange
			var router = new Router();
			var (literal, _) = NewFactory();
			var (param, _) = NewFactory();
			var (catchAll, _) = NewFactory();
			var m = Method.Wrap(method);
			router.Add(m, Template.Parse("/posts", router.Types), new(M.None), literal);
			router.Add(m, Template.Parse("/posts/{id:int}", router.Types), new(M.None), param);
			router.Add(m, Template.Parse("/files/{path:*}", router.Types), new(M.None), catchAll);

			// Act
			router.Lock(NewProvider(), new ServiceCollection());

			// Assert
			_ = literal.Received(1).Invoke(Arg.Any<Container>());
			_ = param.Received(1).Invoke(Arg.Any<Container>());
			_ = catchAll.Received(1).Invoke(Arg.Any<Container>());
		}

		[Fact]
		public void Calls_Factories_For_Every_Method()
		{
			// Arrange
			var router = new Router();
			var factories = All.Select(m => (Method: Method.Wrap(m), NewFactory().Factory)).ToList();
			foreach (var (method, factory) in factories)
			{
				router.Add(method, Template.Parse("/posts", router.Types), new(M.None), factory);
			}

			// Act
			router.Lock(NewProvider(), new ServiceCollection());

			// Assert
			Assert.All(factories, x => x.Factory.Received(1).Invoke(Arg.Any<Container>()));
		}

		[Fact]
		public void Factory_Resolves_Services_From_Given_Provider()
		{
			// Arrange
			var router = new Router();
			var sp = NewProvider();
			var thing = new Thing();
			_ = sp.GetService(typeof(Thing)).Returns(thing);
			object? resolved = null;
			AddFactory(router, Method.Get, "/posts", c => { resolved = c.Get<Thing>(); return Substitute.For<HandlerAsync>(); });

			// Act
			router.Lock(sp, new ServiceCollection().AddSingleton(thing));

			// Assert
			Assert.Same(thing, resolved);
		}

		[Fact]
		public void Factory_Is_Not_Called_By_Match()
		{
			// Arrange
			var router = new Router();
			var (factory, _) = NewFactory();
			AddFactory(router, Method.Get, "/posts", factory);
			router.Lock(NewProvider(), new ServiceCollection());
			factory.ClearReceivedCalls();

			// Act
			_ = router.Match(Method.Get, "/posts");
			_ = router.Match(Method.Get, "/posts");

			// Assert
			Assert.Empty(factory.ReceivedCalls());
		}
	}

	public class Resolved
	{
		[Fact]
		public void Factory_Route_Is_Not_Matched_Before_Lock()
		{
			// Arrange
			var router = new Router();
			var (factory, _) = NewFactory();
			AddFactory(router, Method.Get, "/posts", factory);

			// Act
			var result = router.Match(Method.Get, "/posts");

			// Assert
			_ = Assert.IsType<NotFound>(result);
		}

		[Fact]
		public void Factory_Route_Is_Not_An_Allowed_Method_Before_Lock()
		{
			// Arrange
			var router = new Router();
			var (factory, _) = NewFactory();
			AddFactory(router, Method.Post, "/posts", factory);
			router.Add(Method.Put, Template.Parse("/posts", router.Types), new(M.None), _ => Substitute.For<HandlerAsync>());

			// Act
			var result = router.Match(Method.Get, "/posts");

			// Assert
			_ = Assert.IsType<NotFound>(result);
		}

		[Fact]
		public void Catch_All_Factory_Route_Is_Not_Matched_Before_Lock()
		{
			// Arrange
			var router = new Router();
			var (factory, _) = NewFactory();
			AddFactory(router, Method.Get, "/files/{path:*}", factory);

			// Act
			var result = router.Match(Method.Get, "/files/a/b.txt");

			// Assert
			_ = Assert.IsType<NotFound>(result);
		}

		[Fact]
		public void Get_Factory_Route_Does_Not_Allow_Head_Before_Lock()
		{
			// Arrange
			var router = new Router();
			var (factory, _) = NewFactory();
			AddFactory(router, Method.Get, "/posts", factory);
			router.Add(Method.Put, Template.Parse("/posts", router.Types), new(M.None), _ => Substitute.For<HandlerAsync>());

			// Act
			var result = router.Match(Method.Head, "/posts");

			// Assert
			_ = Assert.IsType<NotFound>(result);
		}

		[Fact]
		public void Match_Returns_Handler_From_Factory()
		{
			// Arrange
			var router = new Router();
			var (factory, handler) = NewFactory();
			AddFactory(router, Method.Get, "/posts/{id:int}", factory);
			router.Lock(NewProvider(), new ServiceCollection());

			// Act
			var result = router.Match(Method.Get, $"/posts/{Rnd.Int}");

			// Assert
			Assert.Same(handler, Assert.IsType<Matched>(result).Handler.Value);
		}

		[Fact]
		public void Head_Falls_Back_To_Handler_From_Get_Factory()
		{
			// Arrange
			var router = new Router();
			var (factory, handler) = NewFactory();
			AddFactory(router, Method.Get, "/posts", factory);
			router.Lock(NewProvider(), new ServiceCollection());

			// Act
			var result = router.Match(Method.Head, "/posts");

			// Assert
			Assert.Same(handler, Assert.IsType<Matched>(result).Handler.Value);
		}

		[Fact]
		public void Catch_All_Returns_Handler_From_Factory()
		{
			// Arrange
			var router = new Router();
			var (factory, handler) = NewFactory();
			AddFactory(router, Method.Get, "/files/{path:*}", factory);
			router.Lock(NewProvider(), new ServiceCollection());

			// Act
			var result = router.Match(Method.Get, "/files/a/b.txt");

			// Assert
			Assert.Same(handler, Assert.IsType<Matched>(result).Handler.Value);
		}

		[Fact]
		public void Async_Handler_Is_Matched_Unchanged()
		{
			// Arrange
			var router = new Router();
			var handler = Substitute.For<HandlerAsync>();
			router.Map("/posts").Get(handler);

			// Act
			router.Lock(NewProvider(), new ServiceCollection());

			// Assert
			Assert.Same(handler, Assert.IsType<Matched>(router.Match(Method.Get, "/posts")).Handler.Value);
		}

		[Fact]
		public void Sync_Handler_Is_Matched_Unchanged()
		{
			// Arrange
			var router = new Router();
			var handler = Substitute.For<Handler>();
			router.Map("/posts").Get(handler);

			// Act
			router.Lock(NewProvider(), new ServiceCollection());

			// Assert
			var matched = Assert.IsType<Matched>(router.Match(Method.Get, "/posts"));
			Assert.Same(handler, matched.Handler.Value);
		}

		[Fact]
		public void Sync_Handler_From_Factory_Is_Matched_Unchanged()
		{
			// Arrange
			var router = new Router();
			var handler = Substitute.For<Handler>();
			AddFactory(router, Method.Get, "/posts", _ => handler);

			// Act
			router.Lock(NewProvider(), new ServiceCollection());

			// Assert
			var matched = Assert.IsType<Matched>(router.Match(Method.Get, "/posts"));
			Assert.Same(handler, matched.Handler.Value);
		}

		[Fact]
		public void Sync_Handler_Is_Not_Called_By_Lock()
		{
			// Arrange
			var router = new Router();
			var handler = Substitute.For<Handler>();
			router.Map("/posts").Get(handler);

			// Act
			router.Lock(NewProvider(), new ServiceCollection());

			// Assert
			Assert.Empty(handler.ReceivedCalls());
		}
	}

	public class Errors
	{
		[Fact]
		public void Factory_Returning_No_Handler_Throws_InvalidOperationException_Naming_Route()
		{
			// Arrange
			var router = new Router();
			AddFactory(router, Method.Post, "/posts/{id:int}", NoHandlerFactory());

			// Act
			var result = Record.Exception(() => router.Lock(NewProvider(), new ServiceCollection()));

			// Assert
			var ex = Assert.IsType<InvalidOperationException>(result);
			Assert.Contains("POST", ex.Message);
			Assert.Contains("/posts/{id:int}", ex.Message);
			var inner = Assert.IsType<InvalidOperationException>(ex.InnerException);
			Assert.Equal("The handler factory did not return a handler.", inner.Message);
		}

		[Fact]
		public void Catch_All_Factory_Returning_No_Handler_Names_Route()
		{
			// Arrange
			var router = new Router();
			AddFactory(router, Method.Get, "/files/{path:*}", NoHandlerFactory());

			// Act
			var result = Record.Exception(() => router.Lock(NewProvider(), new ServiceCollection()));

			// Assert
			var ex = Assert.IsType<InvalidOperationException>(result);
			Assert.Contains("GET", ex.Message);
			Assert.Contains("/files/{path:*}", ex.Message);
			var inner = Assert.IsType<InvalidOperationException>(ex.InnerException);
			Assert.Equal("The handler factory did not return a handler.", inner.Message);
		}

		[Fact]
		public void Factory_Throwing_Throws_InvalidOperationException_Naming_Route()
		{
			// Arrange
			var router = new Router();
			var inner = new InvalidOperationException(Rnd.Str);
			var factory = Substitute.For<HandlerFactory>();
			factory.When(x => x(Arg.Any<Container>())).Do(_ => throw inner);
			AddFactory(router, Method.Post, "/posts/{id:int}", factory);

			// Act
			var result = Record.Exception(() => router.Lock(NewProvider(), new ServiceCollection()));

			// Assert
			var ex = Assert.IsType<InvalidOperationException>(result);
			Assert.Contains("POST", ex.Message);
			Assert.Contains("/posts/{id:int}", ex.Message);
			Assert.Same(inner, ex.InnerException);
		}

		[Fact]
		public void Factory_Throwing_Message_Names_Method_By_Value()
		{
			// Arrange
			var router = new Router();
			var factory = Substitute.For<HandlerFactory>();
			factory.When(x => x(Arg.Any<Container>())).Do(_ => throw new InvalidOperationException(Rnd.Str));
			AddFactory(router, Method.Post, "/posts", factory);

			// Act
			var result = Record.Exception(() => router.Lock(NewProvider(), new ServiceCollection()));

			// Assert
			var ex = Assert.IsType<InvalidOperationException>(result);
			Assert.Equal("POST /posts: the handler factory failed.", ex.Message);
		}

		[Fact]
		public void Catch_All_Factory_Throwing_Names_Route()
		{
			// Arrange
			var router = new Router();
			var inner = new InvalidOperationException(Rnd.Str);
			var factory = Substitute.For<HandlerFactory>();
			factory.When(x => x(Arg.Any<Container>())).Do(_ => throw inner);
			AddFactory(router, Method.Get, "/files/{path:*}", factory);

			// Act
			var result = Record.Exception(() => router.Lock(NewProvider(), new ServiceCollection()));

			// Assert
			var ex = Assert.IsType<InvalidOperationException>(result);
			Assert.Contains("GET", ex.Message);
			Assert.Contains("/files/{path:*}", ex.Message);
			Assert.Same(inner, ex.InnerException);
		}

		[Fact]
		public void Map_After_Lock_Throws()
		{
			// Arrange
			var router = new Router();
			router.Lock(NewProvider(), new ServiceCollection());

			// Act
			var result = Record.Exception(() => router.Map("/posts"));

			// Assert
			var ex = Assert.IsType<InvalidOperationException>(result);
			Assert.Contains("locked", ex.Message);
		}

		[Fact]
		public void Locking_Twice_Throws()
		{
			// Arrange
			var router = new Router();
			router.Lock(NewProvider(), new ServiceCollection());

			// Act
			var result = Record.Exception(() => router.Lock(NewProvider(), new ServiceCollection()));

			// Assert
			_ = Assert.IsType<InvalidOperationException>(result);
		}

		[Fact]
		public void Locking_Twice_Does_Not_Call_Factory_Again()
		{
			// Arrange
			var router = new Router();
			var (factory, _) = NewFactory();
			AddFactory(router, Method.Get, "/posts", factory);
			router.Lock(NewProvider(), new ServiceCollection());

			// Act
			_ = Record.Exception(() => router.Lock(NewProvider(), new ServiceCollection()));

			// Assert
			_ = factory.Received(1).Invoke(Arg.Any<Container>());
		}
	}
}
