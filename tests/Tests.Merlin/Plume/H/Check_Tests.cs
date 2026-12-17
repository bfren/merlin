// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Wrap;

namespace Merlin.Plume.H_Tests;

public class Check_Tests
{
	[Fact]
	public void Some_Returns_True_And_The_Value()
	{
		// Arrange
		var value = Rnd.Int;

		// Act
		var result = H.Check(M.Wrap(value));

		// Assert
		Assert.Equal((true, value), result);
	}

	[Fact]
	public void None_Returns_False()
	{
		// Arrange
		Maybe<string> value = M.None;

		// Act
		var (isSome, _) = H.Check(value);

		// Assert
		Assert.False(isSome);
	}
}
