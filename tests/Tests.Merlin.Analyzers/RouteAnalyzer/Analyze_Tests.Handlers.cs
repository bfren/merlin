// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace Merlin.Analyzers.RouteAnalyzer_Tests;

public partial class Analyze_Tests
{
	public class Handlers
	{
		private const string Show =
			"""public static Result<Reply> Show(Req req) => req.Route<int>("id").Bind(x => Reply.Text(""));""";

		private const string Mistake =
			"MERLIN001 req.Route<int>(\"id\")";

		[Fact]
		public async Task Method_In_Another_File()
		{
			// Act
			var result = await Analyze("""router.Map("/posts/{id:guid}").Get(Show);""", Show);

			// Assert
			Assert.Equal([Mistake], result);
		}

		[Fact]
		public async Task Async_Method()
		{
			// Act
			var result = await Analyze("""router.Map("/posts/{id:guid}").Get(Show);""", """
				public static async Task<Result<Reply>> Show(Req req)
				{
					await Task.Yield();
					return req.Route<int>("id").Bind(x => Reply.Text(""));
				}
				""");

			// Assert
			Assert.Equal([Mistake], result);
		}

		[Fact]
		public async Task Local_Function()
		{
			// Act
			var result = await Analyze("""
				router.Map("/posts/{id:guid}").Get(Show);
				static Result<Reply> Show(Req req) => req.Route<int>("id").Bind(x => Reply.Text(""));
				""");

			// Assert
			Assert.Equal([Mistake], result);
		}

		[Fact]
		public async Task Partial_Method()
		{
			// Act
			var result = await Analyze("""router.Map("/posts/{id:guid}").Get(Show);""", """
				public static partial Result<Reply> Show(Req req);
				public static partial Result<Reply> Show(Req req) => req.Route<int>("id").Bind(x => Reply.Text(""));
				""");

			// Assert
			Assert.Equal([Mistake], result);
		}

		[Fact]
		public async Task Extension_Method()
		{
			// Act
			var result = await Analyze("""router.Map("/posts/{id:guid}").Get("".Show);""", """
				public static Result<Reply> Show(this string text, Req req) =>
					req.Route<int>("id").Bind(x => Reply.Text(text));
				""");

			// Assert
			Assert.Equal([Mistake], result);
		}

		[Theory]
		[InlineData("Get<Posts>(p => p.Show)")]
		[InlineData("Get<Posts>(p => p.ShowAsync)")]
		[InlineData("Get<Posts>(p => { return p.Show; })")]
		[InlineData("Get<Posts>(p => req => req.Route<int>(\"id\").Bind(x => Reply.Text(\"\")))")]
		[InlineData("Get<Posts>(Posts.Make)")]
		[InlineData("Get<Posts>(Posts.MakeAsync)")]
		public async Task Made_From_A_Service(string get)
		{
			// Act
			var result = await Analyze($$"""router.Map("/posts/{id:guid}").{{get}};""", """
				public sealed class Posts
				{
					public Result<Reply> Show(Req req) => req.Route<int>("id").Bind(x => Reply.Text(""));
					public Task<Result<Reply>> ShowAsync(Req req) =>
						req.Route<int>("id").Bind(x => Reply.Text("")).AsTask();
					public static Handler Make(Posts posts) => req => req.Route<int>("id").Bind(x => Reply.Text(""));
					public static HandlerAsync MakeAsync(Posts posts)
					{
						return req => req.Route<int>("id").Bind(x => Reply.Text("")).AsTask();
					}
				}
				""");

			// Assert
			Assert.Equal([Mistake], result);
		}

		[Theory]
		[InlineData("public sealed class Posts", "public override")]
		[InlineData("public class Posts", "public sealed override")]
		public async Task Override_That_Cannot_Be_Overridden_Again(string type, string method)
		{
			// Act
			var result = await Analyze("""router.Map("/posts/{id:guid}").Get<Posts>(p => p.Show);""", $$"""
				public abstract class Page
				{
					public abstract Result<Reply> Show(Req req);
				}

				{{type}} : Page
				{
					{{method}} Result<Reply> Show(Req req) => req.Route<int>("id").Bind(x => Reply.Text(""));
				}
				""");

			// Assert
			Assert.Equal([Mistake], result);
		}

		[Fact]
		public async Task Mapped_To_Several_Routes_Is_Checked_Against_Each()
		{
			// Act
			var result = await Analyze("""
				router
					.Map("/a/{id:int}").Get(Show)
					.Map("/b/{id:guid}").Get(Show)
					.Map("/c").Get(Show);
				""", Show);

			// Assert
			Assert.Equal([Mistake, "MERLIN002 req.Route<int>(\"id\")"], result);
		}

		[Fact]
		public async Task Mapped_Twice_To_One_Template_Is_Reported_Once()
		{
			// Act
			var result = await Analyze("""router.Map("/posts/{id:guid}").Get(Show).Post(Show);""", Show);

			// Assert
			Assert.Equal([Mistake], result);
		}

		[Fact]
		public async Task RouteOrNone_For_A_Name_In_Another_Of_Its_Routes_Is_Correct()
		{
			// it gives None on /posts, so one handler can serve both

			// Act
			var result = await Analyze("""
				router
					.Map("/posts").Get(Show)
					.Map("/posts/{id:int}").Get(Show);
				""", """
				private static Result<Reply> Show(Req req) => req.RouteOrNone<int>("id").Bind(x => Reply.Text(""));
				""");

			// Assert
			Assert.Empty(result);
		}

		[Fact]
		public async Task RouteOrNone_For_A_Name_Another_Of_Its_Routes_May_Have()
		{
			// Act
			var result = await Analyze("""
				router
					.Map("/posts").Get(Show)
					.Map(Console.ReadLine() ?? "").Get(Show);
				""", """
				private static Result<Reply> Show(Req req) => req.RouteOrNone<int>("id").Bind(x => Reply.Text(""));
				""");

			// Assert
			Assert.Empty(result);
		}

		[Fact]
		public async Task RouteOrNone_For_A_Name_In_None_Of_Its_Routes()
		{
			// Act
			var result = await Analyze("""router.Map("/posts/{id:int}").Get(Show);""", """
				private static Result<Reply> Show(Req req) => req.RouteOrNone<int>("key").Bind(x => Reply.Text(""));
				""");

			// Assert
			Assert.Equal(["MERLIN002 req.RouteOrNone<int>(\"key\")"], result);
		}
	}
}
