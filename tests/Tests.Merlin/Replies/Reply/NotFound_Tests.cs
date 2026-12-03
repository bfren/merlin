// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Text.Json;
using Merlin.Domain;
using Wrap.Testing;
using static Merlin.Replies.Helpers;

namespace Merlin.Replies.Reply_Tests;

public class NotFound_Tests
{
	[Fact]
	public void Returns_404()
	{
		// Arrange

		// Act
		var result = Reply.NotFound();

		// Assert
		Assert.Equal(Status.NotFound, result.AssertOk().Status);
	}

	[Fact]
	public async Task Writes_Reason_Phrase_As_Title()
	{
		// Arrange
		var reply = Reply.NotFound().AssertOk();

		// Act
		var (_, _, body) = await WriteAsync(reply);

		// Assert
		Assert.Equal("Not Found", JsonElement.Parse(body).GetProperty("title").GetString());
	}
}
