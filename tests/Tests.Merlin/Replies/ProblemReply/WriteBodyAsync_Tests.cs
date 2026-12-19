// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Text.Json;
using Wrap.Testing;
using static Merlin.Replies.Helpers;

namespace Merlin.Replies.ProblemReply_Tests;

public partial class WriteBodyAsync_Tests
{
	[Theory]
	[InlineData(false, false, false)]
	[InlineData(true, false, false)]
	[InlineData(false, true, false)]
	[InlineData(false, false, true)]
	[InlineData(true, true, true)]
	public async Task No_Extension_Members_Writes_Problem(bool type, bool detail, bool instance)
	{
		// Arrange
		var problem = new Problem
		{
			Title = Rnd.Str,
			Status = Rnd.Int,
			Type = type ? Rnd.Str : null,
			Detail = detail ? Rnd.Str : null,
			Instance = instance ? Rnd.Str : null
		};
		var expected = JsonSerializer.Serialize(problem, Helpers.Json.GetTypeInfo<Problem>());

		// Act
		var (result, _, body) = await WriteAsync(new ProblemReply(problem));

		// Assert
		result.AssertTrue();
		Assert.Equal(expected, body);
	}

	[Fact]
	public async Task Extension_Members_Are_Written_After_Standard_Members()
	{
		// Arrange
		var problem = new Problem { Title = "Not Found", Status = 404, Detail = "x" };
		var additional = new Dictionary<string, JsonElement> { ["traceId"] = JsonElement.Parse("\"abc\"") };

		// Act
		var (result, _, body) = await WriteAsync(new ProblemReply(problem, additional));

		// Assert
		result.AssertTrue();
		Assert.Equal(/*lang=json,strict*/ """{"title":"Not Found","status":404,"detail":"x","traceId":"abc"}""", body);
	}

	[Fact]
	public void Problem_Has_Source_Generated_Fast_Path()
	{
		// Arrange
		// the reason extension members are kept apart from Problem: [JsonExtensionData] would take its fast path away,
		// which cost every problem reply 312 B, with or without extension members (#100)
		var info = Helpers.Json.GetTypeInfo<Problem>();

		// Act
		var handler = info.SerializeHandler;

		// Assert
		Assert.NotNull(handler);
	}
}
