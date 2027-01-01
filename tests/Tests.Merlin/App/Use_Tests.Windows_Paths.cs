// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Domain;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.FileProviders;

namespace Merlin.App_Tests;

public partial class Use_Tests
{
	/// <summary>
	/// Windows reads <c>\</c> as a slash and ignores a dot at the end of a folder's name, but <c>StartsWithSegments</c>
	/// does neither, so a static file has paths that middleware refusing <c>/private</c> doesn't match. That is how
	/// ASP.NET Core works, so Merlin leaves it alone and <c>docs/hooks.md</c> warns about it: if these tests fail, that
	/// advice needs to change (#258).
	/// </summary>
	public sealed class Windows_Paths : IDisposable
	{
		private readonly string root =
			Directory.CreateTempSubdirectory("merlin-windows-").FullName;

		public static bool IsWindows =>
			OperatingSystem.IsWindows();

		public void Dispose() =>
			Directory.Delete(root, recursive: true);

		/// <summary>
		/// Get <paramref name="path"/> from an app that refuses <c>/private</c> in middleware, before static files.
		/// </summary>
		private async Task<(int Status, string Body)> GetAsync(string path, string content)
		{
			_ = Directory.CreateDirectory(Path.Combine(root, "private"));
			await File.WriteAllTextAsync(Path.Combine(root, "private", "file.txt"), content, TestContext.Current.CancellationToken);

			await using var host = await TestHost.StartAsync(
				_ => { },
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

			var (response, body, _) = await host.SendAsync(Method.Get, path);
			return ((int)response.StatusCode, body);
		}

		[Fact]
		public async Task Plain_Path_Is_Refused()
		{
			// Arrange

			// Act
			var (status, body) = await GetAsync("/private/file.txt", Rnd.Str);

			// Assert
			Assert.Equal(401, status);
			Assert.Empty(body);
		}

		[Theory(Skip = "Only Windows reads these paths as the file's", SkipUnless = nameof(IsWindows))]
		[InlineData("/%5Cprivate/file.txt")]
		[InlineData("/private./file.txt")]
		public async Task Other_Paths_To_The_File_Get_Past_Middleware(string path)
		{
			// Arrange
			var content = Rnd.Str;

			// Act
			var (status, body) = await GetAsync(path, content);

			// Assert
			Assert.Equal(200, status);
			Assert.Equal(content, body);
		}
	}
}
