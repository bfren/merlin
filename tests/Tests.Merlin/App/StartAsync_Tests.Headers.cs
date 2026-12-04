// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Domain;
using Merlin.Replies;
using Wrap;

namespace Merlin.App_Tests;

public partial class StartAsync_Tests
{
	public class Headers
	{
		[Fact]
		public async Task Matched_Reply_Has_Only_Merlin_Server_Header()
		{
			// Arrange
			await using var host = await TestHost.StartAsync(r => r.Map("/").Get(_ => Reply.Text(Rnd.Str)));

			// Act
			var (response, _, _) = await host.SendAsync(Method.Get, "/");

			// Assert
			Assert.Equal("Merlin", Assert.Single(response.Headers.Server).Product?.Name);
		}

		[Fact]
		public async Task Not_Found_Reply_Has_Only_Merlin_Server_Header()
		{
			// Arrange
			await using var host = await TestHost.StartAsync(r => r.Map("/").Get(_ => Reply.Text(Rnd.Str)));

			// Act
			var (response, _, _) = await host.SendAsync(Method.Get, $"/{Rnd.Str}");

			// Assert
			Assert.Equal(404, (int)response.StatusCode);
			Assert.Equal("Merlin", Assert.Single(response.Headers.Server).Product?.Name);
		}

		[Fact]
		public async Task Method_Not_Allowed_Reply_Has_Only_Merlin_Server_Header()
		{
			// Arrange
			await using var host = await TestHost.StartAsync(r => r.Map("/").Get(_ => Reply.Text(Rnd.Str)));

			// Act
			var (response, _, _) = await host.SendAsync(Method.Post, "/");

			// Assert
			Assert.Equal(405, (int)response.StatusCode);
			Assert.Equal("Merlin", Assert.Single(response.Headers.Server).Product?.Name);
		}

		[Fact]
		public async Task Failure_Reply_Has_Only_Merlin_Server_Header()
		{
			// Arrange
			await using var host = await TestHost.StartAsync(r => r.Map("/").Get(_ => R.Fail(Rnd.Str)));

			// Act
			var (response, _, _) = await host.SendAsync(Method.Get, "/");

			// Assert
			Assert.Equal("Merlin", Assert.Single(response.Headers.Server).Product?.Name);
		}

		[Fact]
		public async Task Kestrel_Rejection_Has_No_Server_Header()
		{
			// Arrange
			await using var host = await TestHost.StartAsync(r => r.Map("/").Get(_ => Reply.Text(Rnd.Str)));

			// Act: HttpClient always sends Host, so write the request by hand; Kestrel rejects it before Merlin sees it
			var response = await host.SendRawAsync("GET / HTTP/1.1\r\n\r\n");

			// Assert
			Assert.StartsWith("HTTP/1.1 400", response);
			Assert.DoesNotContain("Server:", response, StringComparison.OrdinalIgnoreCase);
		}
	}
}
