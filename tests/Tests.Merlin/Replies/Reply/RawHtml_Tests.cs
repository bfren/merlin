// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Domain;
using Wrap.Testing;
using static Merlin.Replies.Helpers;

namespace Merlin.Replies.Reply_Tests;

public class RawHtml_Tests
{
	[Fact]
	public void Returns_HtmlReply_With_Content()
	{
		// Arrange
		var content = Rnd.Str;

		// Act
		var result = Reply.RawHtml(content);

		// Assert
		var reply = Assert.IsType<HtmlReply>(result.AssertOk());
		Assert.Equal(content, reply.Content);
		Assert.Equal(Status.Ok, reply.Status);
	}

	[Fact]
	public async Task Writes_Content_As_Html()
	{
		// Arrange
		var content = $"<p>{Rnd.Str}</p>";

		// Act
		var (result, response, body) = await WriteAsync(Reply.RawHtml(content).AssertOk());

		// Assert
		result.AssertOk();
		Assert.Equal("text/html; charset=utf-8", response.ContentType);
		Assert.Equal(content, body);
	}
}
