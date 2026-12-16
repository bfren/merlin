// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Domain;
using Merlin.Routes.Matching;
using Microsoft.Extensions.DependencyInjection;

namespace Merlin.Routes.Router_Tests;

public partial class Lock_Tests
{
	/// <summary>
	/// Hooks are composed with each route's handler once, at <see cref="Router.Lock"/> (issue #41), and the router's
	/// hooks once more, after the routes, for requests no route matches (issue #131).
	/// </summary>
	public class Hooks
	{
		// a hook that ignores the handler it is given and returns a known one, so the composed handler can be checked
		private static (Hook Hook, HandlerAsync Handler) NewHook()
		{
			var handler = Substitute.For<HandlerAsync>();
			var hook = Substitute.For<Hook>();
			_ = hook(Arg.Any<HandlerAsync>()).Returns(handler);
			return (hook, handler);
		}

		private static HandlerAsync? Matched(Router router, Method method, string path) =>
			Assert.IsType<Matched>(router.Match(method, path)).Handler.Value as HandlerAsync;

		[Fact]
		public void Route_Without_Hooks_Keeps_Its_Handler()
		{
			// Arrange
			var router = new Router();
			var (hook, _) = NewHook();
			var plain = Substitute.For<HandlerAsync>();
			router.Map("/plain").Get(plain);
			router.Group("/hooked").Use(hook).Map("/").Get(Substitute.For<HandlerAsync>());

			// Act
			router.Lock(NewProvider(), new ServiceCollection());

			// Assert
			Assert.Same(plain, Matched(router, Method.Get, "/plain"));
		}

		[Fact]
		public void Hooks_Are_Not_Called_By_Use()
		{
			// Arrange
			var router = new Router();
			var (hook, _) = NewHook();

			// Act
			router.Use(hook);
			router.Map("/").Get(Substitute.For<HandlerAsync>());

			// Assert
			Assert.Empty(hook.ReceivedCalls());
		}

		[Fact]
		public void Router_Hook_Wraps_Every_Route()
		{
			// Arrange
			var router = new Router();
			var (hook, hooked) = NewHook();
			router.Use(hook);
			router.Map("/a").Get(Substitute.For<HandlerAsync>());
			router.Group("/g").Map("/b").Get(Substitute.For<HandlerAsync>());

			// Act
			router.Lock(NewProvider(), new ServiceCollection());

			// Assert
			Assert.Same(hooked, Matched(router, Method.Get, "/a"));
			Assert.Same(hooked, Matched(router, Method.Get, "/g/b"));
		}

		[Fact]
		public void Router_Hook_Wraps_Catch_All_Route()
		{
			// Arrange
			var router = new Router();
			var (hook, hooked) = NewHook();
			router.Use(hook);
			router.Map("/files/{path:*}").Get(Substitute.For<HandlerAsync>());

			// Act
			router.Lock(NewProvider(), new ServiceCollection());

			// Assert
			Assert.Same(hooked, Matched(router, Method.Get, "/files/a/b"));
		}

		[Fact]
		public void Hook_Gets_Route_Handler_As_Next()
		{
			// Arrange
			var router = new Router();
			var (hook, _) = NewHook();
			var handler = Substitute.For<HandlerAsync>();
			router.Use(hook);
			router.Map("/").Get(handler);

			// Act
			router.Lock(NewProvider(), new ServiceCollection());

			// Assert
			_ = hook.Received(1).Invoke(handler);
		}

		[Fact]
		public void Hook_Is_Called_Once_For_Each_Method()
		{
			// Arrange
			var router = new Router();
			var (hook, _) = NewHook();
			router.Use(hook);
			router.Map("/").Get(Substitute.For<HandlerAsync>()).Post(Substitute.For<HandlerAsync>());

			// Act
			router.Lock(NewProvider(), new ServiceCollection());

			// Assert: GET, POST and unmatched requests
			_ = hook.Received(3).Invoke(Arg.Any<HandlerAsync>());
		}

		[Fact]
		public void Hook_Is_Called_For_Each_Route_Of_Optional_Param()
		{
			// Arrange
			var router = new Router();
			var (hook, hooked) = NewHook();
			router.Use(hook);
			router.Map("/posts/{id:int?}").Get(Substitute.For<HandlerAsync>());

			// Act
			router.Lock(NewProvider(), new ServiceCollection());

			// Assert: /posts, /posts/{id:int} and unmatched requests
			_ = hook.Received(3).Invoke(Arg.Any<HandlerAsync>());
			Assert.Same(hooked, Matched(router, Method.Get, "/posts"));
			Assert.Same(hooked, Matched(router, Method.Get, "/posts/42"));
		}

