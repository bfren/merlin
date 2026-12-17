// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Replies;
using Wrap.Testing;

namespace Merlin.Plume.Extensions.ReplyExtensions_Tests;

public partial class Html_Tests
{
	[Fact]
	public void Interpolated_String_Encodes_Values()
	{
		// Arrange
		var value = "<script>";

		// Act
		var result = Reply.Html($"<p>{value}</p>");

		// Assert
		var reply = Assert.IsType<HtmlReply>(result.AssertOk());
		Assert.Equal("<p>&lt;script&gt;</p>", reply.Content);
	}

	[Fact]
	public void Html_Is_Written_As_It_Is()
	{
		// Arrange
		var html = H.Of($"<p>{"<"}</p>");

		// Act
		var result = Reply.Html(html);

		// Assert
		var reply = Assert.IsType<HtmlReply>(result.AssertOk());
		Assert.Equal("<p>&lt;</p>", reply.Content);
	}
}
