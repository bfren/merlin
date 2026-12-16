// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace Merlin.Plume.Generators.Tokenizer_Tests;

public partial class Tokenize_Tests
{
	public class Positions
	{
		[Fact]
		public void Literal_Is_Its_Text()
		{
			// Arrange
			var template = "a\n{~@ if b ~}\n<p></p>{~ c ~}";

			// Act
			var result = Tokenizer.Tokenize(template);

			// Assert
			Assert.All(result.OfType<Token.Literal>(), x => Assert.Equal(x.Text, At(template, x.Span)));
			Assert.Equal([0, 14], result.OfType<Token.Literal>().Select(x => x.Span.Start));
		}

		[Theory]
		[InlineData("<p>{~  a.B  ~}</p>", "{~  a.B  ~}", 7)]
		[InlineData("<p>{~  a.B : N2 ~}</p>", "{~  a.B : N2 ~}", 7)]
		public void Value_Has_Tag_And_Code(string template, string tag, int code)
		{
			// Arrange

			// Act
			var result = Tokenizer.Tokenize(template);

			// Assert
			var value = Assert.Single(result.OfType<Token.Value>());
			Assert.Equal(tag, At(template, value.Span));
			Assert.Equal("a.B", value.Code);
			Assert.Equal("a.B", At(template, value.CodeSpan));
			Assert.Equal(code, value.CodeSpan.Start);
		}

		[Theory]
		[InlineData("if")]
		[InlineData("else if")]
		public void Block_Has_Tag_And_Code(string keyword)
		{
			// Arrange
			var tag = $"{{~@ {keyword}  a.B  ~}}";
			var template = $"<p>\n  {tag}\n</p>";

			// Act
			var result = Tokenizer.Tokenize(template);

			// Assert
			var block = Assert.Single(result.OfType<Token.Block>());
			Assert.Equal(tag, At(template, block.Span));
			Assert.Equal("a.B", At(template, block.CodeSpan));
		}

		[Fact]
		public void Unclosed_Is_The_Opening_Of_The_Tag()
		{
			// Arrange
			var template = "{~ a ~}<p>{~ b</p>";

			// Act
			var result = Tokenizer.Tokenize(template);

			// Assert
			var unclosed = Assert.IsType<Token.Unclosed>(result[^1]);
			Assert.Equal((10, 2), (unclosed.Span.Start, unclosed.Span.Length));
		}
	}
}