		[Fact]
		public void Head_Falls_Back_To_Hooked_Get_Handler()
		{
			// Arrange
			var router = new Router();
			var (hook, hooked) = NewHook();
			router.Use(hook);
			router.Map("/").Get(Substitute.For<HandlerAsync>());

			// Act
			router.Lock(NewProvider(), new ServiceCollection());

			// Assert
			Assert.Same(hooked, Matched(router, Method.Head, "/"));
		}

		[Fact]
		public void Group_Hook_Wraps_Only_Routes_In_The_Group()
		{
			// Arrange
			var router = new Router();
			var (hook, hooked) = NewHook();
			var outside = Substitute.For<HandlerAsync>();
			var group = router.Group("/admin").Use(hook);
			group.Map("/users").Get(Substitute.For<HandlerAsync>());
			router.Map("/users").Get(outside);

			// Act
			router.Lock(NewProvider(), new ServiceCollection());

			// Assert
			Assert.Same(hooked, Matched(router, Method.Get, "/admin/users"));
			Assert.Same(outside, Matched(router, Method.Get, "/users"));
		}

		[Fact]
		public void Group_Hook_Wraps_Nested_Groups()
		{
			// Arrange
			var router = new Router();
			var (hook, hooked) = NewHook();
			router.Group("/admin").Use(hook).Group("/v1").Map("/users").Get(Substitute.For<HandlerAsync>());

			// Act
			router.Lock(NewProvider(), new ServiceCollection());

			// Assert
			Assert.Same(hooked, Matched(router, Method.Get, "/admin/v1/users"));
		}

		[Fact]
		public void Group_Hook_Does_Not_Wrap_Another_Group_With_The_Same_Prefix()
		{
			// Arrange
			var router = new Router();
			var (hook, hooked) = NewHook();
			var other = Substitute.For<HandlerAsync>();
			router.Group("/admin").Use(hook).Map("/users").Get(Substitute.For<HandlerAsync>());
			router.Group("/admin").Map("/audit").Get(other);

			// Act
			router.Lock(NewProvider(), new ServiceCollection());

			// Assert: hooks belong to the group they were used on, not to its prefix
			Assert.Same(hooked, Matched(router, Method.Get, "/admin/users"));
			Assert.Same(other, Matched(router, Method.Get, "/admin/audit"));
		}

		[Fact]
		public void Group_Hook_Wraps_Route_Chained_From_A_Route_In_The_Group()
		{
			// Arrange
			var router = new Router();
			var (hook, hooked) = NewHook();
			router.Group("/admin").Use(hook)
				.Map("/a").Get(Substitute.For<HandlerAsync>())
				.Map("/b").Get(Substitute.For<HandlerAsync>());

			// Act
			router.Lock(NewProvider(), new ServiceCollection());

			// Assert
			Assert.Same(hooked, Matched(router, Method.Get, "/admin/a"));
			Assert.Same(hooked, Matched(router, Method.Get, "/admin/b"));
		}

		[Fact]
		public void Group_Hook_Wraps_Group_Chained_From_A_Route_In_The_Group()
		{
			// Arrange
			var router = new Router();
			var (hook, hooked) = NewHook();
			router.Group("/admin").Use(hook)
				.Map("/a").Get(Substitute.For<HandlerAsync>())
				.Group("/v1").Map("/b").Get(Substitute.For<HandlerAsync>());

			// Act
			router.Lock(NewProvider(), new ServiceCollection());

			// Assert
			Assert.Same(hooked, Matched(router, Method.Get, "/admin/v1/b"));
		}

		[Fact]
		public void Group_Hook_Used_After_Map_Wraps_Routes_Mapped_Before()
		{
			// Arrange
			var router = new Router();
			var (hook, hooked) = NewHook();
			var group = router.Group("/admin");
			group.Map("/users").Get(Substitute.For<HandlerAsync>());
			_ = group.Use(hook);

			// Act
			router.Lock(NewProvider(), new ServiceCollection());

			// Assert
			Assert.Same(hooked, Matched(router, Method.Get, "/admin/users"));
		}

		[Fact]
		public void Router_Hook_Used_After_Map_Wraps_Routes_Mapped_Before()
		{
			// Arrange
			var router = new Router();
			var (hook, hooked) = NewHook();
			router.Map("/").Get(Substitute.For<HandlerAsync>());
			router.Use(hook);

			// Act
			router.Lock(NewProvider(), new ServiceCollection());

			// Assert
			Assert.Same(hooked, Matched(router, Method.Get, "/"));
		}

