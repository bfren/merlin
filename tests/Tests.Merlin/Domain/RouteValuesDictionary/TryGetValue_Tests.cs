// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace Merlin.Domain.RouteValuesDictionary_Tests;

public class TryGetValue_Tests
{
	[Theory]
	[InlineData("id")]
	[InlineData("ID")]
	public void Finds_Value_Ignoring_Case(string key)
	{
		// Arrange
		var value = Rnd.Int;
		var values = RouteValuesDictionary.Empty.Add("id", value).Add("slug", Rnd.Str);

		// Act
		var result = values.TryGetValue(key, out var found);

		// Assert
		Assert.True(result);
		Assert.Equal(value, found);
		Assert.Equal(value, values[key]);
		Assert.True(values.ContainsKey(key));
	}

	// an empty name is here because Empty ends every set of values, and must not be found as one of them
	[Theory]
	[InlineData("missing")]
	[InlineData("")]
	public void Unknown_Name_Is_Not_Found(string key)
	{
		// Arrange
		var values = RouteValuesDictionary.Empty.Add("id", Rnd.Int);

		// Act
		var result = values.TryGetValue(key, out _);
		var get = () => values[key];

		// Assert
		Assert.False(result);
		Assert.False(values.ContainsKey(key));
		Assert.Throws<KeyNotFoundException>(get);
	}
}
