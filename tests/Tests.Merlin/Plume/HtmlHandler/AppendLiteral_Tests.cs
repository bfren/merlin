// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace Merlin.Plume.HtmlHandler_Tests;

public class AppendLiteral_Tests
{
	[Fact]
	public void Template_Text_Is_Not_Encoded()
	{
		// Arrange

		// Act
		var result = H.Of($"<p class=\"a\">b & c</p>");

		// Assert
		Assert.Equal("<p class=\"a\">b & c</p>", result.Value);
	}
}
