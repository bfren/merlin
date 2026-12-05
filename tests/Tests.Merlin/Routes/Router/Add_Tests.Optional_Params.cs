// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Domain;

namespace Merlin.Routes.Router_Tests;

public partial class Add_Tests
{
	public class Optional_Params
	{
		[Theory]
		[InlineData("/posts/{id:int?}")]
		[InlineData("/{page:int?}")]
		[InlineData("/hello/{name:string?}")]
		public void Optional_Param_Is_Allowed(string source)
		{
			// Arrange
			var router = new Router();

			// Act
			var result = Add(router, Method.Get, source);

			// Assert
			Assert.Null(result);
		}

		[Theory]
		[InlineData("/posts", "/posts/{id:int?}")]
		[InlineData("/posts/{id:int?}", "/posts")]
		[InlineData("/", "/{page:int?}")]
		[InlineData("/{page:int?}", "/")]
		[InlineData("/posts/{id:int}", "/posts/{id:int}/{page:int?}")]
		[InlineData("/posts/{id:int}/{page:int?}", "/posts/{id:int}")]
		public void Route_Without_Segment_Already_Mapped_Throws(string first, string second)
		{
			// Arrange
			var router = new Router();
			Add(router, Method.Get, first);

			// Act
			var result = Add(router, Method.Get, second);

			// Assert
			var ex = Assert.IsType<InvalidOperationException>(result);
			Assert.Contains("already mapped", ex.Message);
		}

		[Theory]
		[InlineData("/posts/{id:int}", "/posts/{id:int?}")]
		[InlineData("/posts/{id:int?}", "/posts/{id:int}")]
		[InlineData("/posts/{id:int?}", "/posts/{id:int?}")]
		public void Route_With_Segment_Already_Mapped_Throws(string first, string second)
		{
			// Arrange
			var router = new Router();
			Add(router, Method.Get, first);

			// Act
			var result = Add(router, Method.Get, second);

			// Assert
			var ex = Assert.IsType<InvalidOperationException>(result);
			Assert.Contains("already mapped", ex.Message);
		}

		[Theory]
		[InlineData("/posts/{id:int?}", "/posts/{slug:string?}")]
		[InlineData("/posts/{slug:string?}", "/posts/{id:int?}")]
		public void Second_Optional_Param_At_Same_Point_Throws(string first, string second)
		{
			// Arrange
			var router = new Router();
			Add(router, Method.Get, first);

			// Act
			var result = Add(router, Method.Get, second);

			// Assert
			var ex = Assert.IsType<InvalidOperationException>(result);
			Assert.Contains("already mapped", ex.Message);
		}

		[Fact]
		public void Duplicate_Error_Names_Method_And_Optional_Template()
		{
			// Arrange
			var router = new Router();
			Add(router, Method.Get, "/posts");

			// Act
			var result = Add(router, Method.Get, "/posts/{id:int?}");

			// Assert
			var ex = Assert.IsType<InvalidOperationException>(result);
			Assert.Equal("GET /posts/{id:int?} is already mapped.", ex.Message);
		}

		[Theory]
		[InlineData("/posts/{num:int}/edit", "/posts/{id:int?}")]
		[InlineData("/posts/{id:int?}", "/posts/{num:int}/edit")]
		[InlineData("/posts/{slug}/edit", "/posts/{title:string?}")]
		public void Same_Type_With_Different_Name_Throws(string first, string second)
		{
			// Arrange
			var router = new Router();
			Add(router, Method.Get, first);

			// Act
			var result = Add(router, Method.Get, second);

			// Assert
			var ex = Assert.IsType<InvalidOperationException>(result);
			Assert.Contains("conflicts with", ex.Message);
		}

		[Theory]
		[InlineData("/posts/{id:int}/edit", "/posts/{id:int?}")]
		[InlineData("/posts/{slug}", "/posts/{id:int?}")]
		[InlineData("/posts/latest", "/posts/{id:int?}")]
		[InlineData("/posts/{id:int?}", "/posts/{id:int}/edit")]
		[InlineData("/files/{path:*}", "/files/{id:int?}")]
		[InlineData("/files/{id:int?}", "/files/{path:*}")]
		public void Different_Routes_Are_Allowed(string first, string second)
		{
			// Arrange
			var router = new Router();
			Add(router, Method.Get, first);

			// Act
			var result = Add(router, Method.Get, second);

			// Assert
			Assert.Null(result);
		}

		[Fact]
		public void Different_Methods_Do_Not_Conflict()
		{
			// Arrange
			var router = new Router();
			Add(router, Method.Get, "/posts");

			// Act
			var result = Add(router, Method.Post, "/posts/{id:int?}");

			// Assert
			Assert.Null(result);
		}
	}
}
