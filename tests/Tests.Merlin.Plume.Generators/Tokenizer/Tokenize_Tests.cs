// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Microsoft.CodeAnalysis.Text;

namespace Merlin.Plume.Generators.Tokenizer_Tests;

public partial class Tokenize_Tests
{
	/// <summary>
	/// Tokenize a template and describe each token, leaving out its position (see <see cref="Positions"/>).
	/// </summary>
	private static string[] Describe(string template) =>
		[.. Tokenizer.Tokenize(template).Select(t => t switch
		{
			Token.Literal x => $"text[{x.Text}]",
			Token.Value { Format: null } x => $"value[{x.Code}]",
			Token.Value x => $"value[{x.Code}] format[{x.Format}]",
			Token.Block x => $"{x.Keyword}[{x.Code}]",
			Token.Unclosed => "unclosed"
		})];

	private static string At(string template, TextSpan span) =>
		template.Substring(span.Start, span.Length);

	[Fact]
	public void Empty_Template_Has_No_Tokens()
	{
		// Arrange

		// Act
		var result = Tokenizer.Tokenize(string.Empty);

		// Assert
		Assert.Empty(result);
	}

	[Theory]
	[InlineData("<p>Hello</p>")]
	[InlineData("a { b } ~ c")]
	[InlineData("{{ vue }}")]
	[InlineData("  \r\n\t<p>\n\n</p>  ")]
	public void Text_Without_Tags_Is_One_Literal(string template)
	{
		// Arrange

		// Act
		var result = Describe(template);

		// Assert
		Assert.Equal([$"text[{template}]"], result);
	}
}
