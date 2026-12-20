// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Collections.Concurrent;
using System.Net.Sockets;
using System.Text;
using System.Threading.Channels;
using Merlin.Domain;
using Merlin.Routes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Merlin.App_Tests;

/// <summary>
/// Runs a real <see cref="App"/> on Kestrel, on a free loopback port, so the adapter in
/// <see cref="App.RunAsync"/> is tested without changing it. Records what is logged and,
/// for each request, how many body bytes the adapter wrote and whether it threw.
/// </summary>
internal sealed class TestHost : IAsyncDisposable
{
	public sealed record class LogEntry(string Category, LogLevel Level, string Message, Exception? Exception);

	/// <summary>
	/// What the server saw of a request once the adapter had finished with it.
	/// </summary>
	public sealed record class Done(string Method, string Path, long BodyBytes, bool Aborted, Exception? Exception);

	private readonly Task run;

	private readonly IHostApplicationLifetime lifetime;

	public App App { get; }

	public HttpClient Client { get; }

	public ConcurrentQueue<LogEntry> Logs { get; }

	/// <summary>
	/// One item per request, written after the adapter returns (or throws).
	/// </summary>
	public ChannelReader<Done> Completed { get; }

	private TestHost(App app, Task run, IHostApplicationLifetime lifetime, Uri address, ConcurrentQueue<LogEntry> logs, ChannelReader<Done> completed) =>
		(App, this.run, this.lifetime, Client, Logs, Completed) = (app, run, lifetime, new() { BaseAddress = address }, logs, completed);

	/// <summary>
	/// Create an app with <see cref="Replies.TestJson"/>, add any services, set it up, map its routes and start it.
	/// </summary>
	public static async Task<TestHost> StartAsync(Action<Router> map, Action<IServiceCollection>? services = null, Action<App>? setup = null)
	{
		var app = new App([], Replies.TestJson.Default);
		app.Builder.WebHost.UseUrls("http://127.0.0.1:0");

		var logs = new ConcurrentQueue<LogEntry>();
		app.Builder.Logging.ClearProviders().SetMinimumLevel(LogLevel.Trace).AddProvider(new LogProvider(logs));

		var completed = Channel.CreateUnbounded<Done>();
		app.Builder.Services.AddSingleton<IStartupFilter>(new Recorder(completed.Writer));

		var started = new TaskCompletionSource<(Uri, IHostApplicationLifetime)>(TaskCreationOptions.RunContinuationsAsynchronously);
		app.Builder.Services.AddHostedService(sp => new Started(sp, started));

		services?.Invoke(app.Builder.Services);
		setup?.Invoke(app);
		map(app.Router);
		var run = app.RunAsync();

		// surface a startup exception rather than waiting forever
		await Task.WhenAny(started.Task, run);
		if (run.IsCompleted)
		{
			await run;
			throw new InvalidOperationException("App stopped before it started.");
		}

		var (address, lifetime) = await started.Task;
		return new(app, run, lifetime, address, logs, completed.Reader);
	}

	/// <summary>
	/// Send a request and wait until the adapter has finished with it.
	/// </summary>
	public Task<(HttpResponseMessage Response, string Body, Done Done)> SendAsync(Method method, string path) =>
		SendAsync(new(new HttpMethod(method.Value), path));

	/// <summary>
	/// Send <paramref name="request"/> (e.g. with headers set) and wait until the adapter has finished with it.
	/// </summary>
	public async Task<(HttpResponseMessage Response, string Body, Done Done)> SendAsync(HttpRequestMessage request)
	{
		var ct = TestContext.Current.CancellationToken;
		var response = await Client.SendAsync(request, ct);
		var body = await response.Content.ReadAsStringAsync(ct);
		var done = await Completed.ReadAsync(ct);
		return (response, body, done);
	}

	/// <summary>
	/// Write <paramref name="request"/> to the server as it is and return the whole response, for requests
	/// <see cref="HttpClient"/> would change. Doesn't wait for the adapter, which may never see the request.
	/// </summary>
	public async Task<string> SendRawAsync(string request)
	{
		var ct = TestContext.Current.CancellationToken;
		using var tcp = new TcpClient();
		await tcp.ConnectAsync(Client.BaseAddress!.Host, Client.BaseAddress.Port, ct);
		await using var stream = tcp.GetStream();
		await stream.WriteAsync(Encoding.ASCII.GetBytes(request), ct);
		return await new StreamReader(stream).ReadToEndAsync(ct);
	}

	public async ValueTask DisposeAsync()
	{
		Client.Dispose();
		lifetime.StopApplication();
		await run;
	}

