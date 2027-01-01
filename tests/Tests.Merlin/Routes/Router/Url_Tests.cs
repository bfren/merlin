// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Domain;
using Wrap;
using Wrap.Testing;

namespace Merlin.Routes.Router_Tests;

public partial class Url_Tests
{
	private const string NotFound = "Route '{Name}' not found.";

	private const string Missing = "Route value {Name} is missing for {Route}.";

	private const string NotValid = "Route value {Name} is not a valid {Type} for {Route}.";

	// names are registered by Map, so Url needs no handlers and no Lock
	private static Router MapOne(string template, string name)
	{
		var router = new Router();
		_ = router.Map(template, name);
		return router;
	}

	private static string? ContextOf(string function) =>
		R.Fail(string.Empty).WithContext(nameof(Router), function).Context;

	public class Literals
	{
		[Fact]
		public void Root_Route_Gives_Slash()
		{
			// Arrange
			var router = MapOne("/", "home");

			// Act
			var result = router.Url("home");

			// Assert
			result.AssertOk("/");
		}

		[Fact]
		public void Literal_Route_Gives_Its_Template()
		{
			// Arrange
			var router = MapOne("/about/team", "team");

			// Act
			var result = router.Url("team");

			// Assert
			result.AssertOk("/about/team");
		}

		[Fact]
		public void Keeps_Case_Of_Literals()
		{
			// Arrange
			var router = MapOne("/About/Team", "team");

			// Act
			var result = router.Url("team");

			// Assert
			result.AssertOk("/About/Team");
		}

		[Fact]
		public void Uses_Template_As_Parsed()
		{
			// Arrange
			var router = MapOne(" about//team/ ", "team");

			// Act
			var result = router.Url("team");

			// Assert
			result.AssertOk("/about/team");
		}

		[Fact]
		public void Includes_Base_Path()
		{
			// Arrange
			var router = new Router();
			_ = router.Base("/v1").Map("/posts", "posts");

			// Act
			var result = router.Url("posts");

			// Assert
			result.AssertOk("/v1/posts");
		}

		[Fact]
		public void Includes_Group_Prefixes()
		{
			// Arrange
			var router = new Router();
			_ = router.Base("/v1").Group("/api").Group("/admin").Map("/users", "users");

			// Act
			var result = router.Url("users");

			// Assert
			result.AssertOk("/v1/api/admin/users");
		}
	}

	public class Params
	{
		[Fact]
		public void Fills_Typed_Param()
		{
			// Arrange
			var id = Rnd.Int;
			var router = MapOne("/posts/{id:int}", "post");

			// Act
			var result = router.Url("post", ("id", id));

			// Assert
			result.AssertOk($"/posts/{id}");
		}

		[Fact]
		public void Fills_String_Param()
		{
			// Arrange
			var router = MapOne("/posts/{slug}", "post");

			// Act
			var result = router.Url("post", ("slug", "hello"));

			// Assert
			result.AssertOk("/posts/hello");
		}

		[Fact]
		public void Fills_Several_Params_In_Template_Order()
		{
			// Arrange
			var router = MapOne("/blog/{year:int}/{slug}", "post");

			// Act
			var result = router.Url("post", ("slug", "hello"), ("year", 2026));

			// Assert
			result.AssertOk("/blog/2026/hello");
		}

		[Fact]
		public void Finds_Values_By_Name_Ignoring_Case()
		{
			// Arrange
			var router = MapOne("/posts/{id:int}", "post");

			// Act
			var result = router.Url("post", ("ID", 42));

			// Assert
			result.AssertOk("/posts/42");
		}

		[Fact]
		public void Accepts_Any_Value_That_Parses_As_The_Param_Type()
		{
			// Arrange
			var router = MapOne("/posts/{id:int}", "post");

			// Act
			var result = router.Url("post", ("id", "42"));

			// Assert
			// the value is formatted, then parsed as the param's type: "42" parses as an int, so the URL matches
			result.AssertOk("/posts/42");
		}

		[Fact]
		public void Escapes_Value()
		{
			// Arrange
			var router = MapOne("/posts/{slug}", "post");

			// Act
			var result = router.Url("post", ("slug", "a b?c#d&e"));

			// Assert
			result.AssertOk("/posts/a%20b%3Fc%23d%26e");
		}

