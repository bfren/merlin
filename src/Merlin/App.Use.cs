// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.Collections.Generic;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace Merlin;

public sealed partial class App
{
	private readonly List<Action<IApplicationBuilder>> middlewareBuilders =
		[];

	/// <summary>
	/// Add ASP.NET Core middleware (e.g. <c>app.Use(b => b.UseCors())</c>) that runs on every request before Merlin.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Repeated slashes in the request's path are already one slash when middleware runs, so <c>//private</c> is
	/// <c>/private</c> to middleware, static files and routes alike.
	/// </para>
	/// <para>
	/// Middleware runs in the order it is added, before Merlin matches the route, so it runs for every request,
	/// including those Merlin answers with 404 or 405. The router's hooks (<see cref="Routes.Router.Use(Domain.Hook)"/>) run for those too,
	/// but after matching; a group's or a route's run only for matched routes.
	/// Merlin answers every request, so middleware added after it would never run: to do work after Merlin, await <c>next</c>.
	/// The builder passed to <paramref name="use"/> is the app itself, but endpoints mapped on it (e.g. <c>MapGet</c>) never run:
	/// Merlin answers their requests too, with 404 if no route matches.
	/// </para>
	/// <para>
	/// <paramref name="use"/> is called once, when the app starts. An exception thrown by the middleware it adds is not
	/// logged by Merlin or turned into an error reply: ASP.NET Core handles it.
	/// </para>
	/// </remarks>
	/// <param name="use">Adds the middleware to the app's pipeline, called once when the app starts.</param>
	/// <returns>This app, so calls can be chained.</returns>
	/// <exception cref="InvalidOperationException"><see cref="RunAsync"/> or <see cref="StartAsync"/> has been
	/// called.</exception>
	public App Use(Action<IApplicationBuilder> use)
	{
		EnsureNotStarted();

		middlewareBuilders.Add(use);
		return this;
	}

	/// <summary>
	/// Add ASP.NET Core middleware and the services it needs (e.g. <c>app.Use(s => s.AddCors(), b => b.UseCors())</c>),
	/// so the middleware runs on every request before Merlin.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <paramref name="add"/> is called straight away, so its services are registered in the order the code runs, among the
	/// app's other registrations, and can also be used by endpoint classes. <paramref name="use"/> is kept and called when the
	/// app starts, in the order added, as for <see cref="Use(Action{IApplicationBuilder})"/>, which describes how the middleware runs.
	/// </para>
	/// <para>
	/// An exception thrown by <paramref name="add"/> is thrown by this method; one thrown by <paramref name="use"/> stops the app starting.
	/// </para>
	/// </remarks>
	/// <param name="add">Adds the services the middleware needs, called straight away.</param>
	/// <param name="use">Adds the middleware to the app's pipeline, called once when the app starts.</param>
	/// <returns>This app, so calls can be chained.</returns>
	/// <exception cref="InvalidOperationException"><see cref="RunAsync"/> or <see cref="StartAsync"/> has been
	/// called.</exception>
	public App Use(Action<IServiceCollection> add, Action<IApplicationBuilder> use)
	{
		EnsureNotStarted();

		// call here so services are resolved in the order in which they are registered
		add(Builder.Services);

		return Use(use);
	}

	private void EnsureNotStarted()
	{
		if (started)
		{
			throw new InvalidOperationException("You must add middleware before starting the App.");
		}
	}
}
