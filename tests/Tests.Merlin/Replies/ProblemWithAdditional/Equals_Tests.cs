// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Text.Json;
using Wrap.Testing;

namespace Merlin.Replies.ProblemWithAdditional_Tests;

public class Equals_Tests
{
	private static ProblemWithAdditional New(string title, Dictionary<string, JsonElement> additional) =>
		new() { Title = title, Status = 400, Additional = additional };

	[Fact]
	public void Same_Members_In_Different_Dictionaries_Are_Equal()
	{
		// Arrange
		var title = Rnd.Str;
		var p0 = New(title, new() { ["a"] = JsonElement.Parse("1"), ["b"] = JsonElement.Parse("""{"x":[1,2]}""") });
		var p1 = New(title, new() { ["b"] = JsonElement.Parse("""{ "x": [1, 2] }"""), ["a"] = JsonElement.Parse("1") });

		// Act
		var result = p0 == p1;

		// Assert
		Assert.True(result);
		Assert.Equal(p0.GetHashCode(), p1.GetHashCode());
	}

	[Fact]
	public void Problems_Read_From_Same_Json_Are_Equal()
	{
		// Arrange
		var body = /*lang=json,strict*/ """{"title":"x","status":400,"a":1}""";

		// Act
		var p0 = Problem.Read(body).AssertOk();
		var p1 = Problem.Read(body).AssertOk();

		// Assert
		Assert.IsType<ProblemWithAdditional>(p0);
		Assert.Equal(p0, p1);
	}

	[Fact]
	public void Different_Value_Is_Not_Equal()
	{
		// Arrange
		var title = Rnd.Str;
		var p0 = New(title, new() { ["a"] = JsonElement.Parse("1") });
		var p1 = New(title, new() { ["a"] = JsonElement.Parse("2") });

		// Act
		var result = p0 == p1;

		// Assert
		Assert.False(result);
	}

	[Fact]
	public void Different_Key_Is_Not_Equal()
	{
		// Arrange
		var title = Rnd.Str;
		var p0 = New(title, new() { ["a"] = JsonElement.Parse("1") });
		var p1 = New(title, new() { ["b"] = JsonElement.Parse("1") });

		// Act
		var result = p0 == p1;

		// Assert
		Assert.False(result);
	}

	[Fact]
	public void Different_Standard_Member_Is_Not_Equal()
	{
		// Arrange
		var p0 = New(Rnd.Str, []);
		var p1 = p0 with { Detail = Rnd.Str };

		// Act
		var result = p0 == p1;

		// Assert
		Assert.False(result);
	}
}
