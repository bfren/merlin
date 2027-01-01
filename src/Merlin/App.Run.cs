// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.Linq;
using System.Threading.Tasks;
using Merlin.Routes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Merlin;

public sealed partial class App
{
	private bool started;

	/// <summary>
	/// Build the host (validating service registrations), resolve each route's handler and lock the routes,
	/// add the middleware from <see cref="Use(Action{IApplicationBuilder})"/>, and start handling requests.
	/// </summary>
	/// <returns>A task that completes when the application shuts down.</returns>
	/// <exception cref="InvalidOperationException">The app has already been started, an endpoint class could not be resolved
	/// (e.g. it is not registered as a singleton), or <see cref="Use(Action{IApplicationBuilder})"/> was called while the app was starting.</exception>
	/// <exception cref="System.IO.IOException">An address the app should listen on is already in use.</exception>
	public Task RunAsync() =>
		CreateWebApp().RunAsync();

	/// <summary>
	/// Start the app as <see cref="RunAsync"/> does, but return once it is listening and not when it shuts down,
	/// e.g. for a test.
	/// </summary>
	/// <remarks>
	/// The app runs only while the process does, so a program that ends with this stops straight away:
	/// use <see cref="RunAsync"/> there.
	/// </remarks>
	/// <returns>The running app, once it is listening for requests: dispose it to stop it.</returns>
	/// <exception cref="InvalidOperationException">The app has already been started, an endpoint class could not be resolved
	/// (e.g. it is not registered as a singleton), or <see cref="Use(Action{IApplicationBuilder})"/> was called while the app was starting.</exception>
	/// <exception cref="System.IO.IOException">An address the app should listen on is already in use.</exception>
	public async Task<Running> StartAsync()
	{
		var web = CreateWebApp();
		try
		{
			await web.StartAsync();
			return new(web);
		}
		catch
		{
			await web.DisposeAsync();
			throw;
		}
	}

	/// <summary>
	/// Build the host and set it up to handle requests, without starting it: everything <see cref="RunAsync"/> and
	/// <see cref="StartAsync"/> share.
	/// </summary>
	/// <returns>The host, ready to start.</returns>
	/// <exception cref="InvalidOperationException">The app has already been started, an endpoint class could not be resolved
	/// (e.g. it is not registered as a singleton), or <see cref="Use(Action{IApplicationBuilder})"/> was called while the app was starting.</exception>
	private WebApplication CreateWebApp()
	{
		// may as well check though it would be an odd thing to do!
		if (started)
		{
			throw new InvalidOperationException("You can only start the application once.");
		}

		// stops any more middleware being added with Use(), and a start that fails part way from being retried
		started = true;

		// validate services on build, so a registration with a missing dependency stops the app starting
		_ = Builder.Host.UseDefaultServiceProvider(opt =>
		{
			opt.ValidateScopes = true;
			opt.ValidateOnBuild = true;
		});

		// build application and lock routes (no mapping once the application has started) -
		// locking routes also resolves endpoint classes, so each route has a Handler or a HandlerAsync
		var web = Builder.Build();
		try
		{
			Router.Lock(web.Services, Builder.Services);

			// a category of its own, so the routes can be turned on without the rest of the debug log
			var log = web.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Merlin.Routes");
			foreach (var (method, template) in Router.Mapped)
			{
				LogRoute(log, method.Value, template);
			}

			// the router and static files ignore repeated slashes but StartsWithSegments doesn't, so //private would get
			// past middleware that refuses /private: tidy the path before any middleware sees it (#253)
			_ = web.Use(static (HttpContext ctx, RequestDelegate next) =>
			{
				ctx.Request.Path = JoinSlashes(ctx.Request.Path);
				return next(ctx);
			});

			// add ASP.NET Core middleware from Use(), in the order it was added
			foreach (var b in middlewareBuilders)
			{
				b(web);
			}

			// add Merlin's request handler
			web.Run(CreateAdapter(web.Logger));

			return web;
		}
		catch
		{
			// nothing else has the app yet, so dispose it here, or services made while setting it up are never disposed
			((IDisposable)web).Dispose();
			throw;
		}
	}

	/// <summary>
	/// Replace each run of slashes in a path with one.
	/// </summary>
	/// <param name="path">Request path.</param>
	/// <returns>The path, which is <paramref name="path"/> itself if it has no repeated slashes.</returns>
	private static PathString JoinSlashes(PathString path)
	{
		while (path.Value is { } value && value.Contains("//", StringComparison.Ordinal))
		{
			path = new(value.Replace("//", "/", StringComparison.Ordinal));
		}

		return path;
	}

	/// <summary>
	/// Log a route at debug level.
	/// </summary>
	/// <param name="logger">Logger for the routes.</param>
	/// <param name="method">HTTP method.</param>
	/// <param name="template">Route template, with its base path and group.</param>
	[LoggerMessage(Level = LogLevel.Debug, Message = "{Method} {Template}")]
	private static partial void LogRoute(ILogger logger, string method, string template);

	/// <summary>
	/// An app that is listening for requests, until it is disposed.
	/// </summary>
	public sealed class Running : IAsyncDisposable
	{
		private readonly WebApplication web;

		private bool disposed;

		/// <summary>
		/// Gets the first address the app is listening on, with the port it was given if it asked for port <c>0</c>.
		/// </summary>
		/// <remarks>
		/// An app that listens on every address, such as <c>http://*:0</c>, has <c>[::]</c> or <c>0.0.0.0</c> here, which
		/// <see cref="System.Net.Http.HttpClient"/> can't connect to: for a test, listen on <c>http://127.0.0.1:0</c>.
		/// </remarks>
		public Uri Address { get; }

		/// <summary>
		/// Wrap a host that has been started.
		/// </summary>
		/// <param name="web">Host, which is stopped and disposed with this.</param>
		internal Running(WebApplication web) =>
			(this.web, Address) = (web, new(web.Urls.First()));

		/// <summary>
		/// Stop the app, wait for its background services to stop, then dispose it and its services.
		/// </summary>
		/// <returns>A task that completes when the app has stopped and been disposed, or straight away if this has already
		/// been called.</returns>
		public async ValueTask DisposeAsync()
		{
			if (disposed)
			{
				return;
			}
			disposed = true;

			await using (web)
			{
				await web.StopAsync();
			}
		}
	}
}
