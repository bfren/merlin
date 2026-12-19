// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace Merlin.Analyzers.RouteAnalyzer_Tests;

public partial class Analyze_Tests
{
	// a false error stops a correct app from building, so these matter more than the mistakes it finds
	public class Silent
	{
		[Theory]
		[InlineData("{id:int}", "Route<int>(\"id\")")]
		[InlineData("{id:int}", "Route<int>(\"ID\")")]
		[InlineData("{id:INT}", "Route<int>(\"id\")")]
		[InlineData("{id}", "Route<string>(\"id\")")]
		[InlineData("{id:*}", "Route<string>(\"id\")")]
		[InlineData("{id:datetime}", "Route<DateTimeOffset>(\"id\")")]
		[InlineData("{id:int?}", "RouteOrNone<int>(\"id\")")]
		[InlineData("{id:int}", "RouteOrNone<int>(\"id\")")]
		public async Task Correct_Route(string param, string read)
		{
			// Act
			var result = await Analyze($$"""
				router.Map("/posts/{{param}}").Get(req => req.{{read}}.Bind(x => Reply.Text("")));
				""");

			// Assert
			Assert.Empty(result);
		}

		[Theory]
		[InlineData("int", "object")]
		[InlineData("int", "IFormattable")]
		[InlineData("int", "IComparable<int>")]
		[InlineData("int", "int?")]
		[InlineData("int", "dynamic")]
		[InlineData("string", "object")]
		[InlineData("string", "System.Collections.Generic.IEnumerable<char>")]
		public async Task Type_The_Value_Can_Be_Cast_To(string param, string type)
		{
			// Act
			var result = await Analyze($$"""
				router.Map("/{id:{{param}}}").Get(req => req.RouteOrNone<{{type}}>("id").Bind(x => Reply.Text("")));
				""");

			// Assert
			Assert.Empty(result);
		}

		[Theory]
		[InlineData("""router.Map(template).Get(req => req.Route<long>("key").Bind(x => Reply.Text("")));""")]
		[InlineData("""router.Map($"/{template}").Get(req => req.Route<long>("key").Bind(x => Reply.Text("")));""")]
		[InlineData("""router.Map("/{id:int}").Get(req => req.Route<long>(template).Bind(x => Reply.Text("")));""")]
		public async Task Text_That_Is_Not_A_Constant(string route)
		{
			// Act
			var result = await Analyze($"""var template = Console.ReadLine() ?? ""; {route}""");

			// Assert
			Assert.Empty(result);
		}

		[Theory]
		[InlineData("""var group = router.Group("/{org:int}"); group""")]
		[InlineData("""router.Group(Console.ReadLine() ?? "")""")]
		public async Task Missing_Name_That_A_Group_May_Have(string group)
		{
			// but a wrong type for one of Map's own parameters is still a mistake

			// Act
			var result = await Analyze($$"""
				{{group}}.Map("/{id:int}").Get(req =>
					from org in req.Route<int>("org")
					from id in req.Route<long>("id")
					from reply in Reply.Text("")
					select reply);
				""");

			// Assert
			Assert.Equal(["MERLIN001 req.Route<long>(\"id\")"], result);
		}

		[Fact]
		public async Task Type_Of_An_Apps_Own_Param_Type()
		{
			// but a missing name is still a mistake

			// Act
			var result = await Analyze("""
				router.Map("/{id:postid}").Get(req =>
					from id in req.Route<long>("id")
					from key in req.Route<long>("key")
					from reply in Reply.Text("")
					select reply);
				""");

			// Assert
			Assert.Equal(["MERLIN002 req.Route<long>(\"key\")"], result);
		}

		[Fact]
		public async Task Read_In_A_Helper_Method()
		{
			// Act
			var result = await Analyze("""router.Map("/{id:int}").Get(req => Helper(req));""", """
				private static Result<Reply> Helper(Req req) => req.Route<long>("key").Bind(x => Reply.Text(""));
				""");

			// Assert
			Assert.Empty(result);
		}

		[Fact]
		public async Task Read_From_Another_Request()
		{
			// Act
			var result = await Analyze("""
				router.Map("/{id:int}").Get(req =>
				{
					Handler inner = other => other.Route<long>("key").Bind(x => Reply.Text(""));
					return inner(req);
				});
				""");

			// Assert
			Assert.Empty(result);
		}

