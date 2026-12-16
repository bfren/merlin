// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace Merlin.Plume.Generators.Emitter_Tests;

public partial class Emit_Tests
{
	public class Rendering
	{
		[Theory]
		[InlineData("")]
		[InlineData("<p class=\"a\">b & c</p>")]
		[InlineData("a\r\n\tb \\ \"c\" {d} é")]
		public void Text_Is_Written_As_It_Is(string template)
		{
			// Arrange

			// Act
			var result = Render(template);

			// Assert
			Assert.Equal(template, result);
		}

		[Fact]
		public void Value_Is_Encoded()
		{
			// Arrange

			// Act
			var result = Render("<li>{~ post.Title ~}</li>");

			// Assert
			Assert.Equal("<li>Hello &lt;b&gt;</li>", result);
		}

		[Fact]
		public void Html_Value_Is_Not_Encoded()
		{
			// Arrange

			// Act
			var result = Render("{~ Merlin.Plume.H.Raw(\"<hr>\") ~}");

			// Assert
			Assert.Equal("<hr>", result);
		}

		[Fact]
		public void Opening_Tag_Can_Be_Written()
		{
			// Arrange

			// Act
			var result = Render("{~ \"{~\" ~}");

			// Assert
			Assert.Equal("{~", result);
		}

		[Fact]
		public void Value_Uses_Format()
		{
			// Arrange

			// Act
			var result = Render("{~ post.Date:yyyy-MM-dd ~}");

			// Assert
			Assert.Equal("2026-12-16", result);
		}

		[Theory]
		[InlineData(null, "none")]
		[InlineData("<a>", "&lt;a&gt;")]
		public void Maybe_Can_Be_Unwrapped(string? user, string expected)
		{
			// Arrange

			// Act
			var result = Render("{~ Wrap.M.Wrap(user).UnwrapOr(\"none\") ~}", user: user);

			// Assert
			Assert.Equal(expected, result);
		}

		[Theory]
		[InlineData("{~ post.Title.Length // note ~}")]
		[InlineData("{~ post\n\t.Title\n\t.Length ~}")]
		public void Code_Can_Have_Comments_And_Lines(string template)
		{
			// Arrange

			// Act
			var result = Render(template);

			// Assert
			Assert.Equal("9", result);
		}
	}
}
