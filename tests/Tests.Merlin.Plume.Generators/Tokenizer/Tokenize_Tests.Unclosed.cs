// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace Merlin.Plume.Generators.Tokenizer_Tests;

public partial class Tokenize_Tests
{
	public class Unclosed
	{
		[Theory]
		[InlineData("{~ a")]
		[InlineData("{~@ if a }")]
		[InlineData("{~# a")]
		[InlineData("{~")]
		public void Tag_Is_The_Last_Token(string tag)
		{
			// Arrange

			// Act
			var result = Describe($"<p>{tag}\n</p>");

			// Assert
			Assert.Equal(["text[<p>]", "unclosed"], result);
		}

		[Fact]
		public void Tag_At_The_End_Of_The_Template()
		{
			// Arrange

			// Act
			var result = Describe("{~");

			// Assert
			Assert.Equal(["unclosed"], result);
		}

		[Fact]
		public void Closing_Must_Not_Share_The_Opening_Tilde()
		{
			// Arrange

			// Act
			var result = Describe("{~}");

			// Assert
			Assert.Equal(["unclosed"], result);
		}
	}
}
