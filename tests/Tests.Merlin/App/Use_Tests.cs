// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Domain;
using Merlin.Replies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.FileProviders;
using Wrap;

namespace Merlin.App_Tests;

public partial class Use_Tests
{
	/// <summary>
	/// Map <c>GET /</c> to a handler that counts its calls and replies with <paramref name="text"/>.
	/// </summary>
	private static Action<Routes.Router> Counted(string text, Counter counter) =>
		r => r.Map("/").Get(_ =>
		{
			counter.Increment();
			return Reply.Text(text);
		});

	/// <summary>
	/// Refuse <c>/private</c> in middleware, then serve static files from <paramref name="root"/>.
	/// </summary>
	private static void RefusePrivate(App app, string root) =>
		app
			.Use(b => b.Use(async (ctx, next) =>
			{
				if (ctx.Request.Path.StartsWithSegments("/private"))
				{
					ctx.Response.StatusCode = 401;
					return;
				}

				await next(ctx);
			}))
			.Use(b => b.UseStaticFiles(new StaticFileOptions { FileProvider = new PhysicalFileProvider(root) }));

	private sealed class Counter
	{
		private int value;

		public int Value => Volatile.Read(ref value);

		public void Increment() => Interlocked.Increment(ref value);
	}

	public class Middleware
	{
		[Fact]
		public async Task Runs_Before_Handler()
		{
			// Arrange
			const string name = "X-Before";
			var value = Rnd.Str;
			var seen = string.Empty;
			await using var host = await TestHost.StartAsync(
				r => r.Map("/").Get(req =>
				{
					seen = req.Path;
					return Reply.Text(Rnd.Str);
				}),
				setup: app => app.Use(b => b.Use((ctx, next) =>
				{
					ctx.Response.Headers[name] = value;
					return next(ctx);
				}))
			);

			// Act
			var (response, _, done) = await host.SendAsync(Method.Get, "/");

			// Assert
			Assert.Equal(200, (int)response.StatusCode);
			Assert.Equal(value, Assert.Single(response.Headers.GetValues(name)));
			Assert.Equal("/", seen);
			Assert.Null(done.Exception);
		}

		[Fact]
		public async Task Runs_In_The_Order_Added()
		{
			// Arrange
			var calls = new List<string>();
			await using var host = await TestHost.StartAsync(
				r => r.Map("/").Get(_ =>
				{
					calls.Add("handler");
					return Reply.Text(Rnd.Str);
				}),
				setup: app => app
					.Use(b => b.Use((ctx, next) => { calls.Add("first"); return next(ctx); }))
					.Use(b => b.Use((ctx, next) => { calls.Add("second"); return next(ctx); }))
			);

			// Act
			_ = await host.SendAsync(Method.Get, "/");

			// Assert
			Assert.Equal(["first", "second", "handler"], calls);
		}

		[Fact]
		public async Task That_Does_Not_Call_Next_Stops_Merlin()
		{
			// Arrange
			var counter = new Counter();
			await using var host = await TestHost.StartAsync(
				Counted(Rnd.Str, counter),
				setup: app => app.Use(b => b.Use((HttpContext ctx, RequestDelegate _) =>
				{
					ctx.Response.StatusCode = 418;
					return Task.CompletedTask;
				}))
			);

			// Act
			var (response, _, done) = await host.SendAsync(Method.Get, "/");

			// Assert
			Assert.Equal(418, (int)response.StatusCode);
			Assert.Equal(0, counter.Value);
			Assert.Empty(response.Headers.Server);
			Assert.Null(done.Exception);
		}

		[Fact]
		public async Task Runs_After_Merlin_When_It_Awaits_Next()
		{
			// Arrange
			var status = 0;
			await using var host = await TestHost.StartAsync(
				r => r.Map("/").Get(_ => Reply.Text(Rnd.Str)),
				setup: app => app.Use(b => b.Use(async (ctx, next) =>
				{
					await next(ctx);
					status = ctx.Response.StatusCode;
				}))
			);

			// Act
			// Merlin's 404 is set by the adapter, so seeing it shows the middleware ran after Merlin
			var (response, _, _) = await host.SendAsync(Method.Get, "/" + Rnd.Str);

			// Assert
			Assert.Equal(404, (int)response.StatusCode);
			Assert.Equal(404, status);
		}

