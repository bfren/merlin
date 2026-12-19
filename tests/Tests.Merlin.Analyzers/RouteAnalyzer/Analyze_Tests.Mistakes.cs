// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Microsoft.CodeAnalysis;

namespace Merlin.Analyzers.RouteAnalyzer_Tests;

public partial class Analyze_Tests
{
	public class Mistakes
	{
		[Theory]
		[InlineData("int", "Guid")]
		[InlineData("int", "long")]
		[InlineData("int", "string")]
		[InlineData("int", "DayOfWeek")]
		[InlineData("datetime", "DateTime")]
		[InlineData("string", "int")]
		[InlineData("*", "int")]
		public async Task Wrong_Type(string param, string type)
		{
			// Arrange
			var read = $"req.Route<{type}>(\"id\")";

			// Act
			var result = await Analyze($$"""
				router.Map("/posts/{id:{{param}}}").Get(req => {{read}}.Bind(x => Reply.Text("")));
				""");

			// Assert
			Assert.Equal([$"MERLIN001 {read}"], result);
		}

		[Theory]
		[InlineData("Route")]
		[InlineData("RouteOrNone")]
		public async Task Missing_Name(string method)
		{
			// Arrange
			var read = $"req.{method}<int>(\"idd\")";

			// Act
			var result = await Analyze($$"""
				router.Map("/posts/{id:int}").Get(req => {{read}}.Bind(x => Reply.Text("")));
				""");

			// Assert
			Assert.Equal([$"MERLIN002 {read}"], result);
		}

		[Fact]
		public async Task Route_On_An_Optional_Parameter()
		{
			// it works for /posts/42, but is a 500 for /posts

			// Act
			var result = await Analyze("""
				router.Map("/posts/{id:int?}").Get(req => req.Route<int>("id").Bind(x => Reply.Text("")));
				""");

			// Assert
			Assert.Equal(["MERLIN003 req.Route<int>(\"id\")"], result);
		}

		[Fact]
		public async Task RouteOrNone_With_The_Wrong_Type()
		{
			// Act
			var result = await Analyze("""
				router.Map("/posts/{id:int?}").Get(req => req.RouteOrNone<long>("id").Bind(x => Reply.Text("")));
				""");

			// Assert
			Assert.Equal(["MERLIN001 req.RouteOrNone<long>(\"id\")"], result);
		}

		[Fact]
		public async Task Messages_Say_What_Is_Wrong()
		{
			// Act
			var result = await GetDiagnostics("""
				namespace App;
				public static class Routes
				{
					public static void Map(Router router) => router
						.Map("/posts/{id:int}")
							.Get(req => req.Route<Guid>("id").Bind(x => Reply.Text("")))
							.Put(req => req.Route<int>("key").Bind(x => Reply.Text("")))
						.Map("/pages/{id:int?}")
							.Get(req => req.Route<int>("id").Bind(x => Reply.Text("")));
				}
				""");

			// Assert
			Assert.All(result, x => Assert.Equal(DiagnosticSeverity.Error, x.Severity));
			Assert.Equal(
				[
					"Route value 'id' in '/posts/{id:int}' is 'int', not 'Guid'",
					"Route '/posts/{id:int}' has no parameter 'key'",
					"Route value 'id' in '/pages/{id:int?}' is optional, so read it with 'RouteOrNone'"
				],
				result.Select(x => x.GetMessage()));
		}

		[Fact]
		public async Task Every_Read_In_A_Query()
		{
			// Act
			var result = await Analyze("""
				router.Map("/posts/{id:int}/{slug}").Get(req =>
					from id in req.Route<long>("id")
					from slug in req.Route<string>("slug")
					from page in req.Route<int>("page")
					from reply in Reply.Text("")
					select reply);
				""");

			// Assert
			Assert.Equal(["MERLIN001 req.Route<long>(\"id\")", "MERLIN002 req.Route<int>(\"page\")"], result);
		}

		[Fact]
		public async Task Async_Lambda_With_A_Body()
		{
			// Act
			var result = await Analyze("""
				router.Map("/posts/{id:int}").Get(async req =>
				{
					await Task.Yield();
					return req.Route<long>("id").Bind(x => Reply.Text(""));
				});
				""");

			// Assert
			Assert.Equal(["MERLIN001 req.Route<long>(\"id\")"], result);
		}

		[Fact]
		public async Task In_A_Lambda_Is_Found_Without_Reading_The_Whole_Project()
		{
			// an editor asks for the mistakes in one file while the user is typing, which leaves out any that an
			// analyzer reports at the end of the project

			// Arrange
			var analysis = Compile("""
				namespace App;
				public static class Routes
				{
					public static void Map(Router router) =>
						router.Map("/{id:int}").Get(req => req.Route<long>("id").Bind(x => Reply.Text("")));
				}
				""");
			var model = analysis.Compilation.GetSemanticModel(analysis.Compilation.SyntaxTrees.First());

			// Act
			var result = await analysis.GetAnalyzerSemanticDiagnosticsAsync(
				model, filterSpan: null, TestContext.Current.CancellationToken);

			// Assert
			Assert.Equal(["MERLIN001"], result.Select(x => x.Id));
		}

		[Fact]
		public async Task Named_Arguments_In_Another_Order()
		{
			// Act
			var result = await Analyze("""
				router.Map(name: "post", template: "/posts/{id:int}").Get(req =>
					ReqExtensions.Route<long>(name: "id", @this: req).Bind(x => Reply.Text("")));
				""");

			// Assert
			Assert.Equal(["MERLIN001 ReqExtensions.Route<long>(name: \"id\", @this: req)"], result);
		}
	}

	public class Methods
	{
		public static TheoryData<string> Names { get; } =
			[.. typeof(Routes.Building.RouteBuilder).GetMethods()
				.Where(x => x.GetParameters() is [{ ParameterType.Name: "Handler" }])
				.Select(x => x.Name)];

		[Fact]
		public void Are_All_Found() =>
			Assert.Equal(["Delete", "Get", "Head", "Patch", "Post", "Put", "Trace"], Names.Select(x => x.Data).Order());

		[Theory]
		[MemberData(nameof(Names))]
		public async Task Are_Checked(string method)
		{
			// Act
			var result = await Analyze($$"""
				router.Map("/{id:int}")
					.{{method}}(req => req.Route<long>("id").Bind(x => Reply.Text("sync")));
				router.Map("/{id:int}")
					.{{method}}(req => req.Route<Guid>("id").Bind(x => Reply.Text("async")).AsTask());
				""");

			// Assert
			Assert.Equal(["MERLIN001 req.Route<long>(\"id\")", "MERLIN001 req.Route<Guid>(\"id\")"], result);
		}
	}
}
