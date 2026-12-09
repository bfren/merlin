// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Text;
using Merlin.Domain;
using Merlin.Replies;

namespace Merlin.App_Tests;

public partial class StartAsync_Tests
{
	public class Head
	{
		[Fact]
		public async Task Get_Fallback_Writes_Headers_Without_Body()
		{
			// Arrange
			await using var host = await TestHost.StartAsync(r => r.Map("/").Get(_ => Reply.Text(Rnd.Str)));

			// Act
			var (response, _, done) = await host.SendAsync(Method.Head, "/");

			// Assert
			Assert.Equal(200, (int)response.StatusCode);
			Assert.Equal("text/plain", response.Content.Headers.ContentType?.MediaType);
			Assert.Equal(0, done.BodyBytes);
		}

		[Fact]
		public async Task Explicit_Head_Writes_Headers_Without_Body()
		{
			// Arrange
			await using var host = await TestHost.StartAsync(r => r.Map("/").Head(_ => Reply.Text(Rnd.Str)));

			// Act
			var (response, _, done) = await host.SendAsync(Method.Head, "/");

			// Assert
			Assert.Equal(200, (int)response.StatusCode);
			Assert.Equal(0, done.BodyBytes);
		}

		[Fact]
		public async Task File_Reply_Writes_Headers_Without_Body()
		{
			// Arrange
			var root = Directory.CreateTempSubdirectory("merlin-head-").FullName;
			try
			{
				var content = Rnd.Str;
				File.WriteAllText(Path.Combine(root, "a.pdf"), content);
				await using var host = await TestHost.StartAsync(r => r.Map("/").Get(_ => Reply.File(root, "a.pdf")));

				// Act
				var (response, _, done) = await host.SendAsync(Method.Head, "/");

				// Assert
				Assert.Equal(200, (int)response.StatusCode);
				Assert.Equal("application/pdf", response.Content.Headers.ContentType?.MediaType);
				Assert.Equal(content.Length, response.Content.Headers.ContentLength);
				Assert.Equal(0, done.BodyBytes);
				Assert.False(done.Aborted);
			}
			finally
			{
				Directory.Delete(root, recursive: true);
			}
		}

		[Fact]
		public async Task Stream_Reply_Writes_Headers_Without_Body_And_Disposes_Stream()
		{
			// Arrange
			var stream = new MemoryStream(Encoding.UTF8.GetBytes(Rnd.Str));
			await using var host = await TestHost.StartAsync(r => r.Map("/").Get(_ => Reply.File(stream, "application/pdf")));

			// Act
			var (response, _, done) = await host.SendAsync(Method.Head, "/");

			// Assert
			Assert.Equal(200, (int)response.StatusCode);
			Assert.Equal("application/pdf", response.Content.Headers.ContentType?.MediaType);
			Assert.Equal(0, done.BodyBytes);
			Assert.False(done.Aborted);
			Assert.False(stream.CanRead);
		}

		[Fact]
		public async Task Not_Found_Writes_No_Body()
		{
			// Arrange
			await using var host = await TestHost.StartAsync(r => r.Map("/").Get(_ => Reply.Text(Rnd.Str)));

			// Act
			var (response, _, done) = await host.SendAsync(Method.Head, $"/{Rnd.Str}");

			// Assert
			Assert.Equal(404, (int)response.StatusCode);
			Assert.Equal(0, done.BodyBytes);
		}
	}
}
