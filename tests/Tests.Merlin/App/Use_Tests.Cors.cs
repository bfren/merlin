// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace Merlin.App_Tests;

public partial class Use_Tests
{
	public class Cors
	{
		private const string AllowOrigin =
			"Access-Control-Allow-Origin";

		private static string Origin() =>
			$"https://{Rnd.Str.ToLowerInvariant()}.test";

		/// <summary>
		/// Start an app that allows GET from <paramref name="origin"/>, with <c>UseCors</c> before Merlin.
		/// </summary>
		private static Task<TestHost> StartAsync(string origin, string text, Counter counter) =>
			TestHost.StartAsync(
				Counted(text, counter),
				services: s => s.AddCors(o => o.AddDefaultPolicy(p => p.WithOrigins(origin).WithMethods("GET"))),
				setup: app => app.Use(b => b.UseCors())
			);

		[Fact]
		public async Task Preflight_Is_Answered_Before_Merlin()
		{
			// Arrange
			var origin = Origin();
			var counter = new Counter();
			await using var host = await StartAsync(origin, Rnd.Str, counter);
			var request = new HttpRequestMessage(HttpMethod.Options, "/");
			request.Headers.Add("Origin", origin);
			request.Headers.Add("Access-Control-Request-Method", "GET");

			// Act
			var (response, _, done) = await host.SendAsync(request);

			// Assert
			Assert.Equal(204, (int)response.StatusCode);
			Assert.Equal(origin, Assert.Single(response.Headers.GetValues(AllowOrigin)));
			Assert.Empty(response.Headers.Server);
			Assert.Equal(0, counter.Value);
			Assert.Null(done.Exception);
		}

		[Fact]
		public async Task Simple_Request_Gets_Cors_Header()
		{
			// Arrange
			var origin = Origin();
			var text = Rnd.Str;
			var counter = new Counter();
			await using var host = await StartAsync(origin, text, counter);
			var request = new HttpRequestMessage(HttpMethod.Get, "/");
			request.Headers.Add("Origin", origin);

			// Act
			var (response, body, _) = await host.SendAsync(request);

			// Assert
			Assert.Equal(200, (int)response.StatusCode);
			Assert.Equal(text, body);
			Assert.Equal(origin, Assert.Single(response.Headers.GetValues(AllowOrigin)));
			Assert.Equal(1, counter.Value);
		}

		[Fact]
		public async Task Other_Origin_Gets_No_Cors_Header()
		{
			// Arrange
			var text = Rnd.Str;
			await using var host = await StartAsync(Origin(), text, new());
			var request = new HttpRequestMessage(HttpMethod.Get, "/");
			request.Headers.Add("Origin", Origin());

			// Act
			var (response, body, _) = await host.SendAsync(request);

			// Assert
			Assert.Equal(200, (int)response.StatusCode);
			Assert.Equal(text, body);
			Assert.False(response.Headers.Contains(AllowOrigin));
		}
	}
}
