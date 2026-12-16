// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Domain;
using Merlin.Routes.Matching;
using Microsoft.Extensions.DependencyInjection;

namespace Merlin.Routes.Router_Tests;

public class Base_Tests
{
	private static RouteMatch LockAndMatch(Router router, string path)
	{
		router.Lock(Substitute.For<IServiceProvider>(), new ServiceCollection());
		return router.Match(Method.Get, path);
	}

	[Fact]
	public void Returns_Same_Router()
	{
		// Arrange
		var router = new Router();

		// Act
		var result = router.Base("/v1");

		// Assert
		Assert.Same(router, result);
	}

	public class Prefixes
	{
		[Fact]
		public void Prefixes_Routes_Mapped_On_Router()
		{
			// Arrange
			var router = new Router();
			var handler = Substitute.For<HandlerAsync>();

			// Act
			router.Base("/v1").Map("/posts").Get(handler);

			// Assert
			router.Lock(Substitute.For<IServiceProvider>(), new ServiceCollection());
			Assert.Same(handler, Assert.IsType<Matched>(router.Match(Method.Get, "/v1/posts")).Handler.Value);
			Assert.IsType<NotFound>(router.Match(Method.Get, "/posts"));
		}

		[Fact]
		public void Root_Template_Maps_The_Base_Path_Itself()
		{
			// Arrange
			var router = new Router();
			var handler = Substitute.For<HandlerAsync>();

			// Act
			router.Base("/v1").Map("/").Get(handler);

			// Assert
			var matched = Assert.IsType<Matched>(LockAndMatch(router, "/v1"));
			Assert.Same(handler, matched.Handler.Value);
		}

		[Fact]
		public void Comes_Before_Group_Prefix()
		{
			// Arrange
			var router = new Router();
			var handler = Substitute.For<HandlerAsync>();
			router.Base("/v1");

			// Act
			router.Group("/api").Map("/posts").Get(handler);

			// Assert
			router.Lock(Substitute.For<IServiceProvider>(), new ServiceCollection());
			Assert.Same(handler, Assert.IsType<Matched>(router.Match(Method.Get, "/v1/api/posts")).Handler.Value);
			Assert.IsType<NotFound>(router.Match(Method.Get, "/api/v1/posts"));
		}

		[Fact]
		public void Comes_Before_Nested_Group_Prefixes()
		{
			// Arrange
			var router = new Router();
			var handler = Substitute.For<HandlerAsync>();
			router.Base("/v1");

			// Act
			router.Group("/api").Group("/admin").Map("/posts").Get(handler);

			// Assert
			var matched = Assert.IsType<Matched>(LockAndMatch(router, "/v1/api/admin/posts"));
			Assert.Same(handler, matched.Handler.Value);
		}

		[Fact]
		public void Prefixes_Group_Created_Before_Base_Path_Is_Set()
		{
			// Arrange
			var router = new Router();
			var handler = Substitute.For<HandlerAsync>();
			var api = router.Group("/api");
			router.Base("/v1");

			// Act
			api.Map("/posts").Get(handler);

			// Assert
			var matched = Assert.IsType<Matched>(LockAndMatch(router, "/v1/api/posts"));
			Assert.Same(handler, matched.Handler.Value);
		}

		[Theory]
		[InlineData("/v1")]
		[InlineData("v1")]
		[InlineData("/v1/")]
		[InlineData("v1/")]
		public void Joins_Base_Path_And_Template_With_One_Slash(string basePath)
		{
			// Arrange
			var router = new Router();
			var handler = Substitute.For<HandlerAsync>();

			// Act
			router.Base(basePath).Map("posts").Get(handler);

			// Assert
			var matched = Assert.IsType<Matched>(LockAndMatch(router, "/v1/posts"));
			Assert.Same(handler, matched.Handler.Value);
		}

		[Fact]
		public void Duplicate_Error_Shows_Full_Template()
		{
			// Arrange
			var router = new Router();
			router.Base("/v1").Map("/posts").Get(Substitute.For<HandlerAsync>());

			// Act
			var result = Record.Exception(() => router.Map("/posts").Get(Substitute.For<HandlerAsync>()));

			// Assert
			var ex = Assert.IsType<InvalidOperationException>(result);
			Assert.Equal("GET /v1/posts is already mapped.", ex.Message);
		}
	}

