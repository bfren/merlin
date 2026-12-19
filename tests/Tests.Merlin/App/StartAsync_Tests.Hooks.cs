// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Collections.Concurrent;
using Merlin.Domain;
using Merlin.Extensions;
using Merlin.Replies;
using Microsoft.Extensions.DependencyInjection;
using Wrap;

namespace Merlin.App_Tests;

public partial class StartAsync_Tests
{
	/// <summary>
	/// Hooks wrap a matched route's handler: they can run before and after it, stop the request, or change the reply
	/// (issue #41). The router's hooks also wrap its own 404 and 405 replies, so that timing, logging and error pages
	/// cover every request, and a hook that refuses requests doesn't reveal which URLs exist (issue #131).
	/// </summary>
	public class Hooks
	{
		private sealed class HookException(string message) : Exception(message);

		public sealed record class Prefix(string Text);

		// a hook that records its name before and after the rest of the request
		private static Hook Named(ConcurrentQueue<string> calls, string name) =>
			next => async req =>
			{
				calls.Enqueue($"{name} before");
				var reply = await next(req);
				calls.Enqueue($"{name} after");
				return reply;
			};

		private static HandlerAsync Recording(ConcurrentQueue<string> calls) =>
			_ =>
			{
				calls.Enqueue("handler");
				return Reply.Text("handler").AsTask();
			};

		[Fact]
		public async Task Hook_Runs_Before_And_After_Handler()
		{
			// Arrange
			var calls = new ConcurrentQueue<string>();
			await using var host = await TestHost.StartAsync(r =>
			{
				r.Use(Named(calls, "hook"));
				r.Map("/").Get(Recording(calls));
			});

			// Act
			var (response, body, _) = await host.SendAsync(Method.Get, "/");

			// Assert
			Assert.Equal(200, (int)response.StatusCode);
			Assert.Equal("handler", body);
			Assert.Equal(["hook before", "handler", "hook after"], calls);
		}

		[Fact]
		public async Task Hooks_Run_Router_Then_Group_Then_Nested_Group_Then_Route()
		{
			// Arrange
			var calls = new ConcurrentQueue<string>();
			await using var host = await TestHost.StartAsync(r =>
			{
				r.Use(Named(calls, "router"));
				r.Group("/g").Use(Named(calls, "group")).Group("/n").Use(Named(calls, "nested"))
					.Map("/").Use(Named(calls, "route")).Get(Recording(calls));
			});

			// Act
			_ = await host.SendAsync(Method.Get, "/g/n");

			// Assert
			Assert.Equal(
				[
					"router before", "group before", "nested before", "route before",
					"handler",
					"route after", "nested after", "group after", "router after"
				],
				calls
			);
		}

		[Fact]
		public async Task Hook_That_Does_Not_Call_Next_Stops_The_Handler()
		{
			// Arrange
			var calls = new ConcurrentQueue<string>();
			var text = Rnd.Str;
			await using var host = await TestHost.StartAsync(r =>
			{
				r.Use(_ => _ => Reply.Text(text).AsTask());
				r.Map("/").Get(Recording(calls));
			});

			// Act
			var (response, body, _) = await host.SendAsync(Method.Get, "/");

			// Assert
			Assert.Equal(200, (int)response.StatusCode);
			Assert.Equal(text, body);
			Assert.Empty(calls);
		}

		[Fact]
		public async Task Hook_Can_Change_The_Reply()
		{
			// Arrange
			var value = Rnd.Str;
			await using var host = await TestHost.StartAsync(r =>
			{
				r.Use(next => async req => await next(req) switch
				{
					Ok<Reply>(var reply) =>
						reply with { Headers = reply.Headers.SetItem("X-Hook", value) },

					Failure f =>
						f
				});
				r.Map("/").Get(_ => Reply.Text("handler"));
			});

			// Act
			var (response, body, _) = await host.SendAsync(Method.Get, "/");

			// Assert
			Assert.Equal("handler", body);
			Assert.Equal(value, Assert.Single(response.Headers.GetValues("X-Hook")));
		}

		[Fact]
		public async Task Hook_Wraps_Sync_Handler()
		{
			// Arrange
			var calls = new ConcurrentQueue<string>();
			var text = Rnd.Str;
			await using var host = await TestHost.StartAsync(r =>
			{
				r.Use(Named(calls, "hook"));
				r.Map("/").Get(_ => Reply.Text(text));
			});

			// Act
			var (_, body, _) = await host.SendAsync(Method.Get, "/");

			// Assert
			Assert.Equal(text, body);
			Assert.Equal(["hook before", "hook after"], calls);
		}

		[Fact]
		public async Task Hook_Failure_Is_Logged_And_Writes_Error_Reply()
		{
			// Arrange
			var message = Rnd.Str;
			await using var host = await TestHost.StartAsync(r =>
			{
				r.Use(_ => _ => R.Fail<Reply>(message).AsTask());
				r.Map("/").Get(_ => Reply.Text("handler"));
			});

			// Act
			var (response, _, _) = await host.SendAsync(Method.Get, "/");

			// Assert
			Assert.Equal(500, (int)response.StatusCode);
			Assert.Equal(ProblemJson, response.Content.Headers.ContentType?.MediaType);
			Assert.Contains(host.Logs, l => l.Message.Contains(message, StringComparison.Ordinal));
		}

