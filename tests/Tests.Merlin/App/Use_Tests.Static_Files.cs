// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Domain;
using Merlin.Replies;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.FileProviders;

namespace Merlin.App_Tests;

public partial class Use_Tests
{
	public sealed class Static_Files : IDisposable
	{
		private readonly string root =
			Directory.CreateTempSubdirectory("merlin-static-").FullName;

		public void Dispose() =>
			Directory.Delete(root, recursive: true);

		/// <summary>
		/// Start an app with <c>UseStaticFiles</c> on <see cref="root"/> before Merlin, and <c>GET /page</c> mapped.
		/// </summary>
		private Task<TestHost> StartAsync(string text) =>
			TestHost.StartAsync(
				r => r.Map("/page").Get(_ => Reply.Text(text)),
				setup: app => app.Use(b => b.UseStaticFiles(new StaticFileOptions { FileProvider = new PhysicalFileProvider(root) }))
			);

		[Fact]
		public async Task File_Under_Root_Is_Served()
		{
			// Arrange
			var content = Rnd.Str;
			await File.WriteAllTextAsync(Path.Combine(root, "file.txt"), content, TestContext.Current.CancellationToken);
			await using var host = await StartAsync(Rnd.Str);

			// Act
			var (response, body, done) = await host.SendAsync(Method.Get, "/file.txt");

			// Assert
			Assert.Equal(200, (int)response.StatusCode);
			Assert.Equal("text/plain", response.Content.Headers.ContentType?.MediaType);
			Assert.Equal(content, body);
			Assert.Empty(response.Headers.Server);
			Assert.Null(done.Exception);
		}

		[Fact]
		public async Task Head_On_File_Has_No_Body()
		{
			// Arrange
			var content = Rnd.Str;
			await File.WriteAllTextAsync(Path.Combine(root, "file.txt"), content, TestContext.Current.CancellationToken);
			await using var host = await StartAsync(Rnd.Str);

			// Act
			var (response, body, done) = await host.SendAsync(Method.Head, "/file.txt");

			// Assert
			Assert.Equal(200, (int)response.StatusCode);
			Assert.Equal(content.Length, response.Content.Headers.ContentLength);
			Assert.Empty(body);
			Assert.Equal(0, done.BodyBytes);
		}

		[Fact]
		public async Task Route_Falls_Through_To_Merlin()
		{
			// Arrange
			var text = Rnd.Str;
			await using var host = await StartAsync(text);

			// Act
			var (response, body, _) = await host.SendAsync(Method.Get, "/page");

			// Assert
			Assert.Equal(200, (int)response.StatusCode);
			Assert.Equal(text, body);
			Assert.Equal("Merlin", response.Headers.Server.ToString());
		}

		[Fact]
		public async Task Missing_File_Falls_Through_To_Merlin()
		{
			// Arrange
			await using var host = await StartAsync(Rnd.Str);

			// Act
			var (response, _, _) = await host.SendAsync(Method.Get, $"/{Rnd.Str}.txt");

			// Assert
			Assert.Equal(404, (int)response.StatusCode);
			Assert.Equal("Merlin", response.Headers.Server.ToString());
		}
	}
}
