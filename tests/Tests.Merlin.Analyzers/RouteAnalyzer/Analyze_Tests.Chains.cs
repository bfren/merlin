// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace Merlin.Analyzers.RouteAnalyzer_Tests;

public partial class Analyze_Tests
{
	public class Chains
	{
		private const string ReadBoth =
			"""
			req =>
				from org in req.Route<int>("org")
				from id in req.Route<int>("id")
				from reply in Reply.Text("")
				select reply
			""";

		[Theory]
		[InlineData("""router.Group("/{org:int}").Map("/{id:int}")""")]
		[InlineData("""router.Group("/{org:int}").Group("/{id:int}").Map("/")""")]
		[InlineData("""router.Group("/{org:int}").Use(next => next).Map("/{id:int}").Use(next => next)""")]
		[InlineData("""router.Base("/test").Use(next => next).Group("/{org:int}").Map("/{id:int}")""")]
		[InlineData("""router.Group("/{org:int}").Map("/a/{x}").Get(_ => Reply.Text("")).Map("/{id:int}")""")]
		[InlineData("""router.Map("/a/{x}").Get(_ => Reply.Text("")).Group("/{org:int}").Map("/{id:int}")""")]
		public async Task Include_Their_Groups(string chain)
		{
			// Act
			var result = await Analyze($"{chain}.Get({ReadBoth});");

			// Assert
			Assert.Empty(result);
		}

		[Fact]
		public async Task Compare_Types_In_Groups()
		{
			// Act
			var result = await Analyze("""
				router.Group("/{org}").Group("/{team:guid}").Map("/{id:int}").Get(req =>
					from org in req.Route<int>("org")
					from team in req.Route<int>("team")
					from reply in Reply.Text("")
					select reply);
				""");

			// Assert
			Assert.Equal(["MERLIN001 req.Route<int>(\"org\")", "MERLIN001 req.Route<int>(\"team\")"], result);
		}

		[Fact]
		public async Task Do_Not_Include_An_Earlier_Route()
		{
			// Act
			var result = await Analyze("""
				router
					.Map("/posts/{id:int}").Get(req => req.Route<int>("id").Bind(x => Reply.Text("")))
					.Map("/pages").Get(req => req.Route<int>("id").Bind(x => Reply.Text("")));
				""");

			// Assert
			Assert.Equal(["MERLIN002 req.Route<int>(\"id\")"], result);
		}

		[Fact]
		public async Task Check_Each_Handler_Of_A_Route()
		{
			// Act
			var result = await Analyze("""
				router.Map("/posts/{id:int}")
					.Get(req => req.Route<int>("id").Bind(x => Reply.Text("")))
					.Put(req => req.Route<long>("id").Bind(x => Reply.Text("")));
				""");

			// Assert
			Assert.Equal(["MERLIN001 req.Route<long>(\"id\")"], result);
		}
	}
}
