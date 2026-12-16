// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace Merlin.Plume.Generators.Emitter_Tests;

public partial class Emit_Tests
{
	public class Blocks
	{
		[Theory]
		[InlineData("a", "1")]
		[InlineData("b", "2")]
		[InlineData("c", "3")]
		public void Writes_The_Branch_That_Matches(string user, string expected)
		{
			// Arrange
			var template = "{~@ if user == \"a\" ~}1{~@ else if user == \"b\" ~}2{~@ else ~}3{~@ /if ~}";

			// Act
			var result = Render(template, user: user);

			// Assert
			Assert.Equal(expected, result);
		}

		[Fact]
		public void Each_Writes_Every_Item()
		{
			// Arrange
			var template = """
				<ul>
				  {~@ each p in posts ~}
				    {~@ if p.Published ~}
				  <li>{~ p.Title ~}</li>
				    {~@ else ~}
				  <li>Draft</li>
				    {~@ /if ~}
				  {~@ /each ~}
				</ul>
				""".ReplaceLineEndings("\n");

			// Act
			var result = Render(template, posts: [new("A", default), new("B", default, Published: false)]);

			// Assert
			Assert.Equal("<ul>\n  <li>A</li>\n  <li>Draft</li>\n</ul>", result);
		}

		[Fact]
		public void Each_Can_Deconstruct()
		{
			// Arrange
			var template = "{~@ each (i, p) in posts.Index() ~}{~ i ~}{~ p.Title ~}{~@ /each ~}";

			// Act
			var result = Render(template, posts: [new("A", default), new("B", default)]);

			// Assert
			Assert.Equal("0A1B", result);
		}

		[Fact]
		public void Ifs_Can_Use_The_Same_Variable_Name()
		{
			// Arrange
			var template = "{~@ if user is { } x ~}{~ x ~}{~@ /if ~}{~@ if post.Title is { } x ~}{~ x.Length ~}{~@ /if ~}";

			// Act
			var result = Render(template, user: "a");

			// Assert
			Assert.Equal("a9", result);
		}

		[Fact]
		public void If_In_An_Else_Is_Closed_Separately()
		{
			// Arrange
			var template = "{~@ if user is null ~}1{~@ else ~}{~@ if user == \"a\" ~}2{~@ else ~}3{~@ /if ~}{~@ /if ~}4";

			// Act
			var result = Render(template, user: "a");

			// Assert
			Assert.Equal("24", result);
		}
	}
}
