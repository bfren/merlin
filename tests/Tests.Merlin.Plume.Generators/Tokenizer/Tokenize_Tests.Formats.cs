// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace Merlin.Plume.Generators.Tokenizer_Tests;

public partial class Tokenize_Tests
{
	public class Formats
	{
		[Theory]
		[InlineData("p.Price:N2", "p.Price", "N2")]
		[InlineData("p.Date:yyyy-MM-dd", "p.Date", "yyyy-MM-dd")]
		[InlineData("p.Date:yyyy-MM-dd HH:mm", "p.Date", "yyyy-MM-dd HH:mm")]
		[InlineData("p.Price : N2", "p.Price", "N2")]
		[InlineData("p.Dates[0]:d", "p.Dates[0]", "d")]
		[InlineData("F(p, b: 2):N2", "F(p, b: 2)", "N2")]
		[InlineData("(a ? b : c):N2", "(a ? b : c)", "N2")]
		[InlineData("a ? b : c:N2", "a ? b : c", "N2")]
		public void Follows_The_First_Colon_After_The_Expression(string code, string expression, string format)
		{
			// Arrange

			// Act
			var result = Describe($"{{~ {code} ~}}");

			// Assert
			Assert.Equal([$"value[{expression}] format[{format}]"], result);
		}

		[Theory]
		[InlineData("a ? b : c")]
		[InlineData("F(b: 2)")]
		[InlineData("global::System.DateTime.Now")]
		[InlineData("\"a:b\"")]
		[InlineData("$\"{a:N2}\"")]
		[InlineData("a is string ? b : c")]
		[InlineData("a switch { 1 => b, _ => c }")]
		public void Colon_Inside_The_Expression_Is_Not_A_Format(string code)
		{
			// Arrange

			// Act
			var result = Describe($"{{~ {code} ~}}");

			// Assert
			Assert.Equal([$"value[{code}]"], result);
		}

		[Fact]
		public void Invalid_Code_Is_Kept_For_The_Compiler_To_Report()
		{
			// Arrange

			// Act
			var result = Describe("{~ a b ~}");

			// Assert
			Assert.Equal(["value[a b]"], result);
		}
	}
}
