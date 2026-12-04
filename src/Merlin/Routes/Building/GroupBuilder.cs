// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using Wrap;

namespace Merlin.Routes.Building;

/// <summary>
/// Maps routes under a shared path prefix - returned by <see cref="Router.Group(string)"/>.
/// </summary>
/// <remarks>
/// The prefix is joined to each route template with one <c>/</c>, so leading and trailing whitespace and slashes on either are ignored,
/// and the joined template is parsed and checked as if it had been mapped in full.
/// Routes chained with <see cref="RouteBuilder.Map"/> from a route mapped here stay in this group.
/// </remarks>
public sealed class GroupBuilder
{
	private readonly Router router;

	private readonly string group;

	/// <summary>
	/// Create a builder for a group - internal, so a group is only started through <see cref="Router.Group(string)"/>,
	/// which checks the lock and rejects a prefix with no segments.
	/// </summary>
	/// <param name="router">Router the routes are added to.</param>
	/// <param name="group">Path prefix, without leading or trailing slashes.</param>
	internal GroupBuilder(Router router, string group) =>
		(this.router, this.group) = (router, group);

	/// <summary>
	/// Start a group nested in this one: its prefix is this group's prefix followed by <paramref name="path"/>.
	/// </summary>
	/// <param name="path">Path prefix to add, e.g. <c>/v1</c> - leading and trailing whitespace and slashes are ignored.</param>
	/// <returns>A builder to map routes in the nested group.</returns>
	/// <exception cref="InvalidOperationException">The router is locked, or <paramref name="path"/> is <see langword="null"/>, empty or only whitespace and slashes.</exception>
	public GroupBuilder Group(string path) =>
		router.Group(group, path);

	/// <summary>
	/// Start mapping a route template under this group's prefix - add handlers for each HTTP method with the returned builder.
	/// </summary>
	/// <param name="template">Route template, e.g. <c>/posts/{id:int}</c>.</param>
	/// <param name="name">[Optional] Unique route name, for generating URLs - <c>None</c> if the route has no name.</param>
	/// <returns>A builder for the new route template, whose <see cref="RouteBuilder.Map"/> stays in this group.</returns>
	/// <exception cref="InvalidOperationException">The router is locked, the template is <see langword="null"/>, the prefix or template is invalid, or the name is already in use.</exception>
	public RouteBuilder Map(string template, Maybe<string> name = default) =>
		router.Map(group, template, name);
}
