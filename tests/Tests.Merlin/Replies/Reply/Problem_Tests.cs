// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Text.Json;
using Merlin.Domain;
using Wrap;
using Wrap.Testing;
using static Merlin.Replies.Helpers;

namespace Merlin.Replies.Reply_Tests;

public class Problem_Tests
{
	private static Problem NewProblem(int status = 404) =>
		new() { Title = Rnd.Str, Status = status, Type = Rnd.Str, Detail = Rnd.Str, Instance = Rnd.Str };

	public class Reply_Shape
	{
		[Fact]
		public void Returns_ProblemReply_With_Problem()
		{
			// Arrange
			var problem = NewProblem();

			// Act
			var result = Reply.Problem(problem);

			// Assert
			var reply = Assert.IsType<ProblemReply>(result.AssertOk());
			Assert.Same(problem, reply.Content);
		}

		[Theory]
		[InlineData(400)]
		[InlineData(404)]
		[InlineData(500)]
		public void Sets_Status_From_Problem(int status)
		{
			// Arrange
			var problem = NewProblem(status);

			// Act
			var result = Reply.Problem(problem);

			// Assert
			Assert.Equal(status, result.AssertOk().Status.Value);
		}

		[Fact]
		public void Sets_Problem_Content_Type()
		{
			// Arrange
			var problem = NewProblem();

			// Act
			var result = Reply.Problem(problem);

			// Assert
			Assert.Equal("application/problem+json", result.AssertOk().Headers["Content-Type"]);
		}

		[Fact]
		public void Keeps_Default_Headers()
		{
			// Arrange
			var problem = NewProblem();

			// Act
			var result = Reply.Problem(problem);

			// Assert
			var headers = result.AssertOk().Headers;
			Assert.Equal("Merlin", headers["Server"]);
			Assert.Equal("GNU Terry Pratchett", headers["X-Clacks-Overhead"]);
		}
	}

	public class Written
	{
		[Fact]
		public async Task Writes_Status_And_Content_Type()
		{
			// Arrange
			var reply = Reply.Problem(NewProblem(404)).AssertOk();

			// Act
			var (_, response, _) = await WriteAsync(reply);

			// Assert
			Assert.Equal(404, response.StatusCode);
			Assert.Equal("application/problem+json", response.ContentType);
		}

		[Fact]
		public async Task Writes_Every_Member_With_RFC_9457_Names()
		{
			// Arrange
			var problem = NewProblem(400);
			var reply = Reply.Problem(problem).AssertOk();

			// Act
			var (_, _, body) = await WriteAsync(reply);

			// Assert
			using var json = JsonDocument.Parse(body);
			var root = json.RootElement;
			Assert.Equal(problem.Type, root.GetProperty("type").GetString());
			Assert.Equal(problem.Title, root.GetProperty("title").GetString());
			Assert.Equal(400, root.GetProperty("status").GetInt32());
			Assert.Equal(problem.Detail, root.GetProperty("detail").GetString());
			Assert.Equal(problem.Instance, root.GetProperty("instance").GetString());
			Assert.Equal(5, root.EnumerateObject().Count());
		}

		[Fact]
		public async Task Leaves_Out_Members_That_Are_Not_Set()
		{
			// Arrange
			var reply = Reply.Problem(new() { Title = "Not Found", Status = 404 }).AssertOk();

			// Act
			var (_, _, body) = await WriteAsync(reply);

			// Assert
			// an absent "type" means "about:blank" (RFC 9457 section 3.1.1)
			Assert.Equal(/*lang=json,strict*/ """{"title":"Not Found","status":404}""", body);
		}
	}

	public class Extension_Members
	{
		private const string StandardMemberMessage =
			"A problem's extension members cannot use the following names: {Keys}.";

		private static Result<Reply> With(Dictionary<string, JsonElement> additional) =>
			Reply.Problem(NewProblem(), additional);

		[Theory]
		[InlineData("type")]
		[InlineData("title")]
		[InlineData("status")]
		[InlineData("detail")]
		[InlineData("instance")]
		[InlineData("Title")]
		[InlineData("STATUS")]
		public void Standard_Member_Name_In_Any_Case_Returns_Failure(string name)
		{
			// Arrange
			var additional = new Dictionary<string, JsonElement> { [name] = JsonElement.Parse("1") };

			// Act
			var result = With(additional);

			// Assert
			result.AssertFailure(StandardMemberMessage, name);
		}

