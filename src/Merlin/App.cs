// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using System.Threading.Tasks;
using Merlin.Routes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Merlin;

/// <summary>
/// A Merlin application: builds a Kestrel host, holds the <see cref="Routes.Router"/> and JSON options,
/// and dispatches each request to the handler of the route it matches.
/// </summary>
public sealed partial class App
{
	/// <summary>
	/// Gets the underlying ASP.NET Core builder - use it to configure hosting (ports, logging, services)
	/// before calling <see cref="StartAsync"/>.
	/// </summary>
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
	/// Register a class as a singleton, so an endpoint class route (e.g. <c>Get&lt;T&gt;(e => e.Get)</c>) can resolve it.
	/// </summary>
	/// <remarks>
	/// The same as <c>Builder.Services.AddSingleton&lt;T&gt;()</c>. Endpoint classes are resolved once, at startup, so they must be singletons.
	/// </remarks>
	/// <typeparam name="T">Service type, created by the container from its public constructor.</typeparam>
	/// <returns>The application's service collection, to add more services.</returns>
	public IServiceCollection Register<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] T>()
		where T : class =>
		Builder.Services
			.AddSingleton<T>();

	/// <summary>
	/// Register an implementation of a service as a singleton, so an endpoint class route can resolve it.
	/// </summary>
	/// <remarks>
	/// The same as <c>Builder.Services.AddSingleton&lt;TService, TImplementation&gt;()</c>. Endpoint classes are resolved once, at startup, so they must be singletons.
	/// </remarks>
	/// <typeparam name="TService">Service type that routes resolve, e.g. an interface.</typeparam>
	/// <typeparam name="TImplementation">Implementation type, created by the container from its public constructor.</typeparam>
	/// <returns>The application's service collection, to add more services.</returns>
	public IServiceCollection Register<TService, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TImplementation>()
		where TService : class
		where TImplementation : class, TService =>
		Register<TImplementation>()
			.AddSingleton<TService, TImplementation>(s => s.GetRequiredService<TImplementation>());

	/// <summary>
	/// Build the host (validating service registrations), resolve each route's handler and lock the routes,
	/// and start handling requests.
	/// </summary>
	/// <returns>A task that completes when the application shuts down.</returns>
	/// <exception cref="System.InvalidOperationException">An endpoint class could not be resolved, e.g. it is not registered as a singleton.</exception>
	public Task StartAsync()
	{
		// validate services on build
		_ = Builder.Host.UseDefaultServiceProvider(opt =>
		{
			opt.ValidateScopes = true;
			opt.ValidateOnBuild = true;
		});

		// build application and lock routes (no mapping once the application has started) -
		// locking routes also resolves endpoint classes, so each route has a Handler or a HandlerAsync
		var app = Builder.Build();
		Router.Lock(app.Services, Builder.Services);

		// add request handler middleware
		app.Run(ctx => Adapter(ctx, app.Logger));

		// run app
		return app.RunAsync();
	}
}
