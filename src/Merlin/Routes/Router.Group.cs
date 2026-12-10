// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Routes.Building;

namespace Merlin.Routes;

public sealed partial class Router
{
	/// <summary>
	/// Start a group of routes that share a path prefix, e.g. <c>/api</c>, which can contain params (a catch-all must be last, so only if routes add nothing after it).
	/// </summary>
	/// <remarks>
	/// A prefix with no segments throws straight away. Nothing is added to the router until a route is mapped in the group, so the rest of the prefix is checked then.
	/// </remarks>
	/// <param name="path">Path prefix - leading and trailing whitespace and slashes are ignored.</param>
	/// <returns>A builder to map routes in the group.</returns>
	/// <exception cref="System.InvalidOperationException">The router is locked, or <paramref name="path"/> is <see langword="null"/>, empty or only whitespace and slashes.</exception>
	public GroupBuilder Group(string path)
	{
		// routes cannot be added once the application has started
		EnsureUnlocked();

		return new(this, hooks, DisallowEmpty(path, nameof(Group)));
	}

	/// <summary>
	/// Start a group nested in an existing one.
	/// </summary>
	/// <param name="existing">Path prefix of the existing group, without leading or trailing slashes.</param>
	/// <param name="parent">Hooks of the existing group, which the nested group's hooks run inside.</param>
	/// <param name="path">Path prefix to add - leading and trailing whitespace and slashes are ignored.</param>
	/// <returns>A builder to map routes in the nested group.</returns>
	/// <exception cref="System.InvalidOperationException">The router is locked, or <paramref name="path"/> is <see langword="null"/>, empty or only whitespace and slashes.</exception>
	internal GroupBuilder Group(string existing, Hooks parent, string path)
	{
		// routes cannot be added once the application has started
		EnsureUnlocked();

		return new(this, parent, $"{existing}{Sep}{DisallowEmpty(path, nameof(Group))}");
	}
}
