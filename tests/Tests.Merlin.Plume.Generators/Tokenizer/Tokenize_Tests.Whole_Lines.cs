// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace Merlin.Plume.Generators.Tokenizer_Tests;

public partial class Tokenize_Tests
{
	public class Whole_Lines
	{
		[Theory]
		[InlineData("\n")]
		[InlineData("\r\n")]
		public void Block_Alone_On_Its_Line_Removes_The_Line(string nl)
		{
			// Arrange
			var template = $"<ul>{nl}\t{{~@ if a ~}}  {nl}\t<li></li>{nl}  {{~@ /if ~}}{nl}</ul>";

			// Act
			var result = Describe(template);

			// Assert
			Assert.Equal([$"text[<ul>{nl}]", "if[a]", $"text[\t<li></li>{nl}]", "/if[]", "text[</ul>]"], result);
		}

		[Fact]
		public void First_And_Last_Lines_Are_Removed()
		{
			// Arrange

			// Act
			var result = Describe("  {~@ if a ~}\n<p></p>\n  {~@ /if ~}  ");

			// Assert
			Assert.Equal(["if[a]", "text[<p></p>\n]", "/if[]"], result);
		}

		[Fact]
		public void Blocks_On_Following_Lines_Leave_Nothing_Between()
		{
			// Arrange

			// Act
			var result = Describe("{~@ if a ~}\n  {~@ if b ~}\n  {~@ /if ~}\n{~@ /if ~}\n");

			// Assert
			Assert.Equal(["if[a]", "if[b]", "/if[]", "/if[]"], result);
		}

		[Fact]
		public void Blank_Lines_Around_Are_Kept()
		{
			// Arrange

			// Act
			var result = Describe("a\n\n{~@ if a ~}\n\nb");

			// Assert
			Assert.Equal(["text[a\n\n]", "if[a]", "text[\nb]"], result);
		}

		[Fact]
		public void Two_Blocks_On_One_Line_Keep_The_Line()
		{
			// Arrange

			// Act
			var result = Describe("a\n {~@ if a ~}{~@ /if ~}\nb");

			// Assert
			Assert.Equal(["text[a\n ]", "if[a]", "/if[]", "text[\nb]"], result);
		}
	}
}
