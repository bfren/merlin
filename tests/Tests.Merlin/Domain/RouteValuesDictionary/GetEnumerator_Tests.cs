// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace Merlin.Domain.RouteValuesDictionary_Tests;

public class GetEnumerator_Tests
{
	private static readonly string[] Names =
		["e", "b", "d", "a", "c"];

	private static RouteValuesDictionary NewValues() =>
		Names.Aggregate(RouteValuesDictionary.Empty, (values, name) => values.Add(name, name + "!"));

	[Fact]
	public void Returns_Values_In_The_Order_They_Were_Added()
	{
		// Arrange
		var values = NewValues();

		// Act
		var result = values.ToArray();

		// Assert
		Assert.Equal([.. Names.Select(n => KeyValuePair.Create<string, object>(n, n + "!"))], result);
	}

	[Fact]
	public void Keys_And_Values_Have_The_Same_Order()
	{
		// Arrange
		var values = NewValues();

		// Act
		var keys = values.Keys;
		var result = values.Values;

		// Assert
		Assert.Equal(Names, keys);
		Assert.Equal(Names.Select(n => (object)(n + "!")), result);
	}

	[Fact]
	public void Empty_Returns_Nothing()
	{
		// Arrange

		// Act
		var count = RouteValuesDictionary.Empty.Count;
		var result = RouteValuesDictionary.Empty.ToArray();

		// Assert
		Assert.Equal(0, count);
		Assert.Empty(result);
	}
}
