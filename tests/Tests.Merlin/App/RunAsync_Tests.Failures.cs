// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Text.Json;
using Merlin.Domain;
using Merlin.Replies;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Wrap;
using Wrap.Extensions;
using static Merlin.Replies.Reply_Tests.Error_Tests.Status;

namespace Merlin.App_Tests;

public partial class RunAsync_Tests
{
	public class Failures
	{
		[Fact]
		public async Task Failure_Is_Logged_At_Its_Level()
		{
			// Arrange
			var message = Rnd.Str;
			await using var host = await TestHost.StartAsync(r => r.Map("/").Get(_ => R.Fail(message)));

			// Act
			_ = await host.SendAsync(Method.Get, "/");

			// Assert
			Assert.Contains(host.Logs, l => l.Level == LogLevel.Warning && l.Message == message);
		}

		[Theory]
		[InlineData(HttpKind.BadRequestName, 400)]
		[InlineData(HttpKind.NotFoundName, 404)]
		[InlineData(HttpKind.InternalServerErrorName, 500)]
		public async Task Writes_Error_Reply_With_Status_From_Kind(string kind, int expected)
		{
			// Arrange
			await using var host = await TestHost.StartAsync(r => r.Map("/").Get(_ => R.Fail(Rnd.Str).WithKind(KindOf(kind))));

			// Act
			var (response, body, done) = await host.SendAsync(Method.Get, "/");

			// Assert
			Assert.Equal(expected, (int)response.StatusCode);
			Assert.Equal(ProblemJson, response.Content.Headers.ContentType?.MediaType);
			Assert.Equal(expected, JsonElement.Parse(body).GetProperty("status").GetInt32());
			Assert.Null(done.Exception);
		}

		[Fact]
		public async Task Client_Error_Reply_Includes_Failure_Message_As_Detail()
		{
			// Arrange
			var message = Rnd.Str;
			await using var host = await TestHost.StartAsync(r => r.Map("/").Get(_ => R.Fail(message).WithKind(HttpKind.BadRequest)));

			// Act
			var (_, body, _) = await host.SendAsync(Method.Get, "/");

			// Assert
			Assert.Equal(message, JsonElement.Parse(body).GetProperty("detail").GetString());
		}

		[Fact]
		public async Task Server_Error_Reply_Does_Not_Include_Failure_Message()
		{
			// Arrange
			var message = Rnd.Str;
			await using var host = await TestHost.StartAsync(r => r.Map("/").Get(_ => R.Fail(message)));

			// Act
			var (_, body, _) = await host.SendAsync(Method.Get, "/");

			// Assert
			Assert.DoesNotContain(message, body);
		}

		[Fact]
		public async Task Form_Over_Value_Count_Limit_Is_400_And_Not_Logged_As_Error()
		{
			// Arrange
			// #93: ReadFormAsync throws InvalidDataException past FormOptions.ValueCountLimit (1,024)
			await using var host = await TestHost.StartAsync(r => r.Map("/").Post(
				async req => (await req.Form<TestDto>()).Bind(_ => Reply.Text("ok"))
			));
			var fields = Enumerable.Range(0, 1_025).Select(i => new KeyValuePair<string, string>($"f{i}", "x"));
			var ct = TestContext.Current.CancellationToken;

			// Act
			using var response = await host.Client.PostAsync("/", new FormUrlEncodedContent(fields), ct);
			_ = await host.Completed.ReadAsync(ct);

			// Assert
			Assert.Equal(400, (int)response.StatusCode);
			Assert.DoesNotContain(host.Logs, l => l.Level >= LogLevel.Error);
		}

		[Fact]
		public async Task Json_Over_Max_Body_Size_Is_413_And_Not_Logged_As_Error()
		{
			// Arrange
			await using var host = await TestHost.StartAsync(
				r => r.Map("/").Post(async req => (await req.Json<TestDto>()).Bind(_ => Reply.Text("ok"))),
				setup: a => a.Builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = 10)
			);
			var ct = TestContext.Current.CancellationToken;

			// Act
			using var response = await host.Client.PostAsync("/", JsonContent.Create(new TestDto(Rnd.Int, Rnd.Str)), ct);
			_ = await host.Completed.ReadAsync(ct);

			// Assert
			Assert.Equal(413, (int)response.StatusCode);
			Assert.DoesNotContain(host.Logs, l => l.Level >= LogLevel.Error);
		}

		[Fact]
		public async Task After_Response_Started_Keeps_Response_And_Logs()
		{
			// Arrange
			var partial = Rnd.Str;
			var message = Rnd.Str;
			// a handler can't reach the response, so it is taken from ASP.NET's accessor for the current context
			await using var host = await TestHost.StartAsync(
				r => r.Map("/").Get<IHttpContextAccessor>(accessor => async req =>
				{
					await accessor.HttpContext!.Response.WriteAsync(partial, req.Cancellation);
					return R.Fail(message);
				}),
				services => services.AddHttpContextAccessor()
			);

			// Act
			var (response, body, done) = await host.SendAsync(Method.Get, "/");

			// Assert
			Assert.Equal(200, (int)response.StatusCode);
			Assert.Equal(partial, body);
			Assert.Contains(host.Logs, l => l.Level == LogLevel.Warning && l.Message == message);
			Assert.Null(done.Exception);
		}

		/// <summary>
		/// A reply with a header of its own whose body fails before anything is sent, so the headers are set but the
		/// response hasn't started.
		/// </summary>
		private sealed record class FailingBodyReply : Replies.Reply
		{
			public const string HeaderName = "Cache-Control";

			public FailingBodyReply(string headerValue) : base("text/plain; charset=utf-8") =>
				Headers = Headers.Add(HeaderName, headerValue);

