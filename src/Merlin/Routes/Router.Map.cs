// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using Merlin.Routes.Building;
using Merlin.Routes.Templates;
using Wrap;

namespace Merlin.Routes;

public sealed partial class Router
{
	/// <summary>
	/// Start mapping a route template - add handlers for each HTTP method with the returned builder.
	/// </summary>
	/// <remarks>
	/// The template is added after the base path (<c>/</c> unless set with <see cref="Base"/>).
	/// The first call fixes the base path, so <see cref="Base"/> can't be called after it.
	/// </remarks>
	/// <param name="template">Route template, e.g. <c>/posts/{id:int}</c>.</param>
	/// <param name="name">[Optional] Unique route name, for generating URLs - <c>None</c> if the route has no name.</param>
	/// <returns>A builder to add handlers for each HTTP method.</returns>
	/// <exception cref="InvalidOperationException">The router is locked, the template is <see langword="null"/> or invalid, or the name is already in use.</exception>
	public HookableRouteBuilder Map(string template, Maybe<string> name = default) =>
		Map(M.None, hooks, template, name);

	/// <summary>
	/// Start mapping a route template in a group - the full template is the base path, then the group prefix (if any), then the template.
	/// </summary>
	/// <remarks>
	/// If the base path has not been set it is fixed at <c>/</c> first, even if the template is then rejected.
	/// </remarks>
	/// <param name="group">Path prefix of the group - <c>None</c> if the route is not in a group.</param>
	/// <param name="outer">Hooks of the group, or of the router if the route is not in a group.</param>
	/// <param name="template">Route template, e.g. <c>/posts/{id:int}</c>.</param>
	/// <param name="name">[Optional] Unique route name, for generating URLs - <c>None</c> if the route has no name.</param>
	/// <returns>A builder to add handlers for each HTTP method, which keeps <paramref name="group"/> and <paramref name="outer"/> for the routes chained from it.</returns>
	/// <exception cref="InvalidOperationException">The router is locked, the template is <see langword="null"/>, the prefix or template is invalid, or the name is already in use.</exception>
	internal HookableRouteBuilder Map(Maybe<string> group, Hooks outer, string template, Maybe<string> name = default)
	{
		// routes cannot be added once the application has started
		EnsureUnlocked();

		// ensure the base path is set
		if (basePath is None)
		{
			basePath = Sep.ToString();
		}

		// build the full path, which is then split on Router.Sep by Template.Parse: groups and the base path are joined
		// as text, so they need no kind of node of their own and get every check a template gets (#38)
		var path = $"{basePath}{Sep}{group.UnwrapOr(string.Empty)}{Sep}{Trim(template)}";
		var parsed = Template.Parse(path, Types);

		// template names must be unique
		if (name is Some<string>(var n) && !names.TryAdd(n, parsed))
		{
			throw new InvalidOperationException($"Route name '{n}' is already in use.");
		}

		// return RouteBuilder
		return new(this, outer, group, parsed);
	}
}
