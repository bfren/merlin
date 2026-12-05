// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Collections.Immutable;
using System.Text.Json;
using Wrap.Testing;
using static Merlin.Replies.Helpers;

namespace Merlin.Replies.Problem_Tests;

public class Additional_Tests
{
	private static Problem NewProblem(Dictionary<string, JsonElement> additional) =>
		new() { Title = Rnd.Str, Status = 400, Additional = additional };

	private static JsonElement Element(string json) =>
		JsonElement.Parse(json);

	public class New_Problem
	{
		[Fact]
		public void Is_Empty()
		{
			// Arrange

			// Act
			var result = new Problem { Title = Rnd.Str, Status = 400 };

			// Assert
			Assert.Empty(result.Additional);
		}

		[Fact]
		public void Shares_One_Empty_Instance()
		{
			// Arrange

			// Act
			var p0 = new Problem { Title = Rnd.Str, Status = 400 };
			var p1 = new Problem { Title = Rnd.Str, Status = 400 };

			// Assert
			Assert.Same(p0.Additional, p1.Additional);
			Assert.Same(ImmutableDictionary<string, JsonElement>.Empty, p0.Additional);
		}
	}

	public class Written
	{
		[Fact]
		public async Task Writes_Members_After_Standard_Members()
		{
			// Arrange
			var traceId = Rnd.Str;
			var count = Rnd.Int;
			var additional = new Dictionary<string, JsonElement>
			{
				["traceId"] = Element($"\"{traceId}\""),
				["count"] = Element(count.ToString(Wrap.F.DefaultCulture))
			};
			var problem = NewProblem(additional) with { Detail = Rnd.Str };
			var reply = Reply.Problem(problem).AssertOk();

			// Act
			var (result, _, body) = await WriteAsync(reply);

			// Assert
			result.AssertOk();
			Assert.Equal(
				/*lang=json,strict*/ $$"""{"title":"{{problem.Title}}","status":400,"detail":"{{problem.Detail}}","traceId":"{{traceId}}","count":{{count}}}""",
				body
			);
		}

		[Theory]
		[InlineData(/*lang=json,strict*/ "true")]
		[InlineData(/*lang=json,strict*/ "null")]
		[InlineData(/*lang=json,strict*/ "12345678901234567890")]
		[InlineData(/*lang=json,strict*/ """["a","b"]""")]
		[InlineData(/*lang=json,strict*/ """{"name":["Required"]}""")]
		public async Task Writes_Any_Json_Value(string json)
		{
			// Arrange
			var reply = Reply.Problem(NewProblem(new() { ["value"] = Element(json) })).AssertOk();

			// Act
			var (result, _, body) = await WriteAsync(reply);

			// Assert
			result.AssertOk();
			Assert.EndsWith($",\"value\":{json}}}", body, StringComparison.Ordinal);
		}

		[Fact]
		public async Task Writes_Names_As_Given()
		{
			// Arrange
			var value = Rnd.Str;
			var reply = Reply.Problem(NewProblem(new() { ["Trace_Id"] = Element($"\"{value}\"") })).AssertOk();

			// Act
			var (_, _, body) = await WriteAsync(reply);

			// Assert
			using var json = JsonDocument.Parse(body);
			Assert.Equal(value, json.RootElement.GetProperty("Trace_Id").GetString());
		}

		[Fact]
		public void Ignores_Naming_And_Dictionary_Key_Policies()
		{
			// Arrange
			var options = new JsonSerializerOptions(Helpers.Json)
			{
				DictionaryKeyPolicy = JsonNamingPolicy.SnakeCaseLower,
				PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
			};
			var problem = new Problem
			{
				Title = "Bad Request",
				Status = 400,
				Additional = new Dictionary<string, JsonElement> { ["TraceId"] = Element(/*lang=json,strict*/ """{"InnerName":1}""") }
			};

			// Act
			var result = JsonSerializer.Serialize(problem, options.GetTypeInfo<Problem>());

			// Assert
			Assert.Equal(/*lang=json,strict*/ """{"title":"Bad Request","status":400,"TraceId":{"InnerName":1}}""", result);
		}
	}

	public class Read
	{
		[Fact]
		public void Reads_Unknown_Members_Into_Additional()
		{
			// Arrange
			var traceId = Rnd.Str;
			var body = $$"""{"title":"Bad Request","status":400,"traceId":"{{traceId}}"}""";

			// Act
			var result = JsonSerializer.Deserialize(body, Helpers.Json.GetTypeInfo<Problem>());

			// Assert
			Assert.NotNull(result);
			var (name, value) = Assert.Single(result.Additional);
			Assert.Equal("traceId", name);
			Assert.Equal(traceId, value.GetString());
		}

		[Fact]
		public void No_Unknown_Members_Keeps_Shared_Empty_Instance()
		{
			// Arrange
			var body = /*lang=json,strict*/ """{"title":"Bad Request","status":400}""";

			// Act
			var result = JsonSerializer.Deserialize(body, Helpers.Json.GetTypeInfo<Problem>());

			// Assert
			Assert.NotNull(result);
			Assert.Same(ImmutableDictionary<string, JsonElement>.Empty, result.Additional);
		}

		[Fact]
		public async Task Problem_Read_From_Json_Can_Be_Written()
		{
			// Arrange
			var body = /*lang=json,strict*/ """{"title":"Bad Request","status":400,"traceId":"abc","retry":true}""";
			var problem = JsonSerializer.Deserialize(body, Helpers.Json.GetTypeInfo<Problem>());
			Assert.NotNull(problem);
			var reply = Reply.Problem(problem).AssertOk();

			// Act
			var (result, _, written) = await WriteAsync(reply);

			// Assert
			result.AssertOk();
			Assert.Equal(body, written);
		}
	}
}
