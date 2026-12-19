// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Text.Json;
using Merlin.Domain;
using Merlin.Replies;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Wrap;

namespace Merlin.App_Tests;

public partial class StartAsync_Tests
{
	/// <summary>
	/// Only a cancelled <see cref="HttpContext.RequestAborted"/> means the client has gone. A <c>Cancelled</c> failure
	/// on a live request, such as a handler's own deadline, is a failure like any other: treating it as a client that
	/// has gone sent an empty 200 (issue #91). The adapter checks again after each write, because a write with a
	/// cancelled token returns a failure that would be logged as an error (issue #76).
	/// </summary>
	public class Cancellation
	{
		[Fact]
		public async Task Cancelled_Kind_On_Live_Request_Is_Logged_And_Writes_Error_Reply()
		{
			// Arrange
			var message = Rnd.Str;
			await using var host = await TestHost.StartAsync(r => r.Map("/").Get(_ => R.Fail(message).WithKind(FailureKind.Cancelled)));

			// Act
			var (response, _, done) = await host.SendAsync(Method.Get, "/");

			// Assert
			Assert.Equal(StatusCodes.Status500InternalServerError, (int)response.StatusCode);
			Assert.Contains(host.Logs, l => l.Message == message);
			Assert.Null(done.Exception);
		}

		[Fact]
		public async Task Handler_Deadline_On_Live_Request_Is_Logged_And_Writes_Error_Reply()
		{
			// Arrange
			await using var host = await TestHost.StartAsync(r => r.Map("/").Get(async _ =>
			{
				using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(10));
				var result = await R.TryAsync(async () =>
				{
					await Task.Delay(Timeout.Infinite, cts.Token);
					return Rnd.Str;
				});
				return result is Failure f ? f : Reply.Text(Rnd.Str);
			}));

			// Act
			var (response, _, done) = await host.SendAsync(Method.Get, "/");

			// Assert
			Assert.Equal(StatusCodes.Status500InternalServerError, (int)response.StatusCode);
			Assert.Contains(host.Logs, l => l.Exception is OperationCanceledException);
			Assert.Null(done.Exception);
		}

		[Fact]
		public async Task Aborted_Request_Is_Not_Logged_As_Error()
		{
			// Arrange
			var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
			await using var host = await TestHost.StartAsync(r => r.Map("/").Get(async req =>
			{
				entered.SetResult();
				try
				{
					await Task.Delay(Timeout.Infinite, req.Cancellation);
				}
				catch (OperationCanceledException e)
				{
					return R.Fail(e);
				}

				return Reply.Text(Rnd.Str);
			}));
			using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
			var send = host.Client.GetAsync("/", cts.Token);
			// if the handler never runs, the request completes on its own and the asserts fail rather than hang
			_ = await Task.WhenAny(entered.Task, send);

			// Act
			await cts.CancelAsync();
			_ = await Record.ExceptionAsync(() => send);
			var done = await host.Completed.ReadAsync(TestContext.Current.CancellationToken);

			// Assert
			Assert.True(done.Aborted);
			Assert.DoesNotContain(host.Logs, l => l.Level >= LogLevel.Error);
			Assert.Equal(0, done.BodyBytes);
			Assert.Null(done.Exception);
		}

		[Fact]
		public async Task Aborted_Request_With_Thrown_Cancellation_Is_Not_Logged_As_Error()
		{
			// Arrange
			var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
			await using var host = await TestHost.StartAsync(r => r.Map("/").Get(async req =>
			{
				entered.SetResult();
				// the OperationCanceledException is not caught, so it reaches the adapter
				await Task.Delay(Timeout.Infinite, req.Cancellation);
				return Reply.Text(Rnd.Str);
			}));
			using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
			var send = host.Client.GetAsync("/", cts.Token);
			// if the handler never runs, the request completes on its own and the asserts fail rather than hang
			_ = await Task.WhenAny(entered.Task, send);

			// Act
			await cts.CancelAsync();
			_ = await Record.ExceptionAsync(() => send);
			var done = await host.Completed.ReadAsync(TestContext.Current.CancellationToken);

			// Assert
			Assert.True(done.Aborted);
			Assert.DoesNotContain(host.Logs, l => l.Level >= LogLevel.Error);
			Assert.Equal(0, done.BodyBytes);
			Assert.Null(done.Exception);
		}

		/// <summary>
		/// A reply whose body waits until the client has gone, then writes, as a slow body would.
		/// </summary>
		private sealed record class WaitForAbortReply : Reply
		{
			public WaitForAbortReply(TaskCompletionSource entered) : base("text/plain; charset=utf-8") =>
				Entered = entered;

			public TaskCompletionSource Entered { get; }

