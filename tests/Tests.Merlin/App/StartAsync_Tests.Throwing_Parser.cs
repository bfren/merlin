// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Merlin.Domain;
using Merlin.Replies;

namespace Merlin.App_Tests;

public partial class StartAsync_Tests
{
	/// <summary>
	/// A param type parser that throws is a Failure: logged with its exception and replaced with an error reply,
	/// not an exception that escapes to Kestrel, and not a non-match, so a broken parser can't quietly send requests to
	/// another route (issue #5).
	/// </summary>
	public class Throwing_Parser
	{
		private sealed class ParserException(string message) : Exception(message);

		/// <summary>
		/// A param type whose parser always throws.
		/// </summary>
		private sealed record class Throws : ISpanParsable<Throws>
		{
			public static readonly string Message =
				Rnd.Str;

			public static Throws Parse(string s, IFormatProvider? provider) =>
				throw new ParserException(Message);

			public static Throws Parse(ReadOnlySpan<char> s, IFormatProvider? provider) =>
				throw new ParserException(Message);

			public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, [MaybeNullWhen(false)] out Throws result) =>
				throw new ParserException(Message);

			public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider? provider, [MaybeNullWhen(false)] out Throws result) =>
				throw new ParserException(Message);
		}

		private static Task<TestHost> StartAsync(Action<Routes.Router>? more = null) =>
			TestHost.StartAsync(r =>
			{
				r.Types.Add<Throws>("throws");
				r.Map("/items/{id:throws}").Get(_ => Reply.Text(Rnd.Str));
				more?.Invoke(r);
			});

		[Fact]
		public async Task Writes_500_Problem_Reply()
		{
			// Arrange
			await using var host = await StartAsync();

			// Act
			var (response, body, _) = await host.SendAsync(Method.Get, $"/items/{Rnd.Str}");

			// Assert
			Assert.Equal(500, (int)response.StatusCode);
			Assert.Equal(ProblemJson, response.Content.Headers.ContentType?.MediaType);
			Assert.Equal(500, JsonElement.Parse(body).GetProperty("status").GetInt32());
		}

		[Fact]
		public async Task Does_Not_Escape_The_Adapter()
		{
			// Arrange
			await using var host = await StartAsync();

			// Act
			var (_, _, done) = await host.SendAsync(Method.Get, $"/items/{Rnd.Str}");

			// Assert
			Assert.Null(done.Exception);
		}

		[Fact]
		public async Task Reply_Has_Only_Merlin_Server_Header()
		{
			// Arrange
			await using var host = await StartAsync();

			// Act
			var (response, _, _) = await host.SendAsync(Method.Get, $"/items/{Rnd.Str}");

			// Assert
			Assert.Equal("Merlin", Assert.Single(response.Headers.Server).Product?.Name);
		}

		[Fact]
		public async Task Logs_The_Exception()
		{
			// Arrange
			await using var host = await StartAsync();

			// Act
			_ = await host.SendAsync(Method.Get, $"/items/{Rnd.Str}");

			// Assert
			var entry = Assert.Single(host.Logs, l => l.Exception is ParserException);
			var e = Assert.IsType<ParserException>(entry.Exception);
			Assert.Equal(Throws.Message, e.Message);
			Assert.Equal("An exception occurred while matching the route.", entry.Message);
		}

		[Fact]
		public async Task Reply_Does_Not_Include_Exception_Message()
		{
			// Arrange
			await using var host = await StartAsync();

			// Act
			var (_, body, _) = await host.SendAsync(Method.Get, $"/items/{Rnd.Str}");

			// Assert
			Assert.DoesNotContain(Throws.Message, body);
		}

		[Fact]
		public async Task Is_Not_Treated_As_No_Match()
		{
			// Arrange
			var fallback = Rnd.Str;
			await using var host = await StartAsync(r => r.Map("/items/{slug}").Get(_ => Reply.Text(fallback)));

			// Act
			var (response, body, _) = await host.SendAsync(Method.Get, $"/items/{Rnd.Str}");

			// Assert
			// a non-match would try the string sibling and reply 200 with the fallback
			Assert.Equal(500, (int)response.StatusCode);
			Assert.DoesNotContain(fallback, body);
		}
	}
}
