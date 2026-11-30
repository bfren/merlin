// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Text.Json;
using Merlin.Domain;
using Microsoft.AspNetCore.Http;

namespace Merlin.Replies.Reply_Tests;

public class Headers_Tests
{
	/// <summary>
	/// A reply with any content type, as a subclass outside Merlin could make.
	/// </summary>
	private sealed record class CustomReply(string Type) : Reply(Type)
	{
		protected override Task WriteBodyAsync(HttpResponse response, JsonSerializerOptions json, CancellationToken cancellationToken) =>
			Task.CompletedTask;
	}

	[Fact]
	public void Known_Content_Type_Shares_Headers()
	{
		// Arrange

		// Act
		var text = (new TextReply(Rnd.Str).Headers, new TextReply(Rnd.Str).Headers);
		var html = (new HtmlReply(Rnd.Str).Headers, new HtmlReply(Rnd.Str).Headers);
		var json = (new JsonReply<int>(Rnd.Int).Headers, new JsonReply<int>(Rnd.Int).Headers);

		// Assert
		Assert.Same(text.Item1, text.Item2);
		Assert.Same(html.Item1, html.Item2);
		Assert.Same(json.Item1, json.Item2);
	}

	[Fact]
	public void Other_Content_Type_Has_Default_Headers()
	{
		// Arrange
		var type = Rnd.Str;

		// Act
		var result = new CustomReply(type).Headers;

		// Assert
		Assert.Equal(3, result.Count);
		Assert.Equal(type, result["Content-Type"]);
		Assert.Equal("Merlin", result["Server"]);
		Assert.Equal("GNU Terry Pratchett", result["X-Clacks-Overhead"]);
	}

	[Fact]
	public void Other_Content_Type_Is_Not_Cached()
	{
		// Arrange
		var type = Rnd.Str;

		// Act
		var first = new CustomReply(type).Headers;
		var second = new CustomReply(type).Headers;

		// Assert
		Assert.NotSame(first, second);
	}

	[Fact]
	public void Has_Default_Headers()
	{
		// Arrange

		// Act
		var result = new TextReply(Rnd.Str).Headers;

		// Assert
		Assert.Equal(3, result.Count);
		Assert.Equal("text/plain; charset=utf-8", result["Content-Type"]);
		Assert.Equal("Merlin", result["Server"]);
		Assert.Equal("GNU Terry Pratchett", result["X-Clacks-Overhead"]);
	}

	[Fact]
	public void Content_Type_Depends_On_Reply()
	{
		// Arrange

		// Act
		var result = new JsonReply<TestDto>(new(Rnd.Int, Rnd.Str)).Headers;

		// Assert
		Assert.Equal("application/json", result["Content-Type"]);
	}

	[Fact]
	public void With_Does_Not_Change_Original_Headers()
	{
		// Arrange
		var original = new TextReply(Rnd.Str);
		var name = Rnd.Str;

		// Act
		var copy = original with { Headers = original.Headers.SetItem(name, Rnd.Str).SetItem("Server", Rnd.Str) };

		// Assert
		Assert.False(original.Headers.ContainsKey(name));
		Assert.Equal("Merlin", original.Headers["Server"]);
		Assert.True(copy.Headers.ContainsKey(name));
	}

	[Fact]
	public void With_Status_Keeps_Headers()
	{
		// Arrange
		var original = new TextReply(Rnd.Str);

		// Act
		var copy = original with { Status = Status.Created };

		// Assert
		Assert.Equal(original.Headers, copy.Headers);
		Assert.Equal(Status.Ok, original.Status);
	}
}
