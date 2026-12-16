// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace Merlin.Plume.Generators.Tokenizer_Tests;

public partial class Tokenize_Tests
{
	public class Blocks
	{
		[Theory]
		[InlineData("{~@ if a.B ~}", "if[a.B]")]
		[InlineData("{~@if a.B~}", "if[a.B]")]
		[InlineData("{~@ if(a.B) ~}", "if[(a.B)]")]
		[InlineData("{~@ else if a.B ~}", "else if[a.B]")]
		[InlineData("{~@ else  if a.B ~}", "else if[a.B]")]
		[InlineData("{~@ else ~}", "else[]")]
		[InlineData("{~@ else iffy ~}", "else[iffy]")]
		[InlineData("{~@ /if ~}", "/if[]")]
		[InlineData("{~@ each p in posts ~}", "each[p in posts]")]
		[InlineData("{~@ each (a, b) in posts ~}", "each[(a, b) in posts]")]
		[InlineData("{~@ /each ~}", "/each[]")]
		public void Splits_Keyword_From_Code(string template, string expected)
		{
			// Arrange

			// Act
			var result = Describe(template);

			// Assert
			Assert.Equal([expected], result);
		}

		[Theory]
		[InlineData("{~@ foreach p in posts ~}", "foreach[p in posts]")]
		[InlineData("{~@ ~}", "[]")]
		public void Unknown_Keyword_Is_Kept_To_Be_Reported_Later(string template, string expected)
		{
			// Arrange

			// Act
			var result = Describe(template);

			// Assert
			Assert.Equal([expected], result);
		}

		[Fact]
		public void Blocks_In_A_Line_Of_Text_Keep_The_Text()
		{
			// Arrange

			// Act
			var result = Describe("<p> {~@ if a ~} b {~@ /if ~} </p>");

			// Assert
			Assert.Equal(["text[<p> ]", "if[a]", "text[ b ]", "/if[]", "text[ </p>]"], result);
		}
	}
}
