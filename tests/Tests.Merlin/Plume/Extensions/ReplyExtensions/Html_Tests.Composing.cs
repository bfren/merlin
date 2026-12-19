// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Replies;
using Wrap;
using Wrap.Extensions;
using Wrap.Linq;
using Wrap.Testing;

namespace Merlin.Plume.Extensions.ReplyExtensions_Tests;

public partial class Html_Tests
{
	/// <summary>
	/// The ways a handler gets from its values, through a template, to a reply. A template returns <see cref="Html"/>,
	/// not a <c>Result</c> or a reply, so that partials and layouts compose as plain values: <c>let</c> and <c>Map</c>
	/// turn anything it throws into a failure, and an expected failure belongs in the handler, before it (issue #64).
	/// </summary>
	public class Composing
	{
		private static Html View(string name) =>
			H.Of($"<p>{name}</p>");

		private static Html Throws(string name) =>
			throw new InvalidOperationException(name);

		private static void AssertContent(string expected, Result<Reply> actual) =>
			Assert.Equal(expected, Assert.IsType<HtmlReply>(actual.AssertOk()).Content);

		[Fact]
		public void Let_Uses_A_Template_In_A_Query()
		{
			// Arrange
			var first = R.Wrap("<a>");
			var second = R.Wrap("b");

			// Act
			var result = from x in first
						 from y in second
						 let view = View(x + y)
						 from reply in Reply.Html(view)
						 select reply;

			// Assert
			AssertContent("<p>&lt;a&gt;b</p>", result);
		}

		[Fact]
		public void Let_Catches_A_Template_That_Throws()
		{
			// Arrange
			var message = Rnd.Str;

			// Act
			var result = from x in R.Wrap(message)
						 let view = Throws(x)
						 from reply in Reply.Html(view)
						 select reply;

			// Assert
			Assert.Equal(message, Assert.IsType<InvalidOperationException>(result.AssertFailure().Exception).Message);
		}

		[Fact]
		public void Template_And_Reply_Are_Steps_In_A_Chain()
		{
			// Arrange
			var name = R.Wrap("<a>");

			// Act
			var result = name.Map(View).Bind(Reply.Html);

			// Assert
			AssertContent("<p>&lt;a&gt;</p>", result);
		}

		[Fact]
		public void Chain_Catches_A_Template_That_Throws()
		{
			// Arrange
			var message = Rnd.Str;

			// Act
			var result = R.Wrap(message).Map(Throws).Bind(Reply.Html);

			// Assert
			Assert.Equal(message, Assert.IsType<InvalidOperationException>(result.AssertFailure().Exception).Message);
		}
	}
}