	public class Errors
	{
		[Theory]
		[InlineData("/{tenant}")]
		[InlineData("/v1/{tenant}")]
		[InlineData("/{id:int}/api")]
		[InlineData("/{path:*}")]
		public void Param_Throws_Naming_Base_Path_And_Group(string basePath)
		{
			// Arrange
			var router = new Router();

			// Act
			var result = Record.Exception(() => router.Base(basePath));

			// Assert
			var ex = Assert.IsType<InvalidOperationException>(result);
			Assert.Equal($"Base path '{basePath.Trim('/')}' cannot have params - use Group() instead.", ex.Message);
		}

		[Fact]
		public void Second_Call_Throws_Naming_Base_Path_Already_Set()
		{
			// Arrange
			var router = new Router();
			var first = Rnd.Str;
			var second = Rnd.Str;
			router.Base(first);

			// Act
			var result = Record.Exception(() => router.Base(second));

			// Assert
			var ex = Assert.IsType<InvalidOperationException>(result);
			Assert.Contains(first, ex.Message);
		}

		[Fact]
		public void Throws_After_Route_Is_Mapped()
		{
			// Arrange
			var router = new Router();
			router.Map("/posts").Get(Substitute.For<HandlerAsync>());

			// Act
			var result = Record.Exception(() => router.Base("/v1"));

			// Assert
			Assert.IsType<InvalidOperationException>(result);
		}

		[Fact]
		public void Null_Base_Path_Throws()
		{
			// Arrange
			var router = new Router();

			// Act
			var result = Record.Exception(() => router.Base(null!));

			// Assert
			Assert.IsType<InvalidOperationException>(result);
		}

		[Fact]
		public void Throws_After_Route_Is_Mapped_Without_Handlers()
		{
			// Arrange
			// the builder could still add handlers after Base, and they would not be prefixed
			var router = new Router();
			var builder = router.Map("/posts");

			// Act
			var result = Record.Exception(() => router.Base("/v1"));

			// Assert
			Assert.IsType<InvalidOperationException>(result);
			Assert.NotNull(builder);
		}

		[Fact]
		public void Throws_After_Route_Is_Mapped_In_Group()
		{
			// Arrange
			var router = new Router();
			router.Group("/api").Map("/posts").Get(Substitute.For<HandlerAsync>());

			// Act
			var result = Record.Exception(() => router.Base("/v1"));

			// Assert
			Assert.IsType<InvalidOperationException>(result);
		}

		[Fact]
		public void Does_Not_Throw_After_Group_With_No_Routes()
		{
			// Arrange
			var router = new Router();
			_ = router.Group("/api");

			// Act
			var result = Record.Exception(() => router.Base("/v1"));

			// Assert
			Assert.Null(result);
		}

		[Fact]
		public void Throws_After_Invalid_Template_Is_Rejected()
		{
			// Arrange
			// Map sets the base path before parsing, so even a rejected template fixes it
			var router = new Router();
			Assert.Throws<InvalidOperationException>(() => router.Map("/{id"));

			// Act
			var result = Record.Exception(() => router.Base("/v1"));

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
		public void Empty_Base_Path_Throws(string basePath)
		{
			// Arrange
			var router = new Router();

			// Act
			var result = Record.Exception(() => router.Base(basePath));

			// Assert
			Assert.IsType<InvalidOperationException>(result);
		}

		[Fact]
		public void Empty_Base_Path_Does_Not_Set_It()
		{
			// Arrange
			var router = new Router();
			var handler = Substitute.For<HandlerAsync>();
			_ = Record.Exception(() => router.Base("/"));

			// Act
			router.Base("/v1").Map("/posts").Get(handler);

			// Assert
			var matched = Assert.IsType<Matched>(LockAndMatch(router, "/v1/posts"));
			Assert.Same(handler, matched.Handler.Value);
		}

		[Fact]
		public void Throws_When_Locked()
		{
			// Arrange
			var router = new Router();
			router.Lock(Substitute.For<IServiceProvider>(), new ServiceCollection());

			// Act
			var result = Record.Exception(() => router.Base("/v1"));

			// Assert
			var ex = Assert.IsType<InvalidOperationException>(result);
			Assert.Contains("locked", ex.Message);
		}
	}
}
