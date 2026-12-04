// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Domain;
using Merlin.Routes.Matching;
using Microsoft.Extensions.DependencyInjection;

namespace Merlin.Routes.Building.GroupBuilder_Tests;

public class Map_Tests
{
	private static RouteMatch LockAndMatch(Router router, string path)
	{
		router.Lock(Substitute.For<IServiceProvider>(), new ServiceCollection());
		return router.Match(Method.Get, path);
	}

	public class Slashes
	{
		[Theory]
		[InlineData("/api", "/posts")]
		[InlineData("/api/", "/posts")]
		[InlineData("/api", "posts")]
		[InlineData("api", "/posts")]
		[InlineData("api", "posts")]
		[InlineData("/api/", "/posts/")]
		[InlineData(" /api ", " /posts ")]
		public void Joins_Prefix_And_Template_With_One_Slash(string prefix, string source)
		{
			// Arrange
			var router = new Router();
			var handler = Substitute.For<HandlerAsync>();

			// Act
			router.Group(prefix).Map(source).Get(handler);

			// Assert
			var matched = Assert.IsType<Matched>(LockAndMatch(router, "/api/posts"));
			Assert.Same(handler, matched.Handler.Value);
		}

		[Theory]
		[InlineData("/")]
		[InlineData("")]
		public void Root_Template_Maps_The_Prefix_Itself(string source)
		{
			// Arrange
			var router = new Router();
			var handler = Substitute.For<HandlerAsync>();

			// Act
			router.Group("/api").Map(source).Get(handler);

			// Assert
			var matched = Assert.IsType<Matched>(LockAndMatch(router, "/api"));
			Assert.Same(handler, matched.Handler.Value);
		}

		[Theory]
		[InlineData("/")]
		[InlineData("")]
		public void Root_Prefix_Is_Same_As_No_Group(string prefix)
		{
			// Arrange
			var router = new Router();
			var handler = Substitute.For<HandlerAsync>();

			// Act
			router.Group(prefix).Map("/posts").Get(handler);

			// Assert
			var matched = Assert.IsType<Matched>(LockAndMatch(router, "/posts"));
			Assert.Same(handler, matched.Handler.Value);
		}

		[Fact]
		public void Root_Prefix_Route_Conflicts_With_Same_Route_On_Router()
		{
			// Arrange
			var router = new Router();
			router.Map("/posts").Get(Substitute.For<HandlerAsync>());

			// Act
			var result = Record.Exception(() => router.Group("/").Map("/posts").Get(Substitute.For<HandlerAsync>()));

			// Assert
			Assert.IsType<InvalidOperationException>(result);
		}

		[Fact]
		public void Prefix_Literals_Are_Case_Insensitive()
		{
			// Arrange
			var router = new Router();
			var handler = Substitute.For<HandlerAsync>();

			// Act
			router.Group("/api").Map("/posts").Get(handler);

			// Assert
			var matched = Assert.IsType<Matched>(LockAndMatch(router, "/API/posts"));
			Assert.Same(handler, matched.Handler.Value);
		}
	}

	public class Params
	{
		[Fact]
		public void Captures_Param_In_Prefix()
		{
			// Arrange
			var router = new Router();
			var id = Rnd.Int;
			var slug = Rnd.Str;

			// Act
			router.Group("/users/{id:int}").Map("/posts/{slug}").Get(Substitute.For<HandlerAsync>());

			// Assert
			var matched = Assert.IsType<Matched>(LockAndMatch(router, $"/users/{id}/posts/{slug}"));
			Assert.Equal(id, Assert.IsType<int>(matched.Values["id"]));
			Assert.Equal(slug, Assert.IsType<string>(matched.Values["slug"]));
		}

		[Fact]
		public void Prefix_Param_That_Does_Not_Parse_Is_Not_Found()
		{
			// Arrange
			var router = new Router();

			// Act
			router.Group("/users/{id:int}").Map("/posts").Get(Substitute.For<HandlerAsync>());

			// Assert
			Assert.IsType<NotFound>(LockAndMatch(router, $"/users/{Rnd.Str}/posts"));
		}

		[Fact]
		public void Uses_Custom_Param_Types_In_Prefix()
		{
			// Arrange
			var router = new Router();
			router.Types.Add<decimal>("money");

			// Act
			var result = Record.Exception(() => router.Group("/{price:money}").Map("/posts"));

			// Assert
			Assert.Null(result);
		}

		[Fact]
		public void Repeating_Prefix_Param_Name_In_Template_Throws()
		{
			// Arrange
			var router = new Router();
			var group = router.Group("/users/{id:int}");

			// Act
			var result = Record.Exception(() => group.Map("/posts/{id:int}"));

			// Assert
			var ex = Assert.IsType<InvalidOperationException>(result);
			Assert.Contains("repeats a parameter name", ex.Message);
		}

		[Fact]
		public void Prefix_Param_Conflicts_With_Sibling_Of_Same_Type_And_Different_Name()
		{
			// Arrange
			var router = new Router();
			router.Map("/users/{userId:int}").Get(Substitute.For<HandlerAsync>());

			// Act
			var result = Record.Exception(() => router.Group("/users/{id:int}").Map("/posts").Get(Substitute.For<HandlerAsync>()));

			// Assert
			var ex = Assert.IsType<InvalidOperationException>(result);
			Assert.Contains("conflicts with", ex.Message);
		}

		[Fact]
		public void Catch_All_In_Prefix_Throws_When_Template_Has_Segments()
		{
			// Arrange
			var router = new Router();
			var group = router.Group("/files/{path:*}");

			// Act
			var result = Record.Exception(() => group.Map("/posts"));

			// Assert
			var ex = Assert.IsType<InvalidOperationException>(result);
			Assert.Contains("catch-all must be the last segment", ex.Message);
		}

		[Fact]
		public void Catch_All_In_Template_Is_Captured()
		{
			// Arrange
			var router = new Router();

			// Act
			router.Group("/api").Map("/files/{path:*}").Get(Substitute.For<HandlerAsync>());

			// Assert
			var matched = Assert.IsType<Matched>(LockAndMatch(router, "/api/files/a/b.txt"));
			Assert.Equal("a/b.txt", matched.Values["path"]);
		}
	}

	public class Names
	{
		[Fact]
		public void Name_Is_Shared_With_Router()
		{
			// Arrange
			var router = new Router();
			var name = Rnd.Str;
			router.Group("/api").Map("/posts", name);

			// Act
			var result = Record.Exception(() => router.Map("/posts", name));

			// Assert
			var ex = Assert.IsType<InvalidOperationException>(result);
			Assert.Contains(name, ex.Message);
		}

		[Fact]
		public void Name_Is_Shared_Between_Groups()
		{
			// Arrange
			var router = new Router();
			var name = Rnd.Str;
			router.Group("/api").Map("/posts", name);

			// Act
			var result = Record.Exception(() => router.Group("/admin").Map("/posts", name));

			// Assert
			var ex = Assert.IsType<InvalidOperationException>(result);
			Assert.Contains(name, ex.Message);
		}
	}

	[Fact]
	public void Invalid_Template_Throws()
	{
		// Arrange
		var router = new Router();

		// Act
		var result = Record.Exception(() => router.Group("/api").Map("/{id"));

		// Assert
		Assert.IsType<InvalidOperationException>(result);
	}

	[Fact]
	public void Invalid_Prefix_Throws_On_Map()
	{
		// Arrange
		var router = new Router();
		var group = router.Group("/{api");

		// Act
		var result = Record.Exception(() => group.Map("/posts"));

		// Assert
		Assert.IsType<InvalidOperationException>(result);
	}
}