			protected override async Task WriteBodyAsync(HttpResponse response, JsonSerializerOptions json, CancellationToken cancellationToken)
			{
				Entered.SetResult();
				try
				{
					await Task.Delay(Timeout.Infinite, cancellationToken);
				}
				catch (OperationCanceledException)
				{
					// the client has gone: write anyway
				}

				await WriteTextAsync(response, Rnd.Str, cancellationToken);
			}
		}

		[Fact]
		public async Task Aborted_While_Writing_Reply_Is_Not_Logged_As_Error()
		{
			// Arrange
			var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
			await using var host = await TestHost.StartAsync(r => r.Map("/").Get(_ => new WaitForAbortReply(entered)));
			using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
			var send = host.Client.GetAsync("/", cts.Token);
			// if the reply is never written, the request completes on its own and the asserts fail rather than hang
			_ = await Task.WhenAny(entered.Task, send);

			// Act
			await cts.CancelAsync();
			_ = await Record.ExceptionAsync(() => send);
			var done = await host.Completed.ReadAsync(TestContext.Current.CancellationToken);

			// Assert
			Assert.True(done.Aborted);
			Assert.DoesNotContain(host.Logs, l => l.Level >= LogLevel.Error);
			Assert.Null(done.Exception);
		}

		/// <summary>
		/// Holds the request's cancellation token, so a logger can wait for the client to go.
		/// </summary>
		private sealed class RequestToken
		{
			public CancellationToken Value { get; set; }
		}

		/// <summary>
		/// A logger provider that blocks on the first warning (the handler's failure) until the request is aborted,
		/// so the error reply is written after the client has gone.
		/// </summary>
		private sealed class WaitForAbortLoggerProvider(TaskCompletionSource entered, RequestToken token) : ILoggerProvider
		{
			private int waited;

			public ILogger CreateLogger(string categoryName) =>
				new WaitForAbortLogger(this);

			public void Dispose() { }

			private void Wait()
			{
				if (Interlocked.Exchange(ref waited, 1) == 0)
				{
					entered.SetResult();
					_ = token.Value.WaitHandle.WaitOne(TimeSpan.FromSeconds(10));
				}
			}

			private sealed class WaitForAbortLogger(WaitForAbortLoggerProvider provider) : ILogger
			{
				public IDisposable? BeginScope<TState>(TState state) where TState : notnull =>
					null;

				public bool IsEnabled(LogLevel logLevel) =>
					true;

				public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
				{
					if (logLevel == LogLevel.Warning)
					{
						provider.Wait();
					}
				}
			}
		}

		[Fact]
		public async Task Aborted_While_Writing_Error_Reply_Is_Not_Logged_As_Error()
		{
			// Arrange
			var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
			var token = new RequestToken();
			await using var host = await TestHost.StartAsync(
				r => r.Map("/").Get(req =>
				{
					token.Value = req.Cancellation;
					return R.Fail(Rnd.Str);
				}),
				setup: a => a.Builder.Logging.AddProvider(new WaitForAbortLoggerProvider(entered, token))
			);
			using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
			var send = host.Client.GetAsync("/", cts.Token);
			// if the failure is never logged, the request completes on its own and the asserts fail rather than hang
			_ = await Task.WhenAny(entered.Task, send);

			// Act
			await cts.CancelAsync();
			_ = await Record.ExceptionAsync(() => send);
			var done = await host.Completed.ReadAsync(TestContext.Current.CancellationToken);

			// Assert
			Assert.True(done.Aborted);
			Assert.DoesNotContain(host.Logs, l => l.Level >= LogLevel.Error);
			Assert.Null(done.Exception);
		}

		/// <summary>
		/// A reply whose body is cancelled by something other than the client going (e.g. its own timeout), which
		/// <see cref="Reply.WriteAsync"/> turns into a <see cref="FailureKind.Cancelled"/> failure.
		/// </summary>
		private sealed record class CancelledBodyReply : Reply
		{
			public CancelledBodyReply() : base("text/plain; charset=utf-8") { }

			protected override Task WriteBodyAsync(HttpResponse response, JsonSerializerOptions json, CancellationToken cancellationToken) =>
				throw new OperationCanceledException();
		}

		[Fact]
		public async Task Cancelled_Write_On_Live_Request_Is_Logged_And_Writes_Error_Reply()
		{
			// Arrange
			await using var host = await TestHost.StartAsync(r => r.Map("/").Get(_ => new CancelledBodyReply()));

			// Act
			var (response, _, done) = await host.SendAsync(Method.Get, "/");

			// Assert
			Assert.False(done.Aborted);
			Assert.Equal(StatusCodes.Status500InternalServerError, (int)response.StatusCode);
			Assert.Contains(host.Logs, l => l.Exception is OperationCanceledException);
			Assert.Null(done.Exception);
		}
	}
}
