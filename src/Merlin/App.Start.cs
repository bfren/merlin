// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.Threading.Tasks;
using Merlin.Routes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Hosting;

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
	public Task StartAsync()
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
		Router.Lock(web.Services, Builder.Services);

		// add ASP.NET Core middleware from Use(), in the order it was added
		foreach (var b in middlewareBuilders)
		{
			b(web);
		}

		// add Merlin's request handler
		web.Run(CreateAdapter(web.Logger));

		// run app
		return web.RunAsync();
	}
}