	/// <summary>
	/// Wraps the app's pipeline to count body bytes and report each request when it is done.
	/// </summary>
	private sealed class Recorder(ChannelWriter<Done> done) : IStartupFilter
	{
		public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) =>
			app =>
			{
				app.Use(async (ctx, inner) =>
				{
					var body = new CountingStream(ctx.Response.Body);
					ctx.Response.Body = body;
					Exception? exception = null;
					try
					{
						await inner(ctx);
					}
					catch (Exception e)
					{
						exception = e;
						throw;
					}
					finally
					{
						done.TryWrite(new(ctx.Request.Method, ctx.Request.Path, body.Count, ctx.RequestAborted.IsCancellationRequested, exception));
					}
				});
				next(app);
			};
	}

	/// <summary>
	/// Completes <paramref name="started"/> with the bound address once the server is listening.
	/// </summary>
	private sealed class Started(IServiceProvider sp, TaskCompletionSource<(Uri, IHostApplicationLifetime)> started) : IHostedService
	{
		public Task StartAsync(CancellationToken cancellationToken)
		{
			var lifetime = sp.GetRequiredService<IHostApplicationLifetime>();
			_ = lifetime.ApplicationStarted.Register(() =>
			{
				var address = sp.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
				_ = started.TrySetResult((new(address), lifetime));
			});
			return Task.CompletedTask;
		}

		public Task StopAsync(CancellationToken cancellationToken) =>
			Task.CompletedTask;
	}

	private sealed class CountingStream(Stream inner) : Stream
	{
		public long Count { get; private set; }

		public override bool CanRead => false;
		public override bool CanSeek => false;
		public override bool CanWrite => true;
		public override long Length => throw new NotSupportedException();
		public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

		public override void Flush() => inner.Flush();
		public override Task FlushAsync(CancellationToken cancellationToken) => inner.FlushAsync(cancellationToken);
		public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
		public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
		public override void SetLength(long value) => throw new NotSupportedException();

		public override void Write(byte[] buffer, int offset, int count)
		{
			Count += count;
			inner.Write(buffer, offset, count);
		}

		public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
		{
			Count += buffer.Length;
			return inner.WriteAsync(buffer, cancellationToken);
		}

		public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
			WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
	}

	/// <summary>
	/// Register middleware that runs <paramref name="before"/> on each request just before Merlin's adapter, as an app's
	/// own middleware would (e.g. to set a CORS header or replace the response body). Pass it as
	/// <see cref="StartAsync"/>'s <c>services</c>.
	/// </summary>
	/// <param name="before">Run on each request's context before Merlin handles it.</param>
	/// <returns>A function that registers the middleware.</returns>
	public static Action<IServiceCollection> BeforeMerlin(Action<HttpContext> before) =>
		services => services.AddSingleton<IStartupFilter>(new Before(before));

	private sealed class Before(Action<HttpContext> before) : IStartupFilter
	{
		public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) =>
			app =>
			{
				app.Use((ctx, inner) =>
				{
					before(ctx);
					return inner(ctx);
				});
				next(app);
			};
	}

	/// <summary>
	/// Register middleware that runs <paramref name="after"/> on each request once Merlin has finished with it, as an app's
	/// own middleware would after calling <c>next</c> (e.g. to log who made the request). Pass it as
	/// <see cref="StartAsync"/>'s <c>services</c>.
	/// </summary>
	/// <param name="after">Run on each request's context after Merlin has handled it.</param>
	/// <returns>A function that registers the middleware.</returns>
	public static Action<IServiceCollection> AfterMerlin(Action<HttpContext> after) =>
		services => services.AddSingleton<IStartupFilter>(new After(after));

	private sealed class After(Action<HttpContext> after) : IStartupFilter
	{
		public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) =>
			app =>
			{
				app.Use(async (ctx, inner) =>
				{
					await inner(ctx);
					after(ctx);
				});
				next(app);
			};
	}

	private sealed class LogProvider(ConcurrentQueue<LogEntry> logs) : ILoggerProvider
	{
		public ILogger CreateLogger(string categoryName) =>
			new Logger(categoryName, logs);

		public void Dispose() { }

		private sealed class Logger(string category, ConcurrentQueue<LogEntry> logs) : ILogger
		{
			public IDisposable? BeginScope<TState>(TState state) where TState : notnull =>
				null;

			public bool IsEnabled(LogLevel logLevel) =>
				true;

			public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
				logs.Enqueue(new(category, logLevel, formatter(state, exception), exception));
		}
	}
}

/// <summary>
/// Makes an <see cref="App"/> for tests that start it themselves.
/// </summary>
internal static class TestApp
{
	/// <summary>
	/// Create an app that will listen on a free loopback port, and logs nothing.
	/// </summary>
	public static App Create() =>
		Create("http://127.0.0.1:0");

	/// <summary>
	/// Create an app that will listen on <paramref name="urls"/>, and logs nothing.
	/// </summary>
	public static App Create(string urls)
	{
		var app = new App(["--urls", urls]);
		app.Builder.Logging.ClearProviders();
		return app;
	}
}
