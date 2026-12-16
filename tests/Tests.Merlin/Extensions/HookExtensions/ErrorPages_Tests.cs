// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.App_Tests;
using Merlin.Domain;
using Merlin.Replies;
using Merlin.Routes;
using Wrap;
using Wrap.Extensions;

namespace Merlin.Extensions.HookExtensions_Tests;

/// <summary>
/// <c>Hook.ErrorPages</c> shows browsers a page in place of a problem reply, and leaves the JSON for everyone else (issue #105).
/// </summary>
public partial class ErrorPages_Tests
{
	private const string Browser = "text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8";

	private const string ProblemJson = "application/problem+json";

	private static Result<Reply> Page(Problem problem) =>
		Reply.RawHtml($"page {problem.Status} {problem.Title}");

	private static Task<TestHost> StartAsync(Action<Router> map, Func<Problem, Result<Reply>>? page = null) =>
		TestHost.StartAsync(r =>
		{
			r.Use(Hook.ErrorPages(page ?? Page));
			map(r);
		});

	private static Task<(HttpResponseMessage Response, string Body, TestHost.Done Done)> SendAsync(TestHost host, string? accept, Method? method = null)
	{
		var request = new HttpRequestMessage(new((method ?? Method.Get).Value), "/");
		if (accept is not null)
		{
			request.Headers.Add("Accept", accept);
		}

		return host.SendAsync(request);
	}

	public class Browsers
	{
		[Fact]
		public async Task Failure_Gets_Page_With_Status_Of_Problem()
		{
			// Arrange
			await using var host = await StartAsync(r => r.Map("/").Get(_ => R.Fail(Rnd.Str).WithKind(HttpKind.Conflict)));

			// Act
			var (response, body, _) = await SendAsync(host, Browser);

			// Assert
			Assert.Equal(409, (int)response.StatusCode);
			Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
			Assert.Equal("page 409 Conflict", body);
		}

		[Fact]
		public async Task Problem_Reply_From_Handler_Gets_Page()
		{
			// Arrange
			await using var host = await StartAsync(r => r.Map("/").Get(_ => Reply.NotFound()));

			// Act
			var (response, body, _) = await SendAsync(host, Browser);

			// Assert
			Assert.Equal(404, (int)response.StatusCode);
			Assert.Equal("page 404 Not Found", body);
		}

		[Fact]
		public async Task Unmatched_Path_Gets_Page()
		{
			// Arrange
			await using var host = await StartAsync(r => r.Map("/other").Get(_ => Reply.Text(Rnd.Str)));

			// Act
			var (response, body, _) = await SendAsync(host, Browser);

			// Assert
			Assert.Equal(404, (int)response.StatusCode);
			Assert.Equal("page 404 Not Found", body);
		}

		[Fact]
		public async Task Method_Not_Allowed_Page_Keeps_Allow_Header()
		{
			// Arrange
			await using var host = await StartAsync(r => r.Map("/").Get(_ => Reply.Text(Rnd.Str)));

			// Act
			var (response, body, _) = await SendAsync(host, Browser, Method.Post);

			// Assert
			Assert.Equal(405, (int)response.StatusCode);
			Assert.Equal("page 405 Method Not Allowed", body);
			Assert.Equal(["GET", "HEAD"], response.Content.Headers.Allow);
		}

		[Fact]
		public async Task Head_Gets_Headers_Of_Page_Without_Body()
		{
			// Arrange
			await using var host = await StartAsync(r => r.Map("/").Get(_ => Reply.NotFound()));

			// Act
			var (response, body, _) = await SendAsync(host, Browser, Method.Head);

			// Assert
			Assert.Equal(404, (int)response.StatusCode);
			Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
			Assert.Empty(body);
		}

		[Fact]
		public async Task Reply_That_Is_Not_A_Problem_Is_Unchanged()
		{
			// Arrange
			var text = Rnd.Str;
			await using var host = await StartAsync(r => r.Map("/").Get(_ => Reply.Text(text)));

			// Act
			var (response, body, _) = await SendAsync(host, Browser);

			// Assert
			Assert.Equal(200, (int)response.StatusCode);
			Assert.Equal(text, body);
			Assert.Empty(response.Headers.Vary);
		}
	}

	public class Other_Clients
	{
		[Theory]
		[InlineData(null)]
		[InlineData("*/*")]
		[InlineData("application/json")]
		public async Task Get_Problem_Json(string? accept)
		{
			// Arrange
			await using var host = await StartAsync(r => r.Map("/").Get(_ => R.Fail(Rnd.Str).WithKind(HttpKind.Conflict)));

			// Act
			var (response, body, _) = await SendAsync(host, accept);

			// Assert
			Assert.Equal(409, (int)response.StatusCode);
			Assert.Equal(ProblemJson, response.Content.Headers.ContentType?.MediaType);
			Assert.Equal(409, Problem.Read(body).Unwrap().Status);
		}
	}

	/// <summary>
	/// The reply depends on <c>Accept</c>, so a cache must not give a browser's page to another client, or the reverse.
	/// </summary>
	public class Vary
	{
		[Theory]
		[InlineData(Browser)]
		[InlineData("application/json")]
		public async Task Page_And_Json_Both_Vary_By_Accept(string accept)
		{
			// Arrange
			await using var host = await StartAsync(r => r.Map("/").Get(_ => R.Fail(Rnd.Str)));

			// Act
			var (response, _, _) = await SendAsync(host, accept);

			// Assert
			Assert.Equal(["Accept"], response.Headers.Vary);
		}

		[Theory]
		[InlineData(Browser)]
		[InlineData("application/json")]
		public async Task Accept_Is_Added_To_Vary_Of_Problem(string accept)
		{
			// Arrange
			await using var host = await StartAsync(r => r.Map("/").Get(_ =>
				Reply.NotFound().Map(reply => reply with { Headers = reply.Headers.SetItem("Vary", "Origin") })));

			// Act
			var (response, _, _) = await SendAsync(host, accept);

			// Assert
			Assert.Equal(["Origin", "Accept"], response.Headers.Vary);
		}
	}
}