		[Fact]
		public async Task Hook_Failure_Kind_Sets_The_Status()
		{
			// Arrange
			await using var host = await TestHost.StartAsync(r =>
			{
				r.Use(_ => _ => R.Fail(Rnd.Str).WithKind(HttpKind.Forbidden).AsTask<Reply>());
				r.Map("/").Get(_ => Reply.Text("handler"));
			});

			// Act
			var (response, _, _) = await host.SendAsync(Method.Get, "/");

			// Assert
			Assert.Equal(403, (int)response.StatusCode);
		}

		[Fact]
		public async Task Throwing_Hook_Is_Logged_And_Does_Not_Escape_The_Adapter()
		{
			// Arrange
			var message = Rnd.Str;
			await using var host = await TestHost.StartAsync(r =>
			{
				r.Use(_ => _ => throw new HookException(message));
				r.Map("/").Get(_ => Reply.Text("handler"));
			});

			// Act
			var (response, body, done) = await host.SendAsync(Method.Get, "/");

			// Assert
			Assert.Equal(500, (int)response.StatusCode);
			Assert.Null(done.Exception);
			Assert.DoesNotContain(message, body, StringComparison.Ordinal);
			var log = Assert.Single(host.Logs, l => l.Exception is HookException);
			Assert.Equal("An exception occurred while handling the request.", log.Message);
		}

		[Fact]
		public async Task Hook_Throwing_After_Await_Is_Logged_And_Does_Not_Escape_The_Adapter()
		{
			// Arrange
			await using var host = await TestHost.StartAsync(r =>
			{
				r.Use(next => async req =>
				{
					_ = await next(req);
					throw new HookException(Rnd.Str);
				});
				r.Map("/").Get(_ => Reply.Text("handler"));
			});

			// Act
			var (response, _, done) = await host.SendAsync(Method.Get, "/");

			// Assert
			Assert.Equal(500, (int)response.StatusCode);
			Assert.Null(done.Exception);
			_ = Assert.Single(host.Logs, l => l.Exception is HookException);
		}

		[Theory]
		[InlineData("/missing")]
		[InlineData("/admin/missing")]
		public async Task Only_Router_Hooks_Run_For_Not_Found(string path)
		{
			// Arrange
			var calls = new ConcurrentQueue<string>();
			await using var host = await TestHost.StartAsync(r =>
			{
				r.Use(Named(calls, "first")).Use(Named(calls, "second"));
				r.Group("/admin").Use(Named(calls, "group")).Map("/").Get(Recording(calls));
			});

			// Act
			var (response, _, _) = await host.SendAsync(Method.Get, path);

			// Assert
			Assert.Equal(404, (int)response.StatusCode);
			Assert.Equal(ProblemJson, response.Content.Headers.ContentType?.MediaType);
			Assert.Equal(["first before", "second before", "second after", "first after"], calls);
		}

		[Fact]
		public async Task Only_Router_Hooks_Run_For_Method_Not_Allowed()
		{
			// Arrange
			var calls = new ConcurrentQueue<string>();
			await using var host = await TestHost.StartAsync(r =>
			{
				r.Use(Named(calls, "router"));
				r.Map("/").Use(Named(calls, "route")).Get(Recording(calls)).Put(Recording(calls));
			});

			// Act
			var (response, _, _) = await host.SendAsync(Method.Post, "/");

			// Assert
			Assert.Equal(405, (int)response.StatusCode);
			Assert.Equal(["GET", "HEAD", "PUT"], response.Content.Headers.Allow.Order());
			Assert.Equal(["router before", "router after"], calls);
		}

		[Theory]
		[InlineData("GET", "/missing", 404)]
		[InlineData("POST", "/admin", 405)]
		public async Task Group_And_Route_Hooks_Alone_Do_Not_Run_For_Unmatched_Request(string method, string path, int expected)
		{
			// Arrange
			var calls = new ConcurrentQueue<string>();
			await using var host = await TestHost.StartAsync(r =>
				r.Group("/admin").Use(Named(calls, "group")).Map("/").Use(Named(calls, "route")).Get(Recording(calls))
			);

			// Act
			var (response, _, _) = await host.SendAsync(Method.Wrap(method), path);

			// Assert
			Assert.Equal(expected, (int)response.StatusCode);
			Assert.Empty(calls);
		}

		[Theory]
		[InlineData("GET", "/missing", 404)]
		[InlineData("POST", "/", 405)]
		public async Task Router_Hook_Can_Replace_Unmatched_Reply(string method, string path, int expected)
		{
			// Arrange
			var text = Rnd.Str;
			await using var host = await TestHost.StartAsync(r =>
			{
				r.Use(next => async req => await next(req) is Ok<Reply>(ProblemReply p)
					? new TextReply(text) { Status = p.Status }
					: Reply.Text("not a problem"));
				r.Map("/").Get(_ => Reply.Text("handler"));
			});

			// Act
			var (response, body, _) = await host.SendAsync(Method.Wrap(method), path);

			// Assert
			Assert.Equal(expected, (int)response.StatusCode);
			Assert.Equal(text, body);
		}

