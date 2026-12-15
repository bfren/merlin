// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Domain;
using Wrap.Testing;
using static Merlin.Replies.Helpers;

namespace Merlin.Replies.Problem_Tests;

public class Read_Tests
{
	[Fact]
	public void No_Extension_Members_Returns_Problem()
	{
		// Arrange
		var json = /*lang=json,strict*/ """{"title":"Bad Request","status":400,"detail":"x"}""";

		// Act
		var result = Problem.Read(json);

		// Assert
		var problem = result.AssertOk();
		Assert.IsType<Problem>(problem, exactMatch: true);
		Assert.Equal(new Problem { Title = "Bad Request", Status = 400, Detail = "x" }, problem);
	}

	[Fact]
	public void Extension_Members_Returns_ProblemWithAdditional()
	{
		// Arrange
		var traceId = Rnd.Str;
		var json = $$"""{"title":"Bad Request","status":400,"traceId":"{{traceId}}"}""";

		// Act
		var result = Problem.Read(json);

		// Assert
		var problem = Assert.IsType<ProblemWithAdditional>(result.AssertOk());
		Assert.Equal("Bad Request", problem.Title);
		var (name, value) = Assert.Single(problem.Additional);
		Assert.Equal("traceId", name);
		Assert.Equal(traceId, value.GetString());
	}

	[Fact]
	public async Task Problem_With_Extension_Members_Writes_Back_Unchanged()
	{
		// Arrange
		var json = /*lang=json,strict*/ """{"title":"Bad Request","status":400,"traceId":"abc","retry":true}""";
		var problem = Problem.Read(json).AssertOk();
		var reply = Reply.Problem(problem).AssertOk();

		// Act
		var (result, _, written) = await WriteAsync(reply);

		// Assert
		result.AssertOk();
		Assert.Equal(json, written);
	}

	[Fact]
	public void Null_Returns_Failure()
	{
		// Arrange

		// Act
		var result = Problem.Read("null");

		// Assert
		var failure = result.AssertFailure("Problem JSON cannot be null.");
		Assert.Equal(HttpKind.BadRequest, failure.Kind);
	}

	[Theory]
	[InlineData("")]
	[InlineData("{")]
	[InlineData(/*lang=json,strict*/ """{"title":"Bad Request"}""")]
	public void Invalid_Problem_Json_Returns_Failure(string json)
	{
		// Arrange

		// Act
		var result = Problem.Read(json);

		// Assert
		var failure = result.AssertFailure();
		Assert.Equal("Problem JSON is not valid at {Path}.", failure.Message);
		Assert.Equal(HttpKind.BadRequest, failure.Kind);
	}
}