		[Fact]
		public void Slash_In_Value_Returns_Failure()
		{
			// Arrange
			var router = MapOne("/posts/{slug}", "post");

			// Act
			var result = router.Url("post", ("slug", "a/b"));

			// Assert
			// escaped to %2F the URL would reach this route, but Match does not decode %2F, so the handler would get a%2Fb
			result.AssertFailure(NotValid, "slug", typeof(string), "/posts/{slug}");
		}

		// a browser reads /posts/.. as /, so a value from a user could make a link go to another page (#253)
		[Theory]
		[InlineData(".")]
		[InlineData("..")]
		public void Dot_Segment_Returns_Failure(string value)
		{
			// Arrange
			var router = MapOne("/posts/{slug}", "post");

			// Act
			var result = router.Url("post", ("slug", value));

			// Assert
			result.AssertFailure(NotValid, "slug", typeof(string), "/posts/{slug}");
		}

		// only a whole segment of dots is special, and %2e%2e is escaped again, so a browser sees it as text
		[Theory]
		[InlineData("...", "/posts/...")]
		[InlineData("..a", "/posts/..a")]
		[InlineData("%2e%2e", "/posts/%252e%252e")]
		public void Other_Dots_Are_Kept(string value, string expected)
		{
			// Arrange
			var router = MapOne("/posts/{slug}", "post");

			// Act
			var result = router.Url("post", ("slug", value));

			// Assert
			result.AssertOk(expected);
		}

		[Fact]
		public void Null_Value_Is_Missing()
		{
			// Arrange
			var router = MapOne("/posts/{id:int}", "post");

			// Act
			var result = router.Url("post", ("id", null));

			// Assert
			result.AssertFailure(Missing, "id", "/posts/{id:int}");
		}
	}

	public class Optional_Params
	{
		[Fact]
		public void Leaves_Out_Segment_With_No_Value()
		{
			// Arrange
			var router = MapOne("/posts/{id:int?}", "posts");

			// Act
			var result = router.Url("posts");

			// Assert
			result.AssertOk("/posts");
		}

		[Fact]
		public void Leaves_Out_Segment_With_Null_Value()
		{
			// Arrange
			var router = MapOne("/posts/{id:int?}", "posts");

			// Act
			var result = router.Url("posts", ("id", null));

			// Assert
			result.AssertOk("/posts");
		}

		[Fact]
		public void Fills_Segment_With_Value()
		{
			// Arrange
			var id = Rnd.Int;
			var router = MapOne("/posts/{id:int?}", "posts");

			// Act
			var result = router.Url("posts", ("id", id));

			// Assert
			result.AssertOk($"/posts/{id}");
		}

		[Fact]
		public void Invalid_Value_Returns_Failure()
		{
			// Arrange
			var router = MapOne("/posts/{id:int?}", "posts");

			// Act
			var result = router.Url("posts", ("id", "abc"));

			// Assert
			result.AssertFailure(NotValid, "id", typeof(int), "/posts/{id:int?}");
		}
	}

	public class Catch_All
	{
		[Fact]
		public void Keeps_Slashes_In_Value()
		{
			// Arrange
			var router = MapOne("/files/{path:*}", "file");

			// Act
			var result = router.Url("file", ("path", "docs/2026/notes.txt"));

			// Assert
			result.AssertOk("/files/docs/2026/notes.txt");
		}

		[Fact]
		public void Escapes_Each_Segment_Of_Value()
		{
			// Arrange
			var router = MapOne("/files/{path:*}", "file");

			// Act
			var result = router.Url("file", ("path", "my docs/a?b.txt"));

			// Assert
			result.AssertOk("/files/my%20docs/a%3Fb.txt");
		}

		[Fact]
		public void Keeps_Spaces_Around_Segments_Of_Value()
		{
			// Arrange
			var router = MapOne("/files/{path:*}", "file");

			// Act
			var result = router.Url("file", ("path", " notes /a.txt "));

			// Assert
			// request paths are not trimmed, so Match gives back " notes /a.txt " from this URL
			result.AssertOk("/files/%20notes%20/a.txt%20");
		}

		// /files/../admin is /admin to a browser, so a value from a user could make a link go to another page (#253)
		[Theory]
		[InlineData("../admin")]
		[InlineData("a/../../admin")]
		[InlineData("a/.")]
		public void Dot_Segment_Returns_Failure(string value)
		{
			// Arrange
			var router = MapOne("/files/{path:*}", "file");

			// Act
			var result = router.Url("file", ("path", value));

			// Assert
			result.AssertFailure(NotValid, "path", typeof(string), "/files/{path:*}");
		}

