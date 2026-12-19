// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Globalization;
using Microsoft.CodeAnalysis;

namespace Merlin.Plume.Generators.Emitter_Tests;

public partial class Emit_Tests
{
	/// <summary>
	/// Each expected result ends with the text the error points to, so a wrong <c>#line</c> fails the test.
	/// </summary>
	public class Compiler_Errors
	{
		[Theory]
		[InlineData("<p>{~ post.Titel ~}</p>", "CS1061 Titel")]
		[InlineData("<p>\r\n\t<b>{~ post.Titel ~}</b></p>", "CS1061 Titel")]
		[InlineData("{~ post.Title\n   .Foo ~}", "CS1061 Foo")]
		[InlineData("{~@ if post.Titel ~}{~@ /if ~}", "CS1061 Titel")]
		[InlineData("{~@ if user is null ~}{~@ else if post.Titel ~}{~@ /if ~}", "CS1061 Titel")]
		[InlineData("{~@ each p in pots ~}{~@ /each ~}", "CS0103 pots")]
		[InlineData("{~@ each post in posts ~}{~@ /each ~}", "CS0136 post")]
		[InlineData("{~@ each p in posts ~}{~@ /each ~}{~ p.Title ~}", "CS0103 p")]
		public void Point_To_The_Name(string template, string expected)
		{
			// Arrange

			// Act
			var result = CompilerErrors(template);

			// Assert
			Assert.Equal([expected], result);
		}

		[Theory]
		[InlineData("<p>{~ post ~}</p>", "CS0311 ")]
		[InlineData("<p>{~ post.Title:N2 ~}</p>", "CS0311 ")]
		[InlineData("<p>{~ post.Published ~}</p>", "CS0315 ")]
		public void Wrong_Type_Is_Reported_In_The_Template(string template, string expected)
		{
			// Arrange

			// Act
			var result = CompilerErrors(template);

			// Assert
			Assert.StartsWith(expected, Assert.Single(result), StringComparison.Ordinal);
		}

		// the template has to say what to write for None, rather than leave a blank nobody meant (#64). That includes
		// 'x is None ? "nothing" : x', whose type is still Maybe<T>: allowing it needs a special case in the emitter,
		// and UnwrapOr is simpler
		[Theory]
		[InlineData("{~ posts.Select(x => x.Title).FirstOrNone() ~}", "UnwrapOr")]
		[InlineData("{~ posts.Select(x => x.Date).FirstOrNone():yyyy ~}", "UnwrapOr")]
		[InlineData("{~ posts.Select(x => Merlin.Plume.H.Raw(x.Title)).FirstOrNone() ~}", "UnwrapOr")]
		[InlineData("{~ posts.Select(x => x.Title).FirstOrNone() is var x && x is Wrap.None ? \"nothing\" : x ~}", "UnwrapOr")]
		[InlineData("{~ Wrap.R.Wrap(post.Title) ~}", "before the template")]
		public void Maybe_Or_Result_Is_Refused_With_Advice(string template, string advice)
		{
			// Arrange
			var (body, _) = Emit(template);

			// Act
			var result = Compile(body).GetDiagnostics(TestContext.Current.CancellationToken).Where(x => x.Severity >= DiagnosticSeverity.Warning);

			// Assert
			var error = Assert.Single(result);
			Assert.StartsWith("CS0619 ", Describe(error, template), StringComparison.Ordinal);
			Assert.Contains(advice, error.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
		}

		[Fact]
		public void Possible_Null_Is_Reported()
		{
			// Arrange

			// Act
			var result = CompilerErrors("{~ user.Length ~}");

			// Assert
			Assert.Equal(["CS8602 user"], result);
		}

		[Fact]
		public void Null_Check_In_If_Applies_Inside_It()
		{
			// Arrange

			// Act
			var result = CompilerErrors("{~@ if user is not null ~}{~ user.Length ~}{~@ /if ~}");

			// Assert
			Assert.Empty(result);
		}
	}
}
