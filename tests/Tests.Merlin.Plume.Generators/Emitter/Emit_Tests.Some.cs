// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace Merlin.Plume.Generators.Emitter_Tests;

public partial class Emit_Tests
{
	/// <summary>
	/// <c>x is Some y</c> in a condition, where <c>Wrap.M.Wrap(user)</c> is <c>None</c> when <c>user</c> is null.
	/// </summary>
	public class Some
	{
		[Theory]
		[InlineData("{~@ if Wrap.M.Wrap(user) is Some x ~}{~ x ~}{~@ else ~}none{~@ /if ~}")]
		[InlineData("{~@ if Wrap.M.Wrap(user) is not Some x ~}none{~@ else ~}{~ x ~}{~@ /if ~}")]
		[InlineData("{~@ if Wrap.M.Wrap(user) is Some x && x.Length > 0 ~}{~ x ~}{~@ else ~}none{~@ /if ~}")]
		[InlineData("{~@ if post.Published && Wrap.M.Wrap(user) is Some x && Wrap.M.Wrap(x) is Some y ~}{~ y ~}{~@ else ~}none{~@ /if ~}")]
		[InlineData("{~@ if (Wrap.M.Wrap(user) is Some x) ~}{~ x ~}{~@ else ~}none{~@ /if ~}")]
		[InlineData("{~@ if !post.Published ~}draft{~@ else if Wrap.M.Wrap(user) is Some x ~}{~ x ~}{~@ else ~}none{~@ /if ~}")]
		[InlineData("{~@ if Wrap.M.Wrap(user) is Some _ ~}{~ user ~}{~@ else ~}none{~@ /if ~}")]
		[InlineData("{~@ if Wrap.M.Wrap(user) // note\n\tis Some x // note\n~}{~ x ~}{~@ else ~}none{~@ /if ~}")]
		[InlineData("{~@ if Wrap.M.Wrap(user) is Wrap.Some<string>(var x) ~}{~ x ~}{~@ else ~}none{~@ /if ~}")]
		public void Chooses_The_Branch_And_Names_The_Value(string template)
		{
			// Arrange

			// Act
			var some = Render(template, user: "a<b");
			var none = Render(template);

			// Assert
			Assert.Equal("a&lt;b", some);
			Assert.Equal("none", none);
		}

		[Theory]
		[InlineData("{~@ if Wrap.M.Wrap(user) is Some ~}some{~@ else ~}none{~@ /if ~}")]
		[InlineData("{~@ if Wrap.M.Wrap(user) is Some && post.Published ~}some{~@ else ~}none{~@ /if ~}")]
		[InlineData("{~@ if post.Published && Wrap.M.Wrap(user) is Some x && Wrap.M.Wrap(x) is Some ~}some{~@ else ~}none{~@ /if ~}")]
		[InlineData("{~@ if Wrap.M.Wrap(user) is Wrap.None ~}none{~@ else if Wrap.M.Wrap(user) is Some ~}some{~@ /if ~}")]
		public void Name_Can_Be_Left_Out(string template)
		{
			// Arrange

			// Act
			var some = Render(template, user: "a");
			var none = Render(template);

			// Assert
			Assert.Equal("some", some);
			Assert.Equal("none", none);
		}

		[Fact]
		public void Value_Has_Its_Own_Type()
		{
			// Arrange
			var template = "{~@ if posts.Select(p => p.Date).FirstOrNone() is Some x ~}{~ x:yyyy ~}{~@ else ~}none{~@ /if ~}";

			// Act
			var some = Render(template, posts: [Hello]);
			var none = Render(template);

			// Assert
			Assert.Equal("2026", some);
			Assert.Equal("none", none);
		}

		[Fact]
		public void Works_In_A_Lambda()
		{
			// Arrange
			var template = "{~@ if posts.Any(p => Wrap.M.Wrap(p.Note) is Some x && x.Length > 1) ~}yes{~@ else ~}no{~@ /if ~}";

			// Act
			var yes = Render(template, posts: [Hello with { Note = "ab" }]);
			var no = Render(template, posts: [Hello]);

			// Assert
			Assert.Equal("yes", yes);
			Assert.Equal("no", no);
		}

		[Fact]
		public void Ifs_Can_Use_The_Same_Variable_Name()
		{
			// Arrange
			var template = "{~@ if Wrap.M.Wrap(user) is Some x ~}{~ x ~}{~@ /if ~}{~@ if Wrap.M.Wrap(post.Title) is Some x ~}{~ x.Length ~}{~@ /if ~}";

			// Act
			var result = Render(template, user: "a");

			// Assert
			Assert.Equal("a9", result);
		}

		[Theory]
		[InlineData("{~@ if nope is Some x ~}{~@ /if ~}", "CS0103 nope")]
		[InlineData("{~@ if Wrap.M.Wrap(user) is Some x && x.Nope ~}{~@ /if ~}", "CS1061 Nope")]
		[InlineData("{~@ if Wrap.M.Wrap(user) is Some x && Wrap.M.Wrap(nope) is Some y ~}{~@ /if ~}", "CS0103 nope")]
		[InlineData("{~@ if post.Nope && Wrap.M.Wrap(user) is Some x ~}{~@ /if ~}", "CS1061 Nope")]
		[InlineData("{~@ if Wrap.M.Wrap(user) is Some && post.Nope ~}{~@ /if ~}", "CS1061 Nope")]
		[InlineData("<p>\r\n\t{~@ if Wrap.M.Wrap(user)\n\t\tis Some post ~}{~@ /if ~}", "CS0136 post")]
		[InlineData("{~@ if Wrap.M.Wrap(user) is Some x ~}{~ x.Nope ~}{~@ /if ~}", "CS1061 Nope")]
		public void Errors_Point_To_The_Name(string template, string expected)
		{
			// Arrange

			// Act
			var result = CompilerErrors(template);

			// Assert
			Assert.Equal([expected], result);
		}

		[Theory]
		[InlineData("{~@ if Wrap.M.Wrap(user) is Some x ~}{~@ else ~}{~ x ~}{~@ /if ~}")]
		[InlineData("{~@ if Wrap.M.Wrap(user) is not Some x ~}{~ x ~}{~@ /if ~}")]
		[InlineData("{~@ if Wrap.M.Wrap(post.Date) is Some x ~}{~@ else ~}{~ x ~}{~@ /if ~}")]
		public void Value_Cannot_Be_Used_Where_It_Is_Missing(string template)
		{
			// Arrange

			// Act
			var result = CompilerErrors(template);

			// Assert
			Assert.Equal(["CS0165 x"], result);
		}

		[Theory]
		[InlineData("{~@ if user is Some x ~}{~@ /if ~}")]
		[InlineData("{~@ if user is Some ~}{~@ /if ~}")]
		[InlineData("{~@ if Wrap.M.Wrap(user) is not Some ~}{~@ /if ~}")]
		[InlineData("{~@ if Wrap.R.Wrap(post.Title) is Some x ~}{~@ /if ~}")]
		[InlineData("{~@ if Wrap.R.Wrap(post.Title) is Ok x ~}{~@ /if ~}")]
		[InlineData("{~ Wrap.M.Wrap(user) is Some x ? x : \"none\" ~}")]
		public void Anything_Else_Is_Refused(string template)
		{
			// Arrange

			// Act
			var result = CompilerErrors(template);

			// Assert
			Assert.NotEmpty(result);
		}
	}
}
