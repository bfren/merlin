// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.App_Tests;
using Merlin.Domain;
using Merlin.Replies;
using Wrap;

namespace Merlin.Extensions.HookExtensions_Tests;

public partial class ErrorPages_Tests
{
	private sealed class TestException(string message) : Exception(message);

	public class Handler_Errors
	{
		[Theory]
		[InlineData(Browser)]
		[InlineData("application/json")]
		public async Task Failure_Is_Logged_Once(string accept)
		{
			// Arrange
			var message = Rnd.Str;
			await using var host = await StartAsync(r => r.Map("/").Get(_ => R.Fail(message)));

			// Act
			_ = await SendAsync(host, accept);

			// Assert
			_ = Assert.Single(host.Logs, l => l.Message == message);
		}

		[Fact]
		public async Task Exception_Gets_Page_And_Is_Logged_Once()
		{
			// Arrange
			var message = Rnd.Str;
			await using var host = await StartAsync(r => r.Map("/").Get(Result<Reply> (_) => throw new TestException(message)));

			// Act
			var (response, body, _) = await SendAsync(host, Browser);

			// Assert
			Assert.Equal(500, (int)response.StatusCode);
			Assert.Equal("page 500 Internal Server Error", body);
			_ = Assert.Single(host.Logs, l => l.Exception is TestException e && e.Message == message);
		}

		[Fact]
		public async Task Gone_Client_Is_Not_Logged_And_Page_Is_Not_Made()
		{
			// Arrange
			var message = Rnd.Str;
			var pages = 0;
			await using var host = await TestHost.StartAsync(
				r =>
				{
					r.Use(Hook.ErrorPages(p =>
					{
						pages++;
						return Page(p);
					}));
					r.Map("/").Get(_ => R.Fail(message));
				},
				TestHost.BeforeMerlin(ctx => ctx.RequestAborted = new(canceled: true))
			);

			// Act
			_ = await SendAsync(host, Browser);

			// Assert
			Assert.Equal(0, pages);
			Assert.DoesNotContain(host.Logs, l => l.Message == message);
		}
	}

	/// <summary>
	/// A page that can't be made must not hide the original error.
	/// </summary>
	public class Page_Errors
	{
		[Fact]
		public async Task Failure_Is_Logged_And_Original_Problem_Is_Written()
		{
			// Arrange
			var message = Rnd.Str;
			await using var host = await StartAsync(r => r.Map("/").Get(_ => Reply.NotFound()), _ => R.Fail(message));

			// Act
			var (response, body, _) = await SendAsync(host, Browser);

			// Assert
			Assert.Equal(404, (int)response.StatusCode);
			Assert.Equal(ProblemJson, response.Content.Headers.ContentType?.MediaType);
			Assert.Equal(404, Problem.Read(body).Unwrap().Status);
			_ = Assert.Single(host.Logs, l => l.Message == message);
		}

		[Fact]
		public async Task Exception_Is_Logged_And_Original_Problem_Is_Written()
		{
			// Arrange
			var message = Rnd.Str;
			await using var host = await StartAsync(r => r.Map("/").Get(_ => Reply.NotFound()), _ => throw new TestException(message));

			// Act
			var (response, body, _) = await SendAsync(host, Browser);

			// Assert
			Assert.Equal(404, (int)response.StatusCode);
			Assert.Equal(404, Problem.Read(body).Unwrap().Status);
			_ = Assert.Single(host.Logs, l => l.Exception is TestException e && e.Message == message);
		}
	}
}