		[Fact]
		public void Route_Hook_Wraps_Every_Method_Of_Its_Template_Only()
		{
			// Arrange
			var router = new Router();
			var (hook, hooked) = NewHook();
			var other = Substitute.For<HandlerAsync>();
			router.Map("/a").Use(hook).Get(Substitute.For<HandlerAsync>()).Post(Substitute.For<HandlerAsync>())
				.Map("/b").Get(other);

			// Act
			router.Lock(NewProvider(), new ServiceCollection());

			// Assert
			Assert.Same(hooked, Matched(router, Method.Get, "/a"));
			Assert.Same(hooked, Matched(router, Method.Post, "/a"));
			Assert.Same(other, Matched(router, Method.Get, "/b"));
		}

		[Fact]
		public void Sync_Handler_Is_Passed_As_Next()
		{
			// Arrange
			var router = new Router();
			var (hook, hooked) = NewHook();
			router.Use(hook);
			router.Map("/").Get(Substitute.For<Handler>());

			// Act
			router.Lock(NewProvider(), new ServiceCollection());

			// Assert: the route and unmatched requests
			_ = hook.Received(2).Invoke(Arg.Any<HandlerAsync>());
			Assert.Same(hooked, Matched(router, Method.Get, "/"));
		}

		[Fact]
		public void Hook_Gets_Handler_From_Factory_As_Next()
		{
			// Arrange
			var router = new Router();
			var (hook, _) = NewHook();
			var thing = new Thing();
			var handler = Substitute.For<HandlerAsync>();
			router.Use(hook);
			router.Map("/").Get<Thing>(_ => handler);

			// Act
			router.Lock(ProviderWith(thing), new ServiceCollection().AddSingleton(thing));

			// Assert
			_ = hook.Received(1).Invoke(handler);
		}

		[Fact]
		public void Hooks_Nest_Router_Then_Group_Then_Nested_Group_Then_Route()
		{
			// Arrange
			var router = new Router();
			var calls = new List<string>();
			Hook Named(string name) => next => { calls.Add(name); return next; };
			router.Use(Named("router"));
			router.Group("/g").Use(Named("group")).Group("/n").Use(Named("nested"))
				.Map("/").Use(Named("route")).Get(Substitute.For<HandlerAsync>());

			// Act
			router.Lock(NewProvider(), new ServiceCollection());

			// Assert: the innermost hook wraps the handler first, so the outermost runs first on a request;
			// the last call is for unmatched requests, which only the router's hooks wrap
			Assert.Equal(["route", "nested", "group", "router", "router"], calls);
		}

		[Fact]
		public void Hooks_On_One_Level_Nest_In_The_Order_They_Were_Used()
		{
			// Arrange
			var router = new Router();
			var calls = new List<string>();
			Hook Named(string name) => next => { calls.Add(name); return next; };
			router.Use(Named("first"));
			router.Use(Named("second"));
			router.Map("/").Get(Substitute.For<HandlerAsync>());

			// Act
			router.Lock(NewProvider(), new ServiceCollection());

			// Assert: the first hook used is the outermost, for the route and then for unmatched requests
			Assert.Equal(["second", "first", "second", "first"], calls);
		}

		public class Factories
		{
			[Fact]
			public void Factory_Gets_Singleton()
			{
				// Arrange
				var router = new Router();
				var thing = new Thing();
				object? resolved = null;
				router.Use<Thing>(t => { resolved = t; return next => next; });
				router.Map("/").Get(Substitute.For<HandlerAsync>());

				// Act
				router.Lock(ProviderWith(thing), new ServiceCollection().AddSingleton(thing));

				// Assert
				Assert.Same(thing, resolved);
			}

			[Fact]
			public void Factory_Is_Called_Once_For_Each_Route()
			{
				// Arrange
				var router = new Router();
				var thing = new Thing();
				var count = 0;
				router.Group("/g").Use<Thing>(_ => { count++; return next => next; })
					.Map("/a").Get(Substitute.For<HandlerAsync>()).Post(Substitute.For<HandlerAsync>())
					.Map("/b/{id:int?}").Get(Substitute.For<HandlerAsync>());

				// Act
				router.Lock(ProviderWith(thing), new ServiceCollection().AddSingleton(thing));

				// Assert: GET and POST /g/a, then /g/b and /g/b/{id:int}
				Assert.Equal(4, count);
			}

