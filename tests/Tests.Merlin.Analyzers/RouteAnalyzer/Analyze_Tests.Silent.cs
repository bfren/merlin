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

		[Fact]
		public async Task Generic_Handler()
		{
			// Act
			var result = await Analyze("""router.Map("/{id:int}").Get(Show<int>);""", """
				private static Result<Reply> Show<T>(Req req) => req.Route<T>("id").Bind(x => Reply.Text(""));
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