		[Fact]
		public async Task Router_Hook_Can_Refuse_Unmatched_Request()
		{
			// Arrange
			await using var host = await TestHost.StartAsync(r =>
			{
				r.Use(_ => _ => Reply.Error(R.Fail(Rnd.Str).WithKind(HttpKind.Unauthorised)).AsTask());
				r.Map("/").Get(_ => Reply.Text("handler"));
			});

			// Act
			var (response, _, _) = await host.SendAsync(Method.Get, "/missing");

			// Assert
			Assert.Equal(401, (int)response.StatusCode);
		}

		[Fact]
		public async Task Router_Hook_Runs_For_Request_Outside_Base_Path()
		{
			// Arrange
			var calls = new ConcurrentQueue<string>();
			await using var host = await TestHost.StartAsync(r =>
			{
				r.Base("/api").Use(Named(calls, "router"));
				r.Map("/").Get(Recording(calls));
			});

			// Act
			var (response, _, _) = await host.SendAsync(Method.Get, "/elsewhere");

			// Assert
			Assert.Equal(404, (int)response.StatusCode);
			Assert.Equal(["router before", "router after"], calls);
		}

		[Fact]
		public async Task Router_Hook_Throwing_For_Unmatched_Request_Is_Logged_And_Does_Not_Escape_The_Adapter()
		{
			// Arrange
			await using var host = await TestHost.StartAsync(r =>
				r.Use(_ => _ => throw new HookException(Rnd.Str))
			);

			// Act
			var (response, _, done) = await host.SendAsync(Method.Get, "/missing");

			// Assert
			Assert.Equal(500, (int)response.StatusCode);
			Assert.Null(done.Exception);
			_ = Assert.Single(host.Logs, l => l.Exception is HookException);
		}

		[Fact]
		public async Task Head_For_Unmatched_Request_Runs_Router_Hooks_And_Writes_No_Body()
		{
			// Arrange
			var calls = new ConcurrentQueue<string>();
			await using var host = await TestHost.StartAsync(r => r.Use(Named(calls, "router")));

			// Act
			var (response, _, done) = await host.SendAsync(Method.Head, "/missing");

			// Assert
			Assert.Equal(404, (int)response.StatusCode);
			Assert.Equal(0, done.BodyBytes);
			Assert.Equal(["router before", "router after"], calls);
		}

		[Fact]
		public async Task Head_Runs_Get_Route_Hooks()
		{
			// Arrange
			var calls = new ConcurrentQueue<string>();
			await using var host = await TestHost.StartAsync(r =>
				r.Map("/").Use(Named(calls, "route")).Get(Recording(calls))
			);

			// Act
			var (response, body, _) = await host.SendAsync(Method.Head, "/");

			// Assert
			Assert.Equal(200, (int)response.StatusCode);
			Assert.Empty(body);
			Assert.Equal(["route before", "handler", "route after"], calls);
		}

		[Fact]
		public async Task Hook_Sees_The_Route_Values()
		{
			// Arrange
			var seen = new ConcurrentQueue<int>();
			await using var host = await TestHost.StartAsync(r =>
			{
				r.Use(next => req =>
				{
					if (req.Route<int>("id") is Ok<int>(var id))
					{
						seen.Enqueue(id);
					}

					return next(req);
				});
				r.Map("/posts/{id:int}").Get(_ => Reply.Text("handler"));
			});

			// Act
			_ = await host.SendAsync(Method.Get, "/posts/42");

			// Assert
			Assert.Equal([42], seen);
		}

		[Fact]
		public async Task Hook_Factory_Gets_Singleton()
		{
			// Arrange
			var text = Rnd.Str;
			await using var host = await TestHost.StartAsync(
				r =>
				{
					r.Use<Prefix>(p => next => async req => await next(req) switch
					{
						Ok<Reply>(var reply) =>
							reply with { Headers = reply.Headers.SetItem("X-Prefix", p.Text) },

						Failure f =>
							f
					});
					r.Map("/").Get(_ => Reply.Text("handler"));
				},
				s => s.AddSingleton(new Prefix(text))
			);

			// Act
			var (response, _, _) = await host.SendAsync(Method.Get, "/");

			// Assert
			Assert.Equal(text, Assert.Single(response.Headers.GetValues("X-Prefix")));
		}

		[Fact]
		public async Task Hook_Factory_With_Scoped_Service_Fails_StartAsync()
		{
			// Arrange
			Task<TestHost> start() => TestHost.StartAsync(
				r =>
				{
					r.Use<Prefix>(_ => next => next);
					r.Map("/").Get(_ => Reply.Text("handler"));
				},
				s => s.AddScoped(_ => new Prefix(Rnd.Str))
			);

			// Act
			var result = await Record.ExceptionAsync(start);

			// Assert
			var ex = Assert.IsType<InvalidOperationException>(result);
			Assert.Equal("GET /: the hook factory failed.", ex.Message);
		}
	}
}
