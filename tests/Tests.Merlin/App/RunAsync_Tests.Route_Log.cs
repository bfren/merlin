// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Domain;
using Merlin.Replies;
using Microsoft.Extensions.Logging;
using Wrap;

namespace Merlin.App_Tests;

public partial class RunAsync_Tests
{
	// the routes are logged, and not a list on Router: a test doesn't need one, because a check on the router covers every
	// route (#195)
	public class Route_Log
	{
		private static Result<Reply> Ok(Req _) =>
			Reply.Text(Rnd.Str);

		// a category of its own, so an app can turn it on without the rest of its debug log
		private static TestHost.LogEntry[] Routes(TestHost host) =>
			[.. host.Logs.Where(l => l.Category == "Merlin.Routes")];

		// in any order: what matters is that none is missing
		private static string[] Messages(TestHost host) =>
			[.. Routes(host).Select(l => l.Message).Order(StringComparer.Ordinal)];

		[Fact]
		public async Task Has_Every_Method_And_Template_At_Debug_Level()
		{
			// Arrange

			// Act
			await using var host = await TestHost.StartAsync(r => r
				.Map("/").Get(Ok)
				.Map("/posts/{id:int}").Get(Ok).Delete(Ok)
				.Map("/files/{path:*}").Get(Ok)
			);

			// Assert
			Assert.Equal(
				["DELETE /posts/{id:int}", "GET /", "GET /files/{path:*}", "GET /posts/{id:int}"],
				Messages(host)
			);
			Assert.All(Routes(host), l => Assert.Equal(LogLevel.Debug, l.Level));
		}

		[Fact]
		public async Task Has_The_Base_Path_And_Group_In_The_Template()
		{
			// Arrange

			// Act
			await using var host = await TestHost.StartAsync(r =>
				r.Base("/v1").Group("/api").Map("/posts").Get(Ok)
			);

			// Assert
			Assert.Equal(["GET /v1/api/posts"], Messages(host));
		}

		// it is stored as two routes, with and without the param (#51), but was mapped as one
		[Fact]
		public async Task Has_A_Route_With_An_Optional_Param_Once()
		{
			// Arrange

			// Act
			await using var host = await TestHost.StartAsync(r => r.Map("/archive/{page:int?}").Get(Ok));

			// Assert
			Assert.Equal(["GET /archive/{page:int?}"], Messages(host));
		}

		[Fact]
		public async Task Keeps_The_Method_And_Template_As_Values()
		{
			// Arrange

			// Act
			await using var host = await TestHost.StartAsync(r => r.Map("/posts/{id:int}").Post(Ok));

			// Assert
			var values = Assert.IsAssignableFrom<IEnumerable<KeyValuePair<string, object?>>>(Assert.Single(Routes(host)).State);
			Assert.Contains(new("Method", Method.Post.Value), values);
			Assert.Contains(new("Template", "/posts/{id:int}"), values);
		}
	}
}
