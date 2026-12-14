// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using System.Threading.Tasks;
using Merlin.Routes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Hosting;

namespace Merlin;

/// <summary>
/// A Merlin application: builds a Kestrel host, holds the <see cref="Routes.Router"/> and JSON options,
/// and dispatches each request to the handler of the route it matches.
/// </summary>
public sealed partial class App
{
	private bool started;

	/// <summary>
	/// Gets the underlying ASP.NET Core builder - use it to configure hosting (ports, logging, services)
	/// before calling <see cref="StartAsync"/>.
	/// </summary>
	/// <remarks>
	/// Merlin sets some of the builder up itself, so don't change these, or Merlin may not work as documented:
	/// <list type="bullet">
	/// <item><description>Kestrel's <c>AddServerHeader</c> is turned off (in the constructor), so replies carry only <c>Server: Merlin</c>.</description></item>
	/// <item><description><see cref="StartAsync"/> turns on <c>ValidateScopes</c> and <c>ValidateOnBuild</c>, which keep endpoint classes singletons.</description></item>
	/// <item><description><see cref="StartAsync"/> calls <c>Build()</c>, so don't call it yourself; add middleware with <see cref="Use(Action{IApplicationBuilder})"/>.</description></item>
	/// </list>
	/// </remarks>
	public WebApplicationBuilder Builder { get; }

	/// <summary>
	/// Gets the route table - map every route before calling <see cref="StartAsync"/>.
	/// </summary>
	public Router Router { get; }

	/// <summary>
	/// Gets the JSON options passed to every request, combining the application's source-generated resolvers with Merlin's own.
	/// </summary>
	internal JsonSerializerOptions Json { get; }

	/// <summary>
	/// Create a Merlin application.
	/// </summary>
	/// <param name="args">Command-line arguments, passed to the ASP.NET Core builder.</param>
	/// <param name="json">Source-generated JSON type resolvers (e.g. <c>AppJson.Default</c>) for every type the application reads or writes as JSON.</param>
	public App(string[] args, params IJsonTypeInfoResolver[] json)
	{
		Builder = WebApplication.CreateSlimBuilder(args);
		// replies set Server: Merlin; this stops Kestrel's own rejections (e.g. 400 with no Host) sending Server: Kestrel
		_ = Builder.WebHost.ConfigureKestrel(o => o.AddServerHeader = false);

		Json = new()
		{
			NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString,
			PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
			PropertyNameCaseInsensitive = true,
			TypeInfoResolver = JsonTypeInfoResolver.Combine([.. json, Merlin.Json.Default])
		};

		Router = new();
	}

	/// <summary>
	/// Build the host (validating service registrations), resolve each route's handler and lock the routes,
	/// add the middleware from <see cref="Use(Action{IApplicationBuilder})"/>, and start handling requests.
	/// </summary>
	/// <returns>A task that completes when the application shuts down.</returns>
	/// <exception cref="InvalidOperationException">The app has already been started, an endpoint class could not be resolved
	/// (e.g. it is not registered as a singleton), or <see cref="Use(Action{IApplicationBuilder})"/> was called while the app was starting.</exception>
	public Task StartAsync()
	{
		// may as well check though it would be an odd thing to do!
		if (started)
		{
			throw new InvalidOperationException("You can only start the application once.");
		}

		// stops any more middleware being added with Use()
		started = true;

		// validate services on build
		_ = Builder.Host.UseDefaultServiceProvider(opt =>
		{
			opt.ValidateScopes = true;
			opt.ValidateOnBuild = true;
		});

		// build application and lock routes (no mapping once the application has started) -
		// locking routes also resolves endpoint classes, so each route has a Handler or a HandlerAsync
		var web = Builder.Build();
		Router.Lock(web.Services, Builder.Services);

		// add ASP.NET Core middleware from Use(), in the order it was added
		foreach (var b in middlewareBuilders)
		{
			b(web);
		}

		// add Merlin's request handler
		web.Run(ctx => Adapter(ctx, web.Logger));

		// run app
		return web.RunAsync();
	}
}
