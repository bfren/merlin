// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using Wrap;

namespace Merlin.Routes.Building;

public sealed class GroupBuilder(Router router, string group)
{
	public GroupBuilder Group(string next) =>
		router.NestedGroup(group, next);

	/// <summary>
	/// Start mapping another route template, so routes can be chained.
	/// </summary>
	/// <param name="source">Route template, e.g. <c>/posts/{id:int}</c>.</param>
	/// <param name="name">[Optional] Unique route name, for generating URLs - <c>None</c> if the route has no name.</param>
	/// <returns>A builder for the new route template.</returns>
	/// <exception cref="InvalidOperationException">The router is locked, the template is invalid, or the name is already in use.</exception>
	public RouteBuilder Map(string source, Maybe<string> name = default) =>
		router.Map(group, source, name);
}
