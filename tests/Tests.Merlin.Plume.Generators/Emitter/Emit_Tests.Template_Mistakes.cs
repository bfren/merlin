// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Microsoft.CodeAnalysis;

namespace Merlin.Plume.Generators.Emitter_Tests;

public partial class Emit_Tests
{
	/// <summary>
	/// Mistakes the generator reports itself, each with the text it points to.
	/// </summary>
	public class Template_Mistakes
	{
		[Theory]
		[InlineData("<p>{~ a", "PLUME002 {~")]
		[InlineData("{~@ if user is null ~}<p>{~ a", "PLUME002 {~")]
		[InlineData("a\n{~@ if user is null ~}\n{~@ each p in posts ~}{~@ /each ~}", "PLUME003 {~@ if user is null ~}")]
		[InlineData("{~@ each p in posts ~}", "PLUME003 {~@ each p in posts ~}")]
		[InlineData("{~@ /if ~}", "PLUME004 {~@ /if ~}")]
		[InlineData("{~@ /each ~}", "PLUME004 {~@ /each ~}")]
		[InlineData("{~@ else ~}", "PLUME004 {~@ else ~}")]
		[InlineData("{~@ else if user is null ~}", "PLUME004 {~@ else if user is null ~}")]
		[InlineData("{~@ each p in posts ~}{~@ else ~}{~@ /each ~}", "PLUME004 {~@ else ~}")]
		[InlineData("{~@ if user is null ~}{~@ else ~}{~@ else if true ~}{~@ /if ~}", "PLUME004 {~@ else if true ~}")]
		[InlineData("{~@ foreach p in posts ~}", "PLUME005 {~@ foreach p in posts ~}")]
		[InlineData("{~@ wibble ~}", "PLUME005 {~@ wibble ~}")]
		[InlineData("{~@ ~}", "PLUME005 {~@ ~}")]
		[InlineData("{~@ if user is null ~}{~@ else iffy ~}{~@ /if ~}", "PLUME005 {~@ else iffy ~}")]
		[InlineData("{~@ if user is null ~}{~@ /if a ~}", "PLUME005 {~@ /if a ~}")]
		[InlineData("{~@ each p in posts ~}{~@ /each p ~}", "PLUME005 {~@ /each p ~}")]
		[InlineData("{~ ~}", "PLUME006 {~ ~}")]
		[InlineData("{~@ if ~}{~@ /if ~}", "PLUME006 {~@ if ~}")]
		[InlineData("{~@ each ~}{~@ /each ~}", "PLUME006 {~@ each ~}")]
		public void Point_To_The_Tag(string template, string expected)
		{
			// Arrange

			// Act
			var result = Mistakes(template);

			// Assert
			Assert.Equal([expected], result);
		}

		[Theory]
		[InlineData("{~ F(post ~}", "")]
		[InlineData("{~ a b ~}", "b")]
		[InlineData("{~ post.Title) ~}", ")")]
		[InlineData("{~ post.Title; ~}", ";")]
		[InlineData("{~ post. ~}", "")]
		[InlineData("{~@ if user) ~}{~@ /if ~}", ")")]
		[InlineData("{~@ each p ~}{~@ /each ~}", "")]
		[InlineData("{~@ each p of posts ~}{~@ /each ~}", "of")]
		[InlineData("{~@ each p in posts) ~}{~@ /each ~}", "")]
		public void Invalid_Code_Points_To_The_Error(string template, string expected)
		{
			// Arrange

			// Act
			var result = Mistakes(template);

			// Assert
			Assert.Equal([$"PLUME007 {expected}"], result);
		}

		[Fact]
		public void Wrong_Close_Is_Reported_Once()
		{
			// Arrange
			var template = "{~@ if true ~}{~@ each p in posts ~}{~@ /if ~}{~@ if true ~}{~@ /if ~}";

			// Act
			var result = Mistakes(template);

			// Assert
			Assert.Equal(["PLUME004 {~@ /if ~}"], result);
		}

		[Fact]
		public void Every_Mistake_Is_Reported()
		{
			// Arrange
			var template = "{~ ~}{~@ wibble ~}{~@ each p in posts ~}{~@ if true ~}";

			// Act
			var result = Mistakes(template);

			// Assert
			Assert.Equal(["PLUME006 {~ ~}", "PLUME005 {~@ wibble ~}", "PLUME003 {~@ each p in posts ~}", "PLUME003 {~@ if true ~}"], result);
		}

		[Fact]
		public void Body_Still_Compiles()
		{
			// Arrange
			var (body, _) = Emit("{~ ~}");

			// Act
			var result = Compile(body).GetDiagnostics(TestContext.Current.CancellationToken).Where(x => x.Severity >= DiagnosticSeverity.Warning);

			// Assert
			Assert.Empty(result);
		}
	}

	public class Messages
	{
		[Theory]
		[InlineData("{~ a", "This tag has no closing '~}'")]
		[InlineData("{~@ if true ~}", "This 'if' has no '/if'")]
		[InlineData("{~@ /if ~}", "'/if' does not match an open 'if'")]
		[InlineData("\n{~@ each p in posts ~}{~@ /if ~}{~@ /each ~}", "'/if' does not match the 'each' on line 2")]
		[InlineData("{~@ if true ~}{~@ else ~}{~@ else ~}{~@ /if ~}", "'else' does not match the 'else' on line 1")]
		[InlineData("{~@ foreach p in posts ~}", "'foreach' is not a statement: use 'each', such as 'each post in posts'")]
		[InlineData("{~@ wibble a ~}", "'wibble a' is not a statement: use if, else if, else, /if, each or /each")]
		[InlineData("{~@ if true ~}{~@ else a ~}{~@ /if ~}", "'else' takes nothing after it: write '{~@ else ~}', then the rest in its own tag")]
		[InlineData("{~@ if true ~}{~@ /if a ~}", "'/if' takes nothing after it: write '{~@ /if ~}', then the rest in its own tag")]
		[InlineData("{~@ if ~}{~@ /if ~}", "This tag needs a condition, such as 'post.Published'")]
		[InlineData("{~ F(post ~}", ") expected")]
		[InlineData("{~ a b ~}", "'b' is not expected here")]
		[InlineData("{~@ each p of posts ~}{~@ /each ~}", "'in' expected")]
		[InlineData("{~@ each p ~}{~@ /each ~}", "'in' expected")]
		public void Say_What_Is_Wrong(string template, string expected)
		{
			// Arrange

			// Act
			var result = Message(template);

			// Assert
			Assert.Equal(expected, result);
		}
	}
}