		[Fact]
		public async Task Runs_For_Not_Found()
		{
			// Arrange
			const string name = "X-Before";
			var value = Rnd.Str;
			await using var host = await TestHost.StartAsync(
				r => r.Map("/").Get(_ => Reply.Text(Rnd.Str)),
				setup: app => app.Use(b => b.Use((ctx, next) =>
				{
					ctx.Response.Headers[name] = value;
					return next(ctx);
				}))
			);

			// Act
			var (response, _, _) = await host.SendAsync(Method.Get, "/" + Rnd.Str);

			// Assert
			Assert.Equal(404, (int)response.StatusCode);
			Assert.Equal("Merlin", response.Headers.Server.ToString());
			Assert.Equal(value, Assert.Single(response.Headers.GetValues(name)));
		}

		[Fact]
		public async Task Runs_For_Method_Not_Allowed()
		{
			// Arrange
			const string name = "X-Before";
			var value = Rnd.Str;
			await using var host = await TestHost.StartAsync(
				r => r.Map("/").Get(_ => Reply.Text(Rnd.Str)),
				setup: app => app.Use(b => b.Use((ctx, next) =>
				{
					ctx.Response.Headers[name] = value;
					return next(ctx);
				}))
			);

			// Act
			var (response, _, _) = await host.SendAsync(Method.Delete, "/");

			// Assert
			Assert.Equal(405, (int)response.StatusCode);
			Assert.Equal("Merlin", response.Headers.Server.ToString());
			Assert.Equal(value, Assert.Single(response.Headers.GetValues(name)));
		}

		[Fact]
		public async Task Header_Is_Kept_On_Error_Reply()
		{
			// Arrange
			const string name = "X-Before";
			var value = Rnd.Str;
			await using var host = await TestHost.StartAsync(
				r => r.Map("/").Get(_ => R.Fail(Rnd.Str)),
				setup: app => app.Use(b => b.Use((ctx, next) =>
				{
					ctx.Response.Headers[name] = value;
					return next(ctx);
				}))
			);

			// Act
			var (response, _, done) = await host.SendAsync(Method.Get, "/");

			// Assert
			Assert.Equal(500, (int)response.StatusCode);
			Assert.Equal(value, Assert.Single(response.Headers.GetValues(name)));
			Assert.Null(done.Exception);
		}

		[Fact]
		public async Task Exception_Is_Not_Handled_By_Merlin()
		{
			// Arrange
			var exception = new InvalidOperationException(Rnd.Str);
			var counter = new Counter();
			await using var host = await TestHost.StartAsync(
				Counted(Rnd.Str, counter),
				setup: app => app.Use(b => b.Use((HttpContext _, RequestDelegate _) => throw exception))
			);

			// Act
			var (response, body, done) = await host.SendAsync(Method.Get, "/");

			// Assert
			Assert.Equal(500, (int)response.StatusCode);
			Assert.Empty(body);
			Assert.Empty(response.Headers.Server);
			Assert.Same(exception, done.Exception);
			Assert.Equal(0, counter.Value);
		}
	}

	public class Configure
	{
		[Fact]
		public async Task Action_Is_Called_Once_At_Start()
		{
			// Arrange
			var counter = new Counter();
			await using var host = await TestHost.StartAsync(
				r => r.Map("/").Get(_ => Reply.Text(Rnd.Str)),
				setup: app => app.Use(_ => counter.Increment())
			);

			// Act
			_ = await host.SendAsync(Method.Get, "/");
			_ = await host.SendAsync(Method.Get, "/");

			// Assert
			Assert.Equal(1, counter.Value);
		}

		[Fact]
		public async Task Use_After_RunAsync_Throws()
		{
			// Arrange
			await using var host = await TestHost.StartAsync(r => r.Map("/").Get(_ => Reply.Text(Rnd.Str)));

			// Act
			var result = Record.Exception(() => host.App.Use(_ => { }));

			// Assert
			var ex = Assert.IsType<InvalidOperationException>(result);
			Assert.Equal("You must add middleware before starting the App.", ex.Message);
		}

		[Fact]
		public async Task Use_During_RunAsync_Throws()
		{
			// Arrange
			App? app = null;

			// Act
			var result = await Record.ExceptionAsync(async () =>
			{
				await using var host = await TestHost.StartAsync(
					r => r.Map("/").Get(_ => Reply.Text(Rnd.Str)),
					setup: a => app = a.Use(_ => app!.Use(_ => { }))
				);
			});

			// Assert
			var ex = Assert.IsType<InvalidOperationException>(result);
			Assert.Equal("You must add middleware before starting the App.", ex.Message);
		}
	}
}