		[Fact]
		public void Drops_Empty_Segments_Of_Value()
		{
			// Arrange
			var router = MapOne("/files/{path:*}", "file");

			// Act
			var result = router.Url("file", ("path", "/a//b/"));

			// Assert
			// Match drops empty segments from a catch-all value, so /files/a/b gives back a/b
			result.AssertOk("/files/a/b");
		}

		[Theory]
		[InlineData("")]
		[InlineData("/")]
		[InlineData("//")]
		public void Value_With_No_Segment_Returns_Failure(string value)
		{
			// Arrange
			var router = MapOne("/files/{path:*}", "file");

			// Act
			var result = router.Url("file", ("path", value));

			// Assert
			// a catch-all needs at least one segment, so /files would not match this route
			result.AssertFailure(Missing, "path", "/files/{path:*}");
		}
	}

	public class Query
	{
		[Fact]
		public void Adds_Value_That_Is_Not_A_Param_To_Query()
		{
			// Arrange
			var router = MapOne("/posts/{id:int}", "post");

			// Act
			var result = router.Url("post", ("id", 42), ("page", 2));

			// Assert
			result.AssertOk("/posts/42?page=2");
		}

		[Fact]
		public void Adds_Several_Values_In_Order_Given()
		{
			// Arrange
			var router = MapOne("/posts", "posts");

			// Act
			var result = router.Url("posts", ("page", 2), ("sort", "new"), ("tag", "c#"));

			// Assert
			result.AssertOk("/posts?page=2&sort=new&tag=c%23");
		}

		[Fact]
		public void Escapes_Names_And_Values()
		{
			// Arrange
			var router = MapOne("/search", "search");

			// Act
			var result = router.Url("search", ("q&a", "x=1 y"));

			// Assert
			result.AssertOk("/search?q%26a=x%3D1%20y");
		}

		[Fact]
		public void Value_For_Optional_Param_Is_Not_Added_To_Query()
		{
			// Arrange
			var router = MapOne("/posts/{id:int?}", "posts");

			// Act
			var result = router.Url("posts", ("id", 42), ("page", 2));

			// Assert
			result.AssertOk("/posts/42?page=2");
		}

		[Fact]
		public void Skips_Null_Value()
		{
			// Arrange
			var router = MapOne("/posts", "posts");

			// Act
			var result = router.Url("posts", ("page", null), ("sort", "new"));

			// Assert
			result.AssertOk("/posts?sort=new");
		}
	}

	public class Route_Values
	{
		[Fact]
		public void Fills_Params_From_Route_Values()
		{
			// Arrange
			var router = MapOne("/blog/{year:int}/{slug}", "post");
			var values = RouteValuesDictionary.Empty.Add("year", 2026).Add("slug", "hello");

			// Act
			var result = router.Url("post", values);

			// Assert
			result.AssertOk("/blog/2026/hello");
		}

		[Fact]
		public void Empty_Route_Values_Fill_Nothing()
		{
			// Arrange
			var router = MapOne("/posts/{id:int?}", "posts");

			// Act
			var result = router.Url("posts", RouteValuesDictionary.Empty);

			// Assert
			result.AssertOk("/posts");
		}

		[Fact]
		public void Adds_Route_Value_That_Is_Not_A_Param_To_Query()
		{
			// Arrange
			var router = MapOne("/posts/{id:int}", "post");
			var values = RouteValuesDictionary.Empty.Add("id", 42).Add("page", 2);

			// Act
			var result = router.Url("post", values);

			// Assert
			result.AssertOk("/posts/42?page=2");
		}

		[Fact]
		public void Adds_Route_Values_To_Query_In_The_Order_They_Were_Added()
		{
			// Arrange
			var router = MapOne("/posts/{id:int}", "post");
			var values = RouteValuesDictionary.Empty.Add("d", 1).Add("b", 2).Add("id", 42).Add("c", 3).Add("a", 4);

			// Act
			var result = router.Url("post", values);

			// Assert
			result.AssertOk("/posts/42?d=1&b=2&c=3&a=4");
		}

		[Fact]
		public void Missing_Value_Returns_Failure()
		{
			// Arrange
			var router = MapOne("/posts/{id:int}", "post");

			// Act
			var result = router.Url("post", RouteValuesDictionary.Empty);

			// Assert
			result.AssertFailure(Missing, "id", "/posts/{id:int}");
		}
	}