		[Fact]
		public async Task Handler_In_A_Variable()
		{
			// Act
			var result = await Analyze("""
				Handler show = req => req.Route<long>("key").Bind(x => Reply.Text(""));
				router.Map("/{id:int}").Get(show);
				""");

			// Assert
			Assert.Empty(result);
		}

		[Theory]
		[InlineData("T")]
		[InlineData("T?")]
		[InlineData("IComparable<T>")]
		public async Task Type_That_Depends_On_A_Generic_Handlers_T(string type)
		{
			// Act
			var result = await Analyze("""router.Map("/{id:int}").Get(Show<int>);""", $$"""
				private static Result<Reply> Show<T>(Req req) where T : struct =>
					req.Route<{{type}}>("id").Bind(x => Reply.Text(""));
				""");

			// Assert
			Assert.Empty(result);
		}

		[Fact]
		public async Task Method_That_A_Derived_Class_Can_Override()
		{
			// the service registered as a Page may be a SlugPage, and then Page.Show never runs

			// Act
			var result = await Analyze("""router.Map("/{slug}").Get<Page>(p => p.Show);""", """
				public class Page
				{
					public virtual Result<Reply> Show(Req req) => req.Route<int>("id").Bind(x => Reply.Text(""));
				}

				public sealed class SlugPage : Page
				{
					public override Result<Reply> Show(Req req) => req.Route<string>("slug").Bind(Reply.Text);
				}
				""");

			// Assert
			Assert.Empty(result);
		}

		[Theory]
		[InlineData("""router.Map("/posts/{id:int}").Get(req => Show(req));""")]
		[InlineData("""Handler show = Show; router.Map("/posts/{id:int}").Get(show);""")]
		[InlineData("""router.Map("/posts/{id:int}").Get(DateTime.Now.Hour > 12 ? Show : _ => Reply.Text(""));""")]
		public async Task RouteOrNone_When_The_Handler_Is_Used_Another_Way_Too(string use)
		{
			// the other use may be for a route that has the name, as these are

			// Act
			var result = await Analyze($$"""router.Map("/posts").Get(Show); {{use}}""", """
				private static Result<Reply> Show(Req req) => req.RouteOrNone<int>("id").Bind(x => Reply.Text(""));
				""");

			// Assert
			Assert.Empty(result);
		}

		[Fact]
		public async Task RouteOrNone_When_Another_Project_Can_Map_The_Handler_Too()
		{
			// the tests' code is a library, so an app that uses it could map this to /posts/{id:int}

			// Act
			var result = await Analyze("""router.Map("/posts").Get(Show);""", """
				public static Result<Reply> Show(Req req) => req.RouteOrNone<int>("id").Bind(x => Reply.Text(""));
				""");

			// Assert
			Assert.Empty(result);
		}

		[Fact]
		public async Task RouteOrNone_When_The_Handler_Is_Mapped_In_Generated_Code_Too()
		{
			// Act
			var result = await AnalyzeFiles("""
				namespace App;
				public static class Routes
				{
					public static void Map(Router router) => router.Map("/posts").Get(Show);
					internal static Result<Reply> Show(Req req) => req.RouteOrNone<int>("id").Bind(x => Reply.Text(""));
				}
				""", """
				// <auto-generated/>
				namespace App;
				public static class Generated
				{
					public static void Map(Router router) => router.Map("/posts/{id:int}").Get(Routes.Show);
				}
				""");

			// Assert
			Assert.Empty(result);
		}

		[Fact]
		public async Task Template_That_Is_Not_Valid()
		{
			// Merlin throws when the app starts, with a message that says what is wrong with the template

			// Act
			var result = await Analyze("""
				router.Map("/{id:int").Get(req => req.Route<long>("key").Bind(x => Reply.Text("")));
				""");

			// Assert
			Assert.Empty(result);
		}

		[Fact]
		public async Task Method_That_Is_Not_Mapped()
		{
			// Act
			var result = await Analyze("", """
				private static Result<Reply> Show(Req req) => req.Route<long>("key").Bind(x => Reply.Text(""));
				""");

			// Assert
			Assert.Empty(result);
		}
	}
}
