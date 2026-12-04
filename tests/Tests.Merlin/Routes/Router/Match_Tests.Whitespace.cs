// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Domain;
using Merlin.Routes.Matching;
using Microsoft.Extensions.DependencyInjection;

namespace Merlin.Routes.Router_Tests;

public partial class Match_Tests
{
	// Kestrel has already decoded %20, so spaces reach Match and must be kept as part of the value
	public class Whitespace
	{
		[Theory]
		[InlineData(" {0}")]
		[InlineData("{0} ")]
		[InlineData(" {0} ")]
		public void Param_Keeps_Spaces(string format)
		{
			// Arrange
			var router = new Router();
			var name = string.Format(format, Rnd.Str);
			router.Map("/hello/{name}").Get(NewHandler());

			router.Lock(Sp, new ServiceCollection());

			// Act
			var result = router.Match(Method.Get, $"/hello/{name}");

			// Assert
			var matched = Assert.IsType<Matched>(result);
			Assert.Equal(name, matched.Values["name"]);
		}

		[Fact]
		public void Param_Can_Be_Only_Spaces()
		{
			// Arrange
			var router = new Router();
			router.Map("/hello/{name}").Get(NewHandler());

			router.Lock(Sp, new ServiceCollection());

			// Act
			var result = router.Match(Method.Get, "/hello/ ");

			// Assert
			var matched = Assert.IsType<Matched>(result);
			Assert.Equal(" ", matched.Values["name"]);
		}

		[Fact]
		public void Catch_All_Keeps_Spaces_In_Each_Segment()
		{
			// Arrange
			var router = new Router();
			router.Map("/files/{path:*}").Get(NewHandler());

			router.Lock(Sp, new ServiceCollection());

			// Act
			var result = router.Match(Method.Get, "/files/notes /a.txt");

			// Assert
			var matched = Assert.IsType<Matched>(result);
			Assert.Equal("notes /a.txt", matched.Values["path"]);
		}

		[Fact]
		public void Catch_All_Keeps_Leading_And_Trailing_Spaces()
		{
			// Arrange
			var router = new Router();
			router.Map("/files/{path:*}").Get(NewHandler());

			router.Lock(Sp, new ServiceCollection());

			// Act
			var result = router.Match(Method.Get, "/files/ a/ /b ");

			// Assert
			var matched = Assert.IsType<Matched>(result);
			Assert.Equal(" a/ /b ", matched.Values["path"]);
		}

		// a typed param keeps whatever its parser does: int, like other number types, allows leading and trailing spaces
		[Fact]
		public void Typed_Param_Parses_As_Its_Type_Does()
		{
			// Arrange
			var router = new Router();
			router.Map("/posts/{id:int}").Get(NewHandler());

			router.Lock(Sp, new ServiceCollection());

			// Act
			var result = router.Match(Method.Get, "/posts/ 42 ");

			// Assert
			var matched = Assert.IsType<Matched>(result);
			Assert.Equal(42, matched.Values["id"]);
		}

		[Fact]
		public void Space_Segment_Is_Not_Removed()
		{
			// Arrange
			var router = new Router();
			router.Map("/posts").Get(NewHandler());

			router.Lock(Sp, new ServiceCollection());

			// Act
			var result = router.Match(Method.Get, "/posts/ ");

			// Assert
			Assert.IsType<NotFound>(result);
		}

		[Fact]
		public void Literal_With_Space_Does_Not_Match()
		{
			// Arrange
			var router = new Router();
			router.Map("/posts").Get(NewHandler());

			router.Lock(Sp, new ServiceCollection());

			// Act
			var result = router.Match(Method.Get, "/posts ");

			// Assert
			Assert.IsType<NotFound>(result);
		}
	}
}