			protected override Task WriteBodyAsync(HttpResponse response, JsonSerializerOptions json, CancellationToken cancellationToken) =>
				throw new InvalidOperationException("The body failed.");
		}

		[Fact]
		public async Task Error_Reply_Does_Not_Keep_Headers_Of_Failed_Reply()
		{
			// Arrange
			var value = Rnd.Str;
			await using var host = await TestHost.StartAsync(r => r.Map("/").Get(_ => new FailingBodyReply(value)));

			// Act
			var (response, body, done) = await host.SendAsync(Method.Get, "/");

			// Assert
			Assert.Equal(500, (int)response.StatusCode);
			Assert.Equal(ProblemJson, response.Content.Headers.ContentType?.MediaType);
			Assert.Equal(500, JsonElement.Parse(body).GetProperty("status").GetInt32());
			Assert.False(response.Headers.Contains(FailingBodyReply.HeaderName));
			Assert.Equal("Merlin", response.Headers.Server.ToString());
			Assert.Null(done.Exception);
		}

		[Fact]
		public async Task Error_Reply_Keeps_Headers_Set_Before_Merlin()
		{
			// Arrange
			const string name = "Access-Control-Allow-Origin";
			var value = Rnd.Str;
			await using var host = await TestHost.StartAsync(
				r => r.Map("/").Get(_ => R.Fail(Rnd.Str)),
				services: TestHost.BeforeMerlin(ctx => ctx.Response.Headers[name] = value)
			);

			// Act
			var (response, _, done) = await host.SendAsync(Method.Get, "/");

			// Assert
			Assert.Equal(500, (int)response.StatusCode);
			Assert.Equal(value, Assert.Single(response.Headers.GetValues(name)));
			Assert.Null(done.Exception);
		}

		[Fact]
		public async Task Error_Reply_Keeps_Headers_Set_Before_Merlin_When_Reply_Fails()
		{
			// Arrange
			const string name = "Access-Control-Allow-Origin";
			var value = Rnd.Str;
			await using var host = await TestHost.StartAsync(
				r => r.Map("/").Get(_ => new FailingBodyReply(Rnd.Str)),
				services: TestHost.BeforeMerlin(ctx => ctx.Response.Headers[name] = value)
			);

			// Act
			var (response, _, done) = await host.SendAsync(Method.Get, "/");

			// Assert
			Assert.Equal(500, (int)response.StatusCode);
			Assert.Equal(value, Assert.Single(response.Headers.GetValues(name)));
			Assert.False(response.Headers.Contains(FailingBodyReply.HeaderName));
			Assert.Null(done.Exception);
		}

		// removing the failed reply's headers by name would lose a middleware header it had replaced, such as CORS's
		// "Vary: Origin" (#115)
		[Fact]
		public async Task Error_Reply_Restores_Header_Set_Before_Merlin_That_Failed_Reply_Replaced()
		{
			// Arrange
			var value = Rnd.Str;
			await using var host = await TestHost.StartAsync(
				r => r.Map("/").Get(_ => new FailingBodyReply(Rnd.Str)),
				services: TestHost.BeforeMerlin(ctx => ctx.Response.Headers[FailingBodyReply.HeaderName] = value)
			);

			// Act
			var (response, _, done) = await host.SendAsync(Method.Get, "/");

			// Assert
			Assert.Equal(500, (int)response.StatusCode);
			Assert.Equal(value, Assert.Single(response.Headers.GetValues(FailingBodyReply.HeaderName)));
			Assert.Null(done.Exception);
		}

		// a reply adds its cookies to middleware's (#185), so the error reply must drop the one and keep the other
		[Fact]
		public async Task Error_Reply_Keeps_Only_Cookie_Set_Before_Merlin_When_Reply_Fails()
		{
			// Arrange
			var value = $"a={Rnd.Str}";
			var failing = new FailingBodyReply(Rnd.Str);
			await using var host = await TestHost.StartAsync(
				r => r.Map("/").Get(_ => failing with { Headers = failing.Headers.Add("Set-Cookie", $"b={Rnd.Str}") }),
				services: TestHost.BeforeMerlin(ctx => ctx.Response.Headers.SetCookie = value)
			);

			// Act
			var (response, _, done) = await host.SendAsync(Method.Get, "/");

			// Assert
			Assert.Equal(500, (int)response.StatusCode);
			Assert.Equal(value, Assert.Single(response.Headers.GetValues("Set-Cookie")));
			Assert.Null(done.Exception);
		}

		/// <summary>
		/// A reply whose body writes some bytes without flushing them, then fails, as a JSON converter that throws part
		/// way through would.
		/// </summary>
		private sealed record class PartialBodyReply : Replies.Reply
		{
			public PartialBodyReply() : base("application/json") { }

			protected override Task WriteBodyAsync(HttpResponse response, JsonSerializerOptions json, CancellationToken cancellationToken)
			{
				var written = System.Text.Encoding.UTF8.GetBytes("{\"partial\":", response.BodyWriter.GetSpan(16));
				response.BodyWriter.Advance(written);
				throw new InvalidOperationException("The body failed part way through.");
			}
		}

		[Fact]
		public async Task Failed_Reply_With_Unflushed_Body_Aborts_Request_And_Logs()
		{
			// Arrange
			await using var host = await TestHost.StartAsync(r => r.Map("/").Get(_ => new PartialBodyReply()));

			// Act
			var result = await Record.ExceptionAsync(() => host.Client.GetAsync("/", TestContext.Current.CancellationToken));
			var done = await host.Completed.ReadAsync(TestContext.Current.CancellationToken);

			// Assert
			Assert.IsType<HttpRequestException>(result);
			Assert.Contains(host.Logs, l => l.Level == LogLevel.Error && l.Message == "Error writing response body.");
			Assert.Null(done.Exception);
		}
	}
}
