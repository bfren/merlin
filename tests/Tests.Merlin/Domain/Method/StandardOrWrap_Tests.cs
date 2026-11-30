// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace Merlin.Domain.Method_Tests;

public class StandardOrWrap_Tests
{
	private static readonly Method[] Named =
		[Method.Get, Method.Head, Method.Post, Method.Put, Method.Delete, Method.Patch, Method.Options, Method.Connect, Method.Trace];

	[Theory]
	[InlineData("GET")]
	[InlineData("HEAD")]
	[InlineData("POST")]
	[InlineData("PUT")]
	[InlineData("DELETE")]
	[InlineData("PATCH")]
	[InlineData("OPTIONS")]
	[InlineData("CONNECT")]
	[InlineData("TRACE")]
	public void Standard_Method_Returns_Named_Instance(string value)
	{
		// Arrange
		var expected = Assert.Single(Named, m => m.Value == value);

		// Act
		var result = Method.StandardOrWrap(value);

		// Assert
		Assert.Same(expected, result);
	}

	[Fact]
	public void Other_Method_Returns_Wrapped_Value()
	{
		// Arrange
		var value = Rnd.Str;

		// Act
		var result = Method.StandardOrWrap(value);

		// Assert
		Assert.Equal(value, result.Value);
	}

	[Theory]
	[InlineData("get")]
	[InlineData("Get")]
	[InlineData("post")]
	public void Is_Case_Sensitive(string value)
	{
		// Arrange

		// Act
		var result = Method.StandardOrWrap(value);

		// Assert
		Assert.Equal(value, result.Value);
		Assert.NotEqual(Method.Wrap(value.ToUpperInvariant()), result);
	}
}
