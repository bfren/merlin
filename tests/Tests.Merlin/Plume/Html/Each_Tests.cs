// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace Merlin.Plume.Html_Tests;

public class Each_Tests
{
	[Fact]
	public void Joins_Items_In_Order()
	{
		// Arrange
		var (a, b) = (Rnd.Str, Rnd.Str);
		string[] items = [a, b];

		// Act
		var result = Html.Each(items, x => H.Of($"<li>{x}</li>"));

		// Assert
		Assert.Equal($"<li>{a}</li><li>{b}</li>", result.Value);
	}

	[Fact]
	public void No_Items_Is_Empty()
	{
		// Arrange
		string[] items = [];

		// Act
		var result = Html.Each(items, x => H.Of($"<li>{x}</li>"));

		// Assert
		Assert.Equal(string.Empty, result.Value);
	}
}
