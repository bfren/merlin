// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Wrap;
using Wrap.Testing;

namespace Merlin.Replies.Reply_Tests;

public partial class WriteAsync_Tests
{
	/// <summary>
	/// <see cref="Reply.WriteAsync"/> isn't <c>async</c>: a body that is written at once returns one shared task, so a
	/// request with a small body allocates nothing here. Anything thrown is a failure, by the headers too, so that the
	/// adapter logs it and writes an error reply (issue #4).
	/// </summary>
	public class Paths
	{
		/// <summary>
		/// A reply whose body write is the given task, and whose headers can be made to throw.
		/// </summary>
		private sealed record class TestReply(Func<Task> Body, bool ThrowFromSetHeaders = false) : Reply("text/plain")
		{
			protected override void SetHeaders(HttpResponse response)
			{
				if (ThrowFromSetHeaders)
				{
					throw new InvalidOperationException();
				}

				base.SetHeaders(response);
			}

			protected override Task WriteBodyAsync(HttpResponse response, JsonSerializerOptions json, CancellationToken cancellationToken) =>
				Body();
		}

		private static Task<Result<bool>> Write(Reply reply) =>
			reply.WriteAsync(new DefaultHttpContext().Response, Helpers.Json, TestContext.Current.CancellationToken);

		[Fact]
		public async Task Body_Completed_Synchronously_Returns_Shared_Task()
		{
			// Arrange
			var reply = new TestReply(() => Task.CompletedTask);

			// Act
			var first = Write(reply);
			var second = Write(reply);

			// Assert
			Assert.Same(first, second);
			(await first).AssertTrue();
		}

		[Fact]
		public async Task Body_Completed_Later_Returns_True()
		{
			// Arrange
			var tcs = new TaskCompletionSource();
			var reply = new TestReply(() => tcs.Task);

			// Act
			var task = Write(reply);
			var wasPending = !task.IsCompleted;
			tcs.SetResult();
			var result = await task;

			// Assert
			Assert.True(wasPending);
			result.AssertTrue();
		}

		[Fact]
		public async Task Body_Failed_Later_Returns_Failure()
		{
			// Arrange
			var tcs = new TaskCompletionSource();
			var reply = new TestReply(() => tcs.Task);

			// Act
			var task = Write(reply);
			tcs.SetException(new IOException());
			var result = await task;

			// Assert
			result.AssertFailure();
		}

		[Fact]
		public async Task Body_Failed_Synchronously_Returns_Failure()
		{
			// Arrange
			var reply = new TestReply(() => Task.FromException(new IOException()));

			// Act
			var result = await Write(reply);

			// Assert
			result.AssertFailure();
		}

		[Fact]
		public async Task WriteBodyAsync_Throws_Before_Returning_Task_Returns_Failure()
		{
			// Arrange
			var reply = new TestReply(() => throw new IOException());

			// Act
			var result = await Write(reply);

			// Assert
			result.AssertFailure();
		}

		[Fact]
		public async Task SetHeaders_Throws_Returns_Failure()
		{
			// Arrange
			var bodyCalled = false;
			var reply = new TestReply(() => { bodyCalled = true; return Task.CompletedTask; }, ThrowFromSetHeaders: true);

			// Act
			var result = await Write(reply);

			// Assert
			result.AssertFailure();
			Assert.False(bodyCalled);
		}
	}
}
