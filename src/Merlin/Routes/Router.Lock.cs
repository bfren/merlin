// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using Merlin.Domain;
using Microsoft.Extensions.DependencyInjection;

namespace Merlin.Routes;

public sealed partial class Router
{
	private bool locked;

	/// <summary>
	/// Throw if routes have been locked.
	/// </summary>
	/// <exception cref="InvalidOperationException">The router is locked.</exception>
	internal void EnsureUnlocked()
	{
		if (locked)
		{
			throw new InvalidOperationException("Routes are locked - add all routes before the app starts.");
		}
	}

	/// <summary>
	/// Resolve every route's handler to a <see cref="Handler"/> or a <see cref="HandlerAsync"/> (calling each route's <see cref="HandlerFactory"/> once)
	/// and wrap it with the route's hooks, wrap the reply to unmatched requests with the router's hooks, then prevent any more routes or hooks being added.
	/// </summary>
	/// <param name="provider">The application's root service provider.</param>
	/// <param name="services">The application's service registrations, used to check that handler and hook factories only resolve singletons.</param>
	/// <exception cref="InvalidOperationException">The router is already locked, or a handler or hook factory failed (including resolving a service that is not a singleton).</exception>
	internal void Lock(IServiceProvider provider, IServiceCollection services)
	{
		EnsureUnlocked();

		var container = new Container(provider, services);
		foreach (var (method, root) in tries)
		{
			Resolve(method, root, container);
		}

		Unmatched = ResolveUnmatched(container);

		locked = true;
	}
}
