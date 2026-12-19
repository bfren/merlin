// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Text.Json;
using Merlin.Domain;

namespace Merlin.App_Tests;

public partial class StartAsync_Tests
{
	/// <summary>
	/// A handler that throws is a Failure: the adapter logs it with its exception and replaces it with an error reply,
	/// rather than letting the exception escape to Kestrel, which sends an empty 500 without Merlin's headers or
	/// logging. Handlers shouldn't throw, but a bug or a type that fails to load can make them (issue #5).
	/// </summary>
	public class Throwing_Handler
	{
		private sealed class HandlerException(string message) : Exception(message);

		public const string Sync = nameof(Sync);

		public const string AsyncBeforeAwait = nameof(AsyncBeforeAwait);

		public const string AsyncAfterAwait = nameof(AsyncAfterAwait);

		public static TheoryData<string> Kinds =>
			[Sync, AsyncBeforeAwait, AsyncAfterAwait];

		/// <summary>
		/// Start an app whose only route has a handler of the given kind that throws <paramref name="message"/>.
		/// </summary>
		private static Task<TestHost> StartAsync(string kind, string message)
		{
			Handler sync = _ => throw new HandlerException(message);
			HandlerAsync before = _ => throw new HandlerException(message);
			HandlerAsync after = async _ =>
			{
				await Task.Yield();
				throw new HandlerException(message);
			};

			return TestHost.StartAsync(r => _ = kind switch
			{
				Sync => r.Map("/").Get(sync),
				AsyncBeforeAwait => r.Map("/").Get(before),
				_ => r.Map("/").Get(after)
			});
		}

		[Theory]
		[MemberData(nameof(Kinds))]
		public async Task Writes_500_Problem_Reply(string kind)
		{
			// Arrange
			await using var host = await StartAsync(kind, Rnd.Str);

			// Act
			var (response, body, _) = await host.SendAsync(Method.Get, "/");

			// Assert
			Assert.Equal(500, (int)response.StatusCode);
			Assert.Equal(ProblemJson, response.Content.Headers.ContentType?.MediaType);
			Assert.Equal(500, JsonElement.Parse(body).GetProperty("status").GetInt32());
		}

		[Theory]
		[MemberData(nameof(Kinds))]
		public async Task Does_Not_Escape_The_Adapter(string kind)
		{
			// Arrange
			await using var host = await StartAsync(kind, Rnd.Str);

			// Act
			var (_, _, done) = await host.SendAsync(Method.Get, "/");

			// Assert
			Assert.Null(done.Exception);
		}

		[Theory]
		[MemberData(nameof(Kinds))]
		public async Task Reply_Has_Only_Merlin_Server_Header(string kind)
		{
			// Arrange
			await using var host = await StartAsync(kind, Rnd.Str);

			// Act
			var (response, _, _) = await host.SendAsync(Method.Get, "/");

			// Assert
			Assert.Equal("Merlin", Assert.Single(response.Headers.Server).Product?.Name);
		}

		[Theory]
		[MemberData(nameof(Kinds))]
		public async Task Logs_The_Exception(string kind)
		{
			// Arrange
			var message = Rnd.Str;
			await using var host = await StartAsync(kind, message);

			// Act
			_ = await host.SendAsync(Method.Get, "/");

			// Assert
			var entry = Assert.Single(host.Logs, l => l.Exception is HandlerException);
			var e = Assert.IsType<HandlerException>(entry.Exception);
			Assert.Equal(message, e.Message);
			Assert.Equal("An exception occurred while handling the request.", entry.Message);
		}

		[Theory]
		[MemberData(nameof(Kinds))]
		public async Task Reply_Does_Not_Include_Exception_Message(string kind)
		{
			// Arrange
			var message = Rnd.Str;
			await using var host = await StartAsync(kind, message);

			// Act
			var (_, body, _) = await host.SendAsync(Method.Get, "/");

			// Assert
			Assert.DoesNotContain(message, body);
		}
	}
}
