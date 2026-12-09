// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Text.Json;
using Merlin.Replies;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Merlin.App_Tests;

public partial class StartAsync_Tests
{
	/// <summary>
	/// A reply that fails after part of its body has been flushed can't be replaced, so the client must see a broken
	/// response, not a clean end with a cut-off body (#92).
	/// </summary>
	public class Cut_Off_Reply
	{
		private const int Flushed =
			100_000;

		/// <summary>
		/// A reply that writes and flushes <see cref="Flushed"/> bytes, then throws: as <c>Reply.Json</c> does when
		/// serialising a later item of a large list throws, after the serialiser has flushed its first chunks.
		/// </summary>
		private sealed record class FailsAfterFlushReply : Reply
		{
			public FailsAfterFlushReply() : base("text/plain; charset=utf-8") { }

			protected override async Task WriteBodyAsync(HttpResponse response, JsonSerializerOptions json, CancellationToken cancellationToken)
			{
				await response.Body.WriteAsync(new byte[Flushed], cancellationToken);
				await response.Body.FlushAsync(cancellationToken);
				throw new InvalidOperationException(Rnd.Str);
			}
		}

		[Fact]
		public async Task Reply_Failing_After_Flush_Aborts_Response()
		{
			// Arrange
			var ct = TestContext.Current.CancellationToken;
			await using var host = await TestHost.StartAsync(r => r.Map("/").Get(_ => new FailsAfterFlushReply()));

			// Act
			var request = host.Client.GetAsync("/", ct);

			// Assert
			_ = await Assert.ThrowsAsync<HttpRequestException>(() => request);
			var done = await host.Completed.ReadAsync(ct);
			Assert.Equal(Flushed, done.BodyBytes);
			Assert.Null(done.Exception);
		}

		[Fact]
		public async Task Reply_Failing_After_Flush_Is_Logged()
		{
			// Arrange
			var ct = TestContext.Current.CancellationToken;
			await using var host = await TestHost.StartAsync(r => r.Map("/").Get(_ => new FailsAfterFlushReply()));

			// Act
			_ = await Record.ExceptionAsync(() => host.Client.GetAsync("/", ct));
			_ = await host.Completed.ReadAsync(ct);

			// Assert
			Assert.Contains(host.Logs, l => l.Level >= LogLevel.Error && l.Exception is InvalidOperationException);
		}
	}
}
