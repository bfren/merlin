// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Collections.Concurrent;
using System.Security.Claims;
using Merlin.Domain;
using Merlin.Replies;
using Wrap;

namespace Merlin.App_Tests;

public partial class StartAsync_Tests
{
	/// <summary>
	/// The user comes from ASP.NET middleware, or a hook passes it on with <c>req with { User = … }</c> (issue #104).
	/// </summary>
	public class User
	{
		private static ClaimsPrincipal Principal(string name) =>
			new(new ClaimsIdentity([new Claim(ClaimTypes.Name, name)], "Test"));

		private static string NameOf(Req req) =>
			req.User.Identity?.Name ?? string.Empty;

		// a hook that passes on a request with the named user
		private static Hook SetUser(string name) =>
			next => req => next(req with { User = Principal(name) });

		// a handler that replies with the user's name
		private static Result<Reply> ReplyName(Req req) =>
			Reply.Text(NameOf(req));

		[Fact]
		public async Task Without_Authentication_User_Is_Not_Authenticated()
		{
			// Arrange
			var authenticated = new ConcurrentQueue<bool>();
			await using var host = await TestHost.StartAsync(r => r.Map("/").Get(req =>
			{
				authenticated.Enqueue(req.User.Identity?.IsAuthenticated ?? false);
				return Reply.Text(string.Empty);
			}));

			// Act
			var (response, _, _) = await host.SendAsync(Method.Get, "/");

			// Assert
			Assert.Equal(200, (int)response.StatusCode);
			Assert.Equal([false], authenticated);
		}

		[Fact]
		public async Task Handler_Sees_User_Set_By_Middleware()
		{
			// Arrange
			var name = Rnd.Str;
			await using var host = await TestHost.StartAsync(
				r => r.Map("/").Get(ReplyName),
				TestHost.BeforeMerlin(ctx => ctx.User = Principal(name))
			);

			// Act
			var (_, body, _) = await host.SendAsync(Method.Get, "/");

			// Assert
			Assert.Equal(name, body);
		}

		[Fact]
		public async Task Handler_Sees_User_Set_By_Hook()
		{
			// Arrange
			var name = Rnd.Str;
			await using var host = await TestHost.StartAsync(r => r.Map("/").Use(SetUser(name)).Get(ReplyName));

			// Act
			var (_, body, _) = await host.SendAsync(Method.Get, "/");

			// Assert
			Assert.Equal(name, body);
		}

		[Fact]
		public async Task Hook_User_Replaces_Middleware_User()
		{
			// Arrange
			var name = Rnd.Str;
			await using var host = await TestHost.StartAsync(
				r => r.Map("/").Use(SetUser(name)).Get(ReplyName),
				TestHost.BeforeMerlin(ctx => ctx.User = Principal(Rnd.Str))
			);

			// Act
			var (_, body, _) = await host.SendAsync(Method.Get, "/");

			// Assert
			Assert.Equal(name, body);
		}

		[Fact]
		public async Task Later_Hook_Sees_User_Set_By_Earlier_Hook()
		{
			// Arrange
			var name = Rnd.Str;
			var seen = new ConcurrentQueue<string>();
			await using var host = await TestHost.StartAsync(r =>
			{
				r.Use(SetUser(name));
				r.Map("/").Use(next => req =>
				{
					seen.Enqueue(NameOf(req));
					return next(req);
				}).Get(ReplyName);
			});

			// Act
			_ = await host.SendAsync(Method.Get, "/");

			// Assert
			Assert.Equal([name], seen);
		}

		[Fact]
		public async Task Earlier_Hook_Does_Not_See_User_Set_By_Later_Hook()
		{
			// Arrange
			var original = Rnd.Str;
			var seen = new ConcurrentQueue<string>();
			await using var host = await TestHost.StartAsync(
				r =>
				{
					r.Use(next => async req =>
					{
						seen.Enqueue(NameOf(req));
						var reply = await next(req);
						seen.Enqueue(NameOf(req));
						return reply;
					});
					r.Map("/").Use(SetUser(Rnd.Str)).Get(ReplyName);
				},
				TestHost.BeforeMerlin(ctx => ctx.User = Principal(original))
			);

			// Act
			_ = await host.SendAsync(Method.Get, "/");

			// Assert
			Assert.Equal([original, original], seen);
		}

		[Fact]
		public async Task Hook_User_Is_Not_Written_To_HttpContext()
		{
			// Arrange
			var original = Rnd.Str;
			var seen = new ConcurrentQueue<string>();
			await using var host = await TestHost.StartAsync(
				r => r.Map("/").Use(SetUser(Rnd.Str)).Get(ReplyName),
				services =>
				{
					TestHost.BeforeMerlin(ctx => ctx.User = Principal(original))(services);
					TestHost.AfterMerlin(ctx => seen.Enqueue(ctx.User.Identity?.Name ?? string.Empty))(services);
				}
			);

			// Act
			_ = await host.SendAsync(Method.Get, "/");

			// Assert
			Assert.Equal([original], seen);
		}
	}
}
