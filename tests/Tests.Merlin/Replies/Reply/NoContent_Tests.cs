// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Domain;
using Wrap.Testing;
using static Merlin.Replies.Helpers;

namespace Merlin.Replies.Reply_Tests;

public class NoContent_Tests
{
	[Fact]
	public async Task Writes_204()
	{
		// Arrange
		var reply = Reply.NoContent().AssertOk();

		// Act
		var (result, response, _) = await WriteAsync(reply);

		// Assert
		result.AssertOk();
		Assert.Equal(Status.NoContent.Value, response.StatusCode);
	}

	[Fact]
	public async Task Has_No_Body_Or_Content_Type()
	{
		// Arrange
		var reply = Reply.NoContent().AssertOk();

		// Act
		var (_, response, body) = await WriteAsync(reply);

		// Assert
		Assert.Empty(body);
		Assert.False(response.Headers.ContainsKey("Content-Type"));
	}
}
