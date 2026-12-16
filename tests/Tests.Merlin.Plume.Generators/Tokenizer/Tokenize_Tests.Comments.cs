// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace Merlin.Plume.Generators.Tokenizer_Tests;

public partial class Tokenize_Tests
{
	public class Comments
	{
		[Fact]
		public void Have_No_Token()
		{
			// Arrange

			// Act
			var result = Describe("a {~# b ~} c");

			// Assert
			Assert.Equal(["text[a ]", "text[ c]"], result);
		}

		[Fact]
		public void Can_Hold_An_Opening_Tag()
		{
			// Arrange

			// Act
			var result = Describe("{~# was {~ a ~}b");

			// Assert
			Assert.Equal(["text[b]"], result);
		}

		[Theory]
		[InlineData("a\n  {~# b ~}\nc")]
		[InlineData("a\n  {~# b\n     b ~}  \nc")]
		public void Alone_On_Their_Lines_Remove_The_Lines(string template)
		{
			// Arrange

			// Act
			var result = Describe(template);

			// Assert
			Assert.Equal(["text[a\n]", "text[c]"], result);
		}
	}
}
