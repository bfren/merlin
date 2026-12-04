// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Domain;
using Microsoft.Extensions.DependencyInjection;

namespace Merlin.Routes.Router_Tests;

public class Map_Tests
{
	[Fact]
	public void Uses_Custom_Param_Types()
	{
		// Arrange
		var router = new Router();
		router.Types.Add<decimal>("money");

		// Act
		var result = Record.Exception(() => router.Map("/{price:money}"));

		// Assert
		Assert.Null(result);
	}

	[Fact]
	public void Invalid_Template_Throws()
	{
		// Arrange
		var router = new Router();

		// Act
		var result = Record.Exception(() => router.Map("/{id"));

		// Assert
		Assert.IsType<InvalidOperationException>(result);
	}

	[Fact]
	public void Throws_When_Locked()
	{
		// Arrange
		var router = new Router();
		router.Lock(Substitute.For<IServiceProvider>(), new ServiceCollection());

		// Act
		var result = Record.Exception(() => router.Map("/posts"));

		// Assert
		var ex = Assert.IsType<InvalidOperationException>(result);
		Assert.Contains("locked", ex.Message);
	}

	public class Sources
	{
		// a duplicate route's error shows the template's source, so map the same route twice and read it
		private static string SourceOf(string? basePath, string[] groups, string source)
		{
			var router = new Router();
			if (basePath is not null)
			{
				_ = router.Base(basePath);
			}

			void Map()
			{
				var builder = groups.Length == 0
					? router.Map(source)
					: groups.Skip(1).Aggregate(router.Group(groups[0]), (g, p) => g.Group(p)).Map(source);
				_ = builder.Get(Substitute.For<HandlerAsync>());
			}

			Map();
			var ex = Assert.Throws<InvalidOperationException>(Map);
			return ex.Message;
		}

		[Theory]
		[InlineData(null, new string[0], "/posts", "/posts")]
		[InlineData(null, new string[0], "posts/", "/posts")]
		[InlineData(null, new string[0], "/", "/")]
		[InlineData(null, new[] { "/api" }, "/posts", "/api/posts")]
		[InlineData(null, new[] { "/api" }, "/", "/api")]
		[InlineData(null, new[] { "/api" }, "", "/api")]
		[InlineData(null, new[] { "/api", "/v1/" }, "/posts/", "/api/v1/posts")]
		[InlineData("/v1", new string[0], "/", "/v1")]
		[InlineData("/v1", new string[0], "/posts", "/v1/posts")]
		[InlineData("/v1", new[] { "/api" }, "/posts", "/v1/api/posts")]
		public void Source_Starts_With_One_Slash_And_Has_No_Empty_Segments(string? basePath, string[] groups, string source, string expected)
		{
			// Arrange

			// Act
			var result = SourceOf(basePath, groups, source);

			// Assert
			Assert.Equal($"GET {expected} is already mapped.", result);
		}

		[Fact]
		public void Invalid_Template_Error_Shows_Source_Without_Empty_Segments()
		{
			// Arrange
			var router = new Router();

			// Act
			var result = Record.Exception(() => router.Group("/api").Map("/{id"));

			// Assert
			var ex = Assert.IsType<InvalidOperationException>(result);
			Assert.Equal("'/api/{id': unbalanced braces in '{id'.", ex.Message);
		}
	}

	public class Nulls
	{
		[Fact]
		public void Null_Template_Throws()
		{
			// Arrange
			var router = new Router();

			// Act
			var result = Record.Exception(() => router.Map(null!));

			// Assert
			Assert.IsType<InvalidOperationException>(result);
		}

		[Fact]
		public void Null_Template_In_Group_Throws()
		{
			// Arrange
			var router = new Router();

			// Act
			var result = Record.Exception(() => router.Group("/api").Map(null!));

			// Assert
			Assert.IsType<InvalidOperationException>(result);
		}

		[Fact]
		public void Null_Group_Prefix_Throws_On_Map()
		{
			// Arrange
			var router = new Router();

			// Act
			var result = Record.Exception(() => router.Group(null!).Map("/posts"));

			// Assert
			Assert.IsType<InvalidOperationException>(result);
		}
	}

	public class Names
	{
		[Fact]
		public void Duplicate_Name_Throws()
		{
			// Arrange
			var router = new Router();
			var name = Rnd.Str;
			router.Map("/a", name);

			// Act
			var result = Record.Exception(() => router.Map("/b", name));

			// Assert
			var ex = Assert.IsType<InvalidOperationException>(result);
			Assert.Contains(name, ex.Message);
		}

		[Fact]
		public void Names_Are_Case_Sensitive()
		{
			// Arrange
			var router = new Router();
			router.Map("/a", "posts");

			// Act
			var result = Record.Exception(() => router.Map("/b", "POSTS"));

			// Assert
			Assert.Null(result);
		}

		[Fact]
		public void Unnamed_Routes_Do_Not_Conflict()
		{
			// Arrange
			var router = new Router();
			router.Map("/a");

			// Act
			var result = Record.Exception(() => router.Map("/b"));

			// Assert
			Assert.Null(result);
		}

		[Fact]
		public void Name_Is_Not_Used_When_Template_Is_Invalid()
		{
			// Arrange
			var router = new Router();
			var name = Rnd.Str;
			Assert.Throws<InvalidOperationException>(() => router.Map("/{id", name));

			// Act
			var result = Record.Exception(() => router.Map("/a", name));

			// Assert
			Assert.Null(result);
		}
	}
}
