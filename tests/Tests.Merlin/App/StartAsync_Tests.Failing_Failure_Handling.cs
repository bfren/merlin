// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Text.Json;
using Merlin.Domain;
using Merlin.Replies;
using Microsoft.Extensions.Logging;
using Wrap;

namespace Merlin.App_Tests;

public partial class StartAsync_Tests
{
	/// <summary>
	/// Nothing thrown while handling a failed request escapes the adapter: logging it and building its error reply
	/// can't stop the client getting Merlin's error reply (issue #76).
	/// </summary>
	public class Failing_Failure_Handling
	{
		private const string ProblemJson = "application/problem+json";

		/// <summary>
		/// A logger provider whose loggers throw for warnings and above, so startup (logged as information) still works
		/// and every failure's log entry throws.
		/// </summary>
		private sealed class ThrowingLoggerProvider : ILoggerProvider
		{
			public ILogger CreateLogger(string categoryName) =>
				new ThrowingLogger();

			public void Dispose() { }

			private sealed class ThrowingLogger : ILogger
			{
				public IDisposable? BeginScope<TState>(TState state) where TState : notnull =>
					null;

				public bool IsEnabled(LogLevel logLevel) =>
					true;

				public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
				{
					if (logLevel >= LogLevel.Warning)
					{
						throw new InvalidOperationException("The logger is broken.");
					}
				}
			}
		}

		/// <summary>
		/// A failure arg whose <see cref="object.ToString"/> throws, which breaks both logging the failure and filling
		/// its message into a problem's detail.
		/// </summary>
		private sealed class ThrowingToString
		{
			public override string ToString() =>
				throw new InvalidOperationException("ToString is broken.");
		}

		private static async Task AssertErrorReply(TestHost host, int status)
		{
			// Act
			var (response, body, done) = await host.SendAsync(Method.Get, "/");

			// Assert
			Assert.Null(done.Exception);
			Assert.Equal(status, (int)response.StatusCode);
			Assert.Equal(ProblemJson, response.Content.Headers.ContentType?.MediaType);
			Assert.Equal(status, JsonElement.Parse(body).GetProperty("status").GetInt32());
			Assert.Equal("Merlin", response.Headers.Server.ToString());
		}

		[Fact]
		public async Task Throwing_Logger_Still_Writes_Error_Reply()
		{
			// Arrange
			await using var host = await TestHost.StartAsync(
				r => r.Map("/").Get(_ => R.Fail(Rnd.Str)),
				setup: a => a.Builder.Logging.AddProvider(new ThrowingLoggerProvider())
			);

			// Act & Assert
			await AssertErrorReply(host, 500);
		}

		[Fact]
		public async Task Throwing_Logger_Still_Writes_Client_Error_Reply()
		{
			// Arrange
			await using var host = await TestHost.StartAsync(
				r => r.Map("/").Get(_ => R.Fail(Rnd.Str).WithKind(FailureKind.Invalid)),
				setup: a => a.Builder.Logging.AddProvider(new ThrowingLoggerProvider())
			);

			// Act & Assert
			await AssertErrorReply(host, 400);
		}

		[Fact]
		public async Task Arg_With_Throwing_ToString_Still_Writes_Error_Reply()
		{
			// Arrange
			await using var host = await TestHost.StartAsync(
				r => r.Map("/").Get(_ => R.Fail("Value {Thing} is broken.", new ThrowingToString()))
			);

			// Act & Assert
			await AssertErrorReply(host, 500);
		}

		[Fact]
		public async Task Arg_With_Throwing_ToString_Still_Writes_Client_Error_Reply()
		{
			// Arrange
			await using var host = await TestHost.StartAsync(
				r => r.Map("/").Get(_ => R.Fail("Value {Thing} is broken.", new ThrowingToString()).WithKind(FailureKind.Invalid))
			);

			// Act & Assert
			await AssertErrorReply(host, 400);
		}

		[Fact]
		public async Task Arg_With_Throwing_ToString_Writes_Client_Error_Reply_With_Logging_Off()
		{
			// Arrange
			await using var host = await TestHost.StartAsync(
				r => r.Map("/").Get(_ => R.Fail("Value {Thing} is broken.", new ThrowingToString()).WithKind(FailureKind.Invalid)),
				setup: a => a.Builder.Logging.ClearProviders()
			);

			// Act & Assert
			await AssertErrorReply(host, 400);
		}

		[Fact]
		public async Task Null_Args_Writes_Client_Error_Reply()
		{
			// Arrange
			await using var host = await TestHost.StartAsync(
				r => r.Map("/").Get(_ => R.Fail("Value {Thing} is broken.", (object[])null!).WithKind(FailureKind.Invalid))
			);

			// Act & Assert
			await AssertErrorReply(host, 400);
		}

		[Fact]
		public async Task Default_Result_Writes_Error_Reply()
		{
			// Arrange
			await using var host = await TestHost.StartAsync(r => r.Map("/").Get(_ => default(Result<Reply>)));

			// Act & Assert
			await AssertErrorReply(host, 500);
		}

		[Fact]
		public async Task Ok_Holding_Null_Reply_Writes_Error_Reply()
		{
			// Arrange
			await using var host = await TestHost.StartAsync(r => r.Map("/").Get(_ => (Result<Reply>)(Reply)null!));

			// Act & Assert
			await AssertErrorReply(host, 500);
		}

		[Fact]
		public async Task Async_Handler_Returning_Null_Task_Writes_Error_Reply()
		{
			// Arrange
			HandlerAsync handler = _ => null!;
			await using var host = await TestHost.StartAsync(r => r.Map("/").Get(handler));

			// Act & Assert
			await AssertErrorReply(host, 500);
		}

		[Fact]
		public async Task Unwritable_Seekable_Body_Does_Not_Escape()
		{
			// Arrange
			// a body some middleware has replaced with one that can seek but not be written or resized
			await using var host = await TestHost.StartAsync(
				r => r.Map("/").Get(_ => R.Fail(Rnd.Str)),
				services: TestHost.BeforeMerlin(ctx => ctx.Response.Body = new MemoryStream([], writable: false))
			);

			// Act
			var (_, _, done) = await host.SendAsync(Method.Get, "/");

			// Assert
			Assert.Null(done.Exception);
		}
	}
}
