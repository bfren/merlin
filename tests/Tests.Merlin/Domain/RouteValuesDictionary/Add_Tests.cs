// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace Merlin.Domain.RouteValuesDictionary_Tests;

public class Add_Tests
{
	[Fact]
	public void Keeps_Existing_Values()
	{
		// Arrange
		var first = Rnd.Str;
		var second = Rnd.Int;
		var values = RouteValuesDictionary.Empty.Add("slug", first);

		// Act
		var result = values.Add("id", second);

		// Assert
		Assert.Equal(first, result["slug"]);
		Assert.Equal(second, result["id"]);
		Assert.Equal(2, result.Count);
	}

	[Fact]
	public void Does_Not_Change_The_Original()
	{
		// Arrange
		var values = RouteValuesDictionary.Empty.Add("slug", Rnd.Str);

		// Act
		_ = values.Add("id", Rnd.Int);

		// Assert
		Assert.Equal("slug", Assert.Single(values).Key);
		Assert.Empty(RouteValuesDictionary.Empty);
	}

	[Fact]
	public void Two_Values_Added_To_The_Same_Original_Are_Separate()
	{
		// Arrange
		// what the router does when a param dead-ends and it tries the next one
		var values = RouteValuesDictionary.Empty.Add("slug", Rnd.Str);

		// Act
		var a = values.Add("a", 1);
		var b = values.Add("b", 2);

		// Assert
		Assert.False(a.ContainsKey("b"));
		Assert.False(b.ContainsKey("a"));
	}

	[Theory]
	[InlineData("id", "other")]
	[InlineData("ID", "other")]
	[InlineData("id", "same")]
	[InlineData("ID", "same")]
	public void Name_Already_Added_Throws(string name, string value)
	{
		// Arrange
		var values = RouteValuesDictionary.Empty.Add("id", "same").Add("slug", Rnd.Str);

		// Act
		var action = () => values.Add(name, value);

		// Assert
		Assert.Equal("name", Assert.Throws<ArgumentException>(action).ParamName);
	}
}
