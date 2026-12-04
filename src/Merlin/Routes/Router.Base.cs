// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using Wrap;

namespace Merlin.Routes;

public sealed partial class Router
{
	/// <summary>
	/// Must always end with a trailing slash.
	/// </summary>
	private Maybe<string> basePath;

	/// <summary>
	/// Set a path prefix for every route, e.g. <c>/api</c>, added before any group prefix - call it once, before mapping any route.
	/// </summary>
	/// <remarks>
	/// Without it the base path is <c>/</c>, fixed when the first route is mapped, so it can't then be set.
	/// A group made before this is called still gets the base path, because it is added when each route is mapped.
	/// </remarks>
	/// <param name="basePath">Path prefix - leading and trailing slashes are ignored.</param>
	/// <returns>This router, so routes can be chained.</returns>
	/// <exception cref="InvalidOperationException">The router is locked, the base path is empty (or only slashes),
	/// it has already been set, or a route has already been mapped.</exception>
	public Router Base(string basePath)
	{
		// routes cannot be added once the application has started
		EnsureUnlocked();

		// cannot be null or empty - that is the default and set in Router.Map when the first route is mapped
		var trimmed = Trim(basePath);
		if (string.IsNullOrEmpty(trimmed))
		{
			throw new InvalidOperationException("Base Path is '/' by default so there is no need to set it.");
		}

		// base path can only be set once
		if (this.basePath is not None)
		{
			throw new InvalidOperationException($"Base Path has already been set: '{this.basePath}'.");
		}

		this.basePath = $"{Sep}{trimmed}{Sep}";

		return this;
	}
}
