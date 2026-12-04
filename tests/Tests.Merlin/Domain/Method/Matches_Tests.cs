// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace Merlin.Domain.Method_Tests;

public class Matches_Tests
{
	[Fact]
	public void Same_Method_Matches()
	{
		// Arrange
		var method = Method.Wrap(Rnd.Str);

		// Act
		var result = method.Matches(Method.Wrap(method.Value));

		// Assert
		Assert.True(result);
	}

	[Fact]
	public void Get_Matches_Head()
	{
		// Arrange

		// Act
		var result = Method.Get.Matches(Method.Head);

		// Assert
		Assert.True(result);
	}

	[Fact]
	public void Head_Does_Not_Match_Get()
	{
		// Arrange

		// Act
		var result = Method.Head.Matches(Method.Get);

		// Assert
		Assert.False(result);
	}

	[Fact]
	public void Other_Method_Does_Not_Match()
	{
		// Arrange

		// Act
		var result = Method.Post.Matches(Method.Put);

		// Assert
		Assert.False(result);
	}

	[Fact]
	public void Is_Case_Sensitive()
	{
		// Arrange

		// Act
		var result = Method.Get.Matches(Method.Wrap("get"));

		// Assert
		Assert.False(result);
	}
}