			[Fact]
			public void Route_Factory_Gets_Singleton()
			{
				// Arrange
				var router = new Router();
				var thing = new Thing();
				object? resolved = null;
				router.Map("/").Use<Thing>(t => { resolved = t; return next => next; }).Get(Substitute.For<HandlerAsync>());

				// Act
				router.Lock(ProviderWith(thing), new ServiceCollection().AddSingleton(thing));

				// Assert
				Assert.Same(thing, resolved);
			}

			[Fact]
			public void Factory_Is_Not_Called_By_Use()
			{
				// Arrange
				var router = new Router();
				var count = 0;

				// Act
				router.Use<Thing>(_ => { count++; return next => next; });
				router.Map("/").Get(Substitute.For<HandlerAsync>());

				// Assert
				Assert.Equal(0, count);
			}

			[Fact]
			public void Factory_Throwing_Throws_InvalidOperationException_Naming_Route()
			{
				// Arrange
				var router = new Router();
				var inner = new InvalidOperationException(Rnd.Str);
				router.Use<Thing>(_ => throw inner);
				router.Map("/posts/{id:int}").Get(Substitute.For<HandlerAsync>());

				// Act
				var result = Record.Exception(() => router.Lock(ProviderWith(new()), new ServiceCollection().AddSingleton<Thing>()));

				// Assert
				var ex = Assert.IsType<InvalidOperationException>(result);
				Assert.Equal("GET /posts/{id:int}: the hook factory failed.", ex.Message);
				Assert.Same(inner, ex.InnerException);
			}

			[Fact]
			public void Factory_Throwing_With_No_Routes_Throws_InvalidOperationException_Naming_Unmatched_Requests()
			{
				// Arrange
				var router = new Router();
				var inner = new InvalidOperationException(Rnd.Str);
				router.Use<Thing>(_ => throw inner);

				// Act
				var result = Record.Exception(() => router.Lock(ProviderWith(new()), new ServiceCollection().AddSingleton<Thing>()));

				// Assert
				var ex = Assert.IsType<InvalidOperationException>(result);
				Assert.Equal("Unmatched requests: the hook factory failed.", ex.Message);
				Assert.Same(inner, ex.InnerException);
			}

			[Fact]
			public void Scoped_Service_Throws_Naming_Route()
			{
				// Arrange
				var router = new Router();
				router.Use<Thing>(_ => next => next);
				router.Map("/posts").Get(Substitute.For<HandlerAsync>());

				// Act
				var result = Record.Exception(() => router.Lock(ProviderWith(new()), new ServiceCollection().AddScoped<Thing>()));

				// Assert
				var ex = Assert.IsType<InvalidOperationException>(result);
				Assert.Equal("GET /posts: the hook factory failed.", ex.Message);
				var scoped = Assert.IsType<InvalidOperationException>(ex.InnerException);
				Assert.Contains(nameof(Thing), scoped.Message);
				Assert.Contains(nameof(ServiceLifetime.Scoped), scoped.Message);
			}
		}

		public class After_Lock
		{
			[Fact]
			public void Router_Use_Throws()
			{
				// Arrange
				var router = new Router();
				router.Lock(NewProvider(), new ServiceCollection());

				// Act
				var result = Record.Exception(() => router.Use(next => next));

				// Assert
				var ex = Assert.IsType<InvalidOperationException>(result);
				Assert.Contains("locked", ex.Message);
			}

			[Fact]
			public void Group_Use_Throws()
			{
				// Arrange
				var router = new Router();
				var group = router.Group("/g");
				router.Lock(NewProvider(), new ServiceCollection());

				// Act
				var result = Record.Exception(() => group.Use(next => next));

				// Assert
				var ex = Assert.IsType<InvalidOperationException>(result);
				Assert.Contains("locked", ex.Message);
			}

			[Fact]
			public void Route_Use_Throws()
			{
				// Arrange
				var router = new Router();
				var route = router.Map("/");
				router.Lock(NewProvider(), new ServiceCollection());

				// Act
				var result = Record.Exception(() => route.Use(next => next));

				// Assert
				var ex = Assert.IsType<InvalidOperationException>(result);
				Assert.Contains("locked", ex.Message);
			}

			[Fact]
			public void Router_Use_Factory_Throws()
			{
				// Arrange
				var router = new Router();
				router.Lock(NewProvider(), new ServiceCollection());

				// Act
				var result = Record.Exception(() => router.Use<Thing>(_ => next => next));

				// Assert
				var ex = Assert.IsType<InvalidOperationException>(result);
				Assert.Contains("locked", ex.Message);
			}
		}
	}
}
