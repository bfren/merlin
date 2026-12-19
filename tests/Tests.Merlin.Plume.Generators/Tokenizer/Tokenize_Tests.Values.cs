// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace Merlin.Plume.Generators.Tokenizer_Tests;

public partial class Tokenize_Tests
{
	public class Values
	{
		[Fact]
		public void Text_Around_Value_Is_Kept()
		{
			// Arrange

			// Act
			var result = Describe("<li>{~ p.Title ~}</li>");

			// Assert
			Assert.Equal(["text[<li>]", "value[p.Title]", "text[</li>]"], result);
		}

		[Theory]
		[InlineData("{~ p.Title ~}")]
		[InlineData("{~p.Title~}")]
		[InlineData("{~\r\n\tp.Title\r\n~}")]
		public void Whitespace_Inside_Tag_Is_Ignored(string template)
		{
			// Arrange

			// Act
			var result = Describe(template);

			// Assert
			Assert.Equal(["value[p.Title]"], result);
		}

		[Fact]
		public void Adjacent_Values_Have_No_Literal_Between()
		{
			// Arrange

			// Act
			var result = Describe("{~ a ~}{~ b ~}");

			// Assert
			Assert.Equal(["value[a]", "value[b]"], result);
		}

		[Fact]
		public void Value_Alone_On_Its_Line_Keeps_The_Line()
		{
			// Arrange

			// Act
			var result = Describe("<ul>\n  {~ a ~}\n</ul>");

			// Assert
			Assert.Equal(["text[<ul>\n  ]", "value[a]", "text[\n</ul>]"], result);
		}

		[Fact]
		public void Opening_Tag_Can_Be_Written_As_A_String()
		{
			// Arrange

			// Act
			var result = Describe("{~ \"{~\" ~}");

			// Assert
			Assert.Equal(["value[\"{~\"]"], result);
		}

		[Fact]
		public void Empty_Tag_Is_A_Value_With_No_Code()
		{
			// Arrange

			// Act
			var result = Describe("{~ ~}");

			// Assert
			Assert.Equal(["value[]"], result);
		}

		// there is no tag for unencoded values: Html is already written as it is, so one would only make it easy to
		// skip encoding a string, which H.Raw does where it can be seen (#64)
		[Fact]
		public void Exclamation_Mark_Is_Part_Of_The_Code()
		{
			// Arrange

			// Act
			var result = Describe("{~! a ~}");

			// Assert
			Assert.Equal(["value[! a]"], result);
		}
	}
}
