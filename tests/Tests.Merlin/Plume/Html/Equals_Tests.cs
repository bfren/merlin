// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace Merlin.Plume.Html_Tests;

public class Equals_Tests
{
	[Fact]
	public void No_Content_Equals_Empty()
	{
		// Arrange
		string[] items = [];
		Html[] empty = [default, H.Raw(string.Empty), H.Of($""), Html.Each(items, x => H.Of($"{x}"))];

		// Act
		var result = empty.Distinct();

		// Assert
		Assert.Equal([Html.Empty], result);
	}

	[Fact]
	public void Same_Content_Is_Equal()
	{
		// Arrange
		var value = Rnd.Str;

		// Act
		var result = H.Raw(value) == H.Of($"{value}");

		// Assert
		Assert.True(result);
	}

	[Fact]
	public void Different_Content_Is_Not_Equal()
	{
		// Arrange
		var (a, b) = (H.Raw(Rnd.Str), H.Raw(Rnd.Str));

		// Act
		var result = a == b;

		// Assert
		Assert.False(result);
	}
}