	public class Failures
	{
		[Fact]
		public void Unknown_Name_Returns_Failure()
		{
			// Arrange
			var name = Rnd.Str;
			var router = MapOne("/posts", "posts");

			// Act
			var result = router.Url(name);

			// Assert
			result.AssertFailure(NotFound, name);
		}

		[Fact]
		public void Name_Is_Case_Sensitive()
		{
			// Arrange
			var router = MapOne("/posts", "posts");

			// Act
			var result = router.Url("Posts");

			// Assert
			// route names are compared ordinally when they are registered, so they are looked up the same way
			result.AssertFailure(NotFound, "Posts");
		}

		[Fact]
		public void Trims_Name()
		{
			// Arrange
			var router = MapOne("/posts", "posts");

			// Act
			var result = router.Url(" posts ");

			// Assert
			result.AssertOk("/posts");
		}

		[Theory]
		[InlineData(null)]
		[InlineData("")]
		[InlineData(" ")]
		public void Null_Or_Empty_Name_Returns_Failure(string? name)
		{
			// Arrange
			var router = MapOne("/posts", "posts");

			// Act
			var result = router.Url(name!);

			// Assert
			Assert.Equal(ContextOf("RouteNameCannotBeNullOrEmpty"), result.AssertFailure().Context);
		}

		[Fact]
		public void Missing_Value_Returns_Failure()
		{
			// Arrange
			var router = MapOne("/posts/{id:int}", "post");

			// Act
			var result = router.Url("post");

			// Assert
			result.AssertFailure(Missing, "id", "/posts/{id:int}");
		}

		[Fact]
		public void Missing_Catch_All_Value_Returns_Failure()
		{
			// Arrange
			var router = MapOne("/files/{path:*}", "file");

			// Act
			var result = router.Url("file");

			// Assert
			result.AssertFailure(Missing, "path", "/files/{path:*}");
		}

		[Fact]
		public void Value_That_Does_Not_Parse_Returns_Failure()
		{
			// Arrange
			var router = MapOne("/posts/{id:int}", "post");

			// Act
			var result = router.Url("post", ("id", "abc"));

			// Assert
			result.AssertFailure(NotValid, "id", typeof(int), "/posts/{id:int}");
		}

		[Fact]
		public void Value_Too_Big_For_Type_Returns_Failure()
		{
			// Arrange
			var router = MapOne("/posts/{id:int}", "post");

			// Act
			var result = router.Url("post", ("id", long.MaxValue));

			// Assert
			result.AssertFailure(NotValid, "id", typeof(int), "/posts/{id:int}");
		}

		[Fact]
		public void Empty_String_Value_Returns_Failure()
		{
			// Arrange
			var router = MapOne("/posts/{slug}", "post");

			// Act
			var result = router.Url("post", ("slug", ""));

			// Assert
			// /posts/ is /posts, so the URL would not reach this route
			result.AssertFailure(NotValid, "slug", typeof(string), "/posts/{slug}");
		}

		[Fact]
		public void Unknown_Name_Has_Context()
		{
			// Arrange
			var router = new Router();

			// Act
			var result = router.Url(Rnd.Str);

			// Assert
			Assert.Equal(ContextOf("RouteNotFound"), result.AssertFailure().Context);
		}

		[Fact]
		public void Missing_Value_Has_Context()
		{
			// Arrange
			var router = MapOne("/posts/{id:int}", "post");

			// Act
			var result = router.Url("post");

			// Assert
			Assert.Equal(ContextOf("RouteValueIsMissing"), result.AssertFailure().Context);
		}

		[Fact]
		public void Invalid_Value_Has_Context()
		{
			// Arrange
			var router = MapOne("/posts/{id:int}", "post");

			// Act
			var result = router.Url("post", ("id", "abc"));

			// Assert
			Assert.Equal(ContextOf("RouteValueIsNotValid"), result.AssertFailure().Context);
		}

		[Fact]
		public void Failures_Have_Kind_Unexpected()
		{
			// Arrange
			var router = MapOne("/posts/{id:int}", "post");

			// Act
			var unknown = router.Url(Rnd.Str);
			var missing = router.Url("post");
			var invalid = router.Url("post", ("id", "abc"));

			// Assert
			// the code asks for a route or values that don't exist: a programming error, so a 500
			Assert.Equal(HttpKind.InternalServerError, unknown.AssertFailure().Kind);
			Assert.Equal(HttpKind.InternalServerError, missing.AssertFailure().Kind);
			Assert.Equal(HttpKind.InternalServerError, invalid.AssertFailure().Kind);
		}
	}
}
