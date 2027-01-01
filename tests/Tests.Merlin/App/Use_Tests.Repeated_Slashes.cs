// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Replies;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.FileProviders;

namespace Merlin.App_Tests;

public partial class Use_Tests
{
	/// <summary>
	/// The router and static files ignore repeated slashes but <c>StartsWithSegments</c> doesn't, so <c>//private</c> got
	/// past middleware that refuses <c>/private</c>. The path is tidied before middleware sees it (#253).
	/// </summary>
	public sealed class Repeated_Slashes : IDisposable
	{
		private readonly string root =
			Directory.CreateTempSubdirectory("merlin-slashes-").FullName;

		public void Dispose() =>
			Directory.Delete(root, recursive: true);

		/// <summary>
		/// Start an app that refuses <c>/private</c> in middleware, with a file and a route under it.
		/// </summary>
		private async Task<TestHost> StartAsync()
		{
			_ = Directory.CreateDirectory(Path.Combine(root, "private"));
			await File.WriteAllTextAsync(Path.Combine(root, "private", "file.txt"), Rnd.Str, TestContext.Current.CancellationToken);

			return await TestHost.StartAsync(
				r => r.Map("/private/route").Get(_ => Reply.Text(Rnd.Str)),
				setup: app => app
					.Use(b => b.Use(async (ctx, next) =>
					{
						if (ctx.Request.Path.StartsWithSegments("/private"))
						{
							ctx.Response.StatusCode = 401;
							return;
						}

						await next(ctx);
					}))
					.Use(b => b.UseStaticFiles(new StaticFileOptions { FileProvider = new PhysicalFileProvider(root) }))
			);
		}

		[Theory]
		[InlineData("/private/route")]
		[InlineData("//private/route")]
		[InlineData("///private//route")]
		[InlineData("/private/file.txt")]
		[InlineData("//private/file.txt")]
		[InlineData("////private/file.txt")]
		public async Task Do_Not_Get_Past_Middleware(string path)
		{
			// Arrange
			await using var host = await StartAsync();

			// Act
			// raw, because HttpClient reads //private as a host
			var response = await host.SendRawAsync($"GET {path} HTTP/1.1\r\nHost: localhost\r\nConnection: close\r\n\r\n");

			// Assert
			Assert.StartsWith("HTTP/1.1 401 ", response, StringComparison.Ordinal);
		}

		// an encoded slash isn't a separator to Merlin or to middleware, so it is left as it is
		[Theory]
		[InlineData("/a/b", "/a/b")]
		[InlineData("//a///b//", "/a/b/")]
		[InlineData("//", "/")]
		[InlineData("/a/%2F/b", "/a/%2F/b")]
		public async Task Middleware_And_Handler_See_The_Same_Path(string path, string expected)
		{
			// Arrange
			var (middleware, hook) = (string.Empty, string.Empty);
			await using var host = await TestHost.StartAsync(
				r => r.Use(next => req =>
				{
					hook = req.Path;
					return next(req);
				}),
				setup: app => app.Use(b => b.Use((ctx, next) =>
				{
					middleware = ctx.Request.Path.Value;
					return next(ctx);
				}))
			);

			// Act
			_ = await host.SendRawAsync($"GET {path} HTTP/1.1\r\nHost: localhost\r\nConnection: close\r\n\r\n");

			// Assert
			Assert.Equal(expected, middleware);
			Assert.Equal(expected, hook);
		}
	}
}