		[Fact]
		public void Failure_Lists_Every_Standard_Member_Name()
		{
			// Arrange
			var additional = new Dictionary<string, JsonElement>
			{
				["title"] = JsonElement.Parse("1"),
				["traceId"] = JsonElement.Parse("2"),
				["Detail"] = JsonElement.Parse("3")
			};

			// Act
			var result = With(additional);

			// Assert
			var failure = result.AssertFailure();
			var keys = Assert.IsType<string>(Assert.Single(failure.Args)).Split(", ");
			Assert.Equal(["Detail", "title"], keys.Order(StringComparer.Ordinal));
		}

		[Fact]
		public void Failure_Is_A_Server_Error()
		{
			// Arrange
			var additional = new Dictionary<string, JsonElement> { ["title"] = JsonElement.Parse("1") };

			// Act
			var result = With(additional);

			// Assert
			// a 4xx error reply would send the failure's message to the client
			var reply = Reply.Error(result.AssertFailure()).AssertOk();
			Assert.Equal(500, reply.Status.Value);
		}

		[Fact]
		public void Default_Value_Returns_Failure()
		{
			// Arrange
			var name = Rnd.Str;
			var additional = new Dictionary<string, JsonElement> { [name] = default, ["traceId"] = JsonElement.Parse("1") };

			// Act
			var result = With(additional);

			// Assert
			var failure = result.AssertFailure("A problem's extension members cannot have undefined values: {Keys}.", name);
			Assert.Equal(HttpKind.InternalServerError, failure.Kind);
		}

		[Fact]
		public void Other_Names_Return_Reply()
		{
			// Arrange
			var problem = NewProblem();
			var additional = new Dictionary<string, JsonElement> { ["titles"] = JsonElement.Parse("1"), ["traceId"] = JsonElement.Parse("2") };

			// Act
			var result = Reply.Problem(problem, additional);

			// Assert
			var reply = Assert.IsType<ProblemReply>(result.AssertOk());
			Assert.Same(problem, reply.Content);
			Assert.Equal(additional.OrderBy(x => x.Key), reply.Additional.OrderBy(x => x.Key));
		}

		[Fact]
		public async Task Later_Changes_To_Dictionary_Are_Not_Written()
		{
			// Arrange
			var additional = new Dictionary<string, JsonElement> { ["traceId"] = JsonElement.Parse("1") };
			var reply = With(additional).AssertOk();
			additional["title"] = JsonElement.Parse("\"changed\"");
			additional["undefined"] = default;

			// Act
			var (result, _, body) = await WriteAsync(reply);

			// Assert
			result.AssertOk();
			using var json = JsonDocument.Parse(body);
			Assert.Equal(1, json.RootElement.GetProperty("traceId").GetInt32());
			Assert.False(json.RootElement.TryGetProperty("undefined", out _));
			Assert.Single(json.RootElement.EnumerateObject(), x => x.Name == "title");
		}

		[Fact]
		public void ProblemWithAdditional_Keeps_Its_Members()
		{
			// Arrange
			var problem = new ProblemWithAdditional
			{
				Title = Rnd.Str,
				Status = 400,
				Additional = new Dictionary<string, JsonElement> { ["traceId"] = JsonElement.Parse("1") }
			};

			// Act
			var result = Reply.Problem(problem);

			// Assert
			var reply = Assert.IsType<ProblemReply>(result.AssertOk());
			var (name, value) = Assert.Single(reply.Additional);
			Assert.Equal("traceId", name);
			Assert.Equal(1, value.GetInt32());
		}

		[Fact]
		public void Members_Passed_In_Are_Added_And_Replace_Those_With_The_Same_Name()
		{
			// Arrange
			var problem = new ProblemWithAdditional
			{
				Title = Rnd.Str,
				Status = 400,
				Additional = new Dictionary<string, JsonElement> { ["a"] = JsonElement.Parse("1"), ["b"] = JsonElement.Parse("2") }
			};
			var additional = new Dictionary<string, JsonElement> { ["b"] = JsonElement.Parse("3"), ["c"] = JsonElement.Parse("4") };

			// Act
			var result = Reply.Problem(problem, additional);

			// Assert
			var reply = Assert.IsType<ProblemReply>(result.AssertOk());
			Assert.Equal(["a", "b", "c"], reply.Additional.Keys);
			Assert.Equal([1, 3, 4], reply.Additional.Values.Select(v => v.GetInt32()));
		}

		[Fact]
		public void Extension_Members_On_ProblemWithAdditional_Are_Checked()
		{
			// Arrange
			var problem = new ProblemWithAdditional
			{
				Title = Rnd.Str,
				Status = 400,
				Additional = new Dictionary<string, JsonElement> { ["Title"] = JsonElement.Parse("1") }
			};

			// Act
			var result = Reply.Problem(problem);

			// Assert
			result.AssertFailure(StandardMemberMessage, "Title");
		}
	}
}
