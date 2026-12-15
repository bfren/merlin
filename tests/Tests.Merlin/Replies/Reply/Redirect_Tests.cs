// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Domain;
using Wrap.Testing;
using static Merlin.Replies.Helpers;

namespace Merlin.Replies.Reply_Tests;

public class Redirect_Tests
{
	public class Codes
	{
		[Fact]
		public async Task Defaults_To_302_Found()
		{
			// Arrange
			var location = $"/{Rnd.Str}";

			// Act
			var (result, response, _) = await WriteAsync(Reply.Redirect(location).AssertOk());

			// Assert
			result.AssertOk();
			Assert.Equal(Status.Found.Value, response.StatusCode);
		}

		[Theory]
		[InlineData(301)]
		[InlineData(302)]
		[InlineData(303)]
		[InlineData(307)]
		[InlineData(308)]
		public async Task Writes_Redirect_Status_Given(int code)
		{
			// Arrange
			var location = $"/{Rnd.Str}";

			// Act
			var (result, response, _) = await WriteAsync(Reply.Redirect(location, Status.Wrap(code)).AssertOk());

			// Assert
			result.AssertOk();
			Assert.Equal(code, response.StatusCode);
		}

		[Theory]
		[InlineData(200)]
		[InlineData(300)] // Multiple Choices: no single Location to follow
		[InlineData(304)] // Not Modified: a cache response, not a redirect
		[InlineData(305)]
		[InlineData(306)]
		[InlineData(404)]
		[InlineData(500)]
		public void Other_Status_Returns_Unexpected_Failure(int code)
		{
			// Arrange
			var location = $"/{Rnd.Str}";

			// Act
			var result = Reply.Redirect(location, Status.Wrap(code));

			// Assert
			var failure = result.AssertFailure();
			Assert.Equal(HttpKind.InternalServerError, failure.Kind);
		}
	}

	public class Location
	{
		[Theory]
		[InlineData("/posts/1")]
		[InlineData("posts/1?page=2")]
		[InlineData("../up")]
		[InlineData("https://example.test/a/b?c=d#e")]
		public async Task Writes_Location_Header_As_Given(string location)
		{
			// Arrange

			// Act
			var (result, response, _) = await WriteAsync(Reply.Redirect(location).AssertOk());

			// Assert
			result.AssertOk();
			Assert.Equal(location, response.Headers.Location.ToString());
		}

		[Theory]
		[InlineData("")]
		[InlineData(" ")]
		[InlineData("\t")]
		public void Empty_Or_Whitespace_Returns_Unexpected_Failure(string location)
		{
			// Arrange

			// Act
			var result = Reply.Redirect(location);

			// Assert
			var failure = result.AssertFailure();
			Assert.Equal(HttpKind.InternalServerError, failure.Kind);
		}

		[Theory]
		[InlineData("/a\r\nSet-Cookie: x=y")]
		[InlineData("/a\nSet-Cookie: x=y")]
		[InlineData("/a\rb")]
		public void Line_Break_Returns_Unexpected_Failure(string location)
		{
			// Arrange

			// Act
			var result = Reply.Redirect(location);

			// Assert
			var failure = result.AssertFailure();
			Assert.Equal(HttpKind.InternalServerError, failure.Kind);
		}

		[Theory]
		[InlineData("/café")] // Kestrel refuses non-ASCII header values when the reply is written, so this would be a 500
		[InlineData("/a\tb")]
		[InlineData("/a\0b")]
		[InlineData("/a\u007Fb")]
		public void Non_Ascii_Or_Control_Character_Returns_Unexpected_Failure(string location)
		{
			// Arrange

			// Act
			var result = Reply.Redirect(location);

			// Assert
			var failure = result.AssertFailure();
			Assert.Equal(HttpKind.InternalServerError, failure.Kind);
		}

		[Theory]
		[InlineData("http://")]
		[InlineData("http://[::1")]
		[InlineData("https://exa mple.test/")]
		public void Invalid_Uri_Returns_Unexpected_Failure(string location)
		{
			// Arrange

			// Act
			var result = Reply.Redirect(location);

			// Assert
			var failure = result.AssertFailure();
			Assert.Equal(HttpKind.InternalServerError, failure.Kind);
		}
	}

	public class Body
	{
		[Fact]
		public async Task Writes_No_Body_And_No_Content_Type()
		{
			// Arrange
			var location = $"/{Rnd.Str}";

			// Act
			var (result, response, body) = await WriteAsync(Reply.Redirect(location).AssertOk());

			// Assert
			result.AssertOk();
			Assert.Empty(body);
			Assert.Null(response.ContentType);
		}

		[Fact]
		public async Task Keeps_Default_Headers()
		{
			// Arrange
			var location = $"/{Rnd.Str}";

			// Act
			var (_, response, _) = await WriteAsync(Reply.Redirect(location).AssertOk());

			// Assert
			Assert.Equal("Merlin", response.Headers.Server.ToString());
		}
	}
}
