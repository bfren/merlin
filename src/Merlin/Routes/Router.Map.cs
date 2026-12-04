// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using Merlin.Domain;
using Merlin.Routes.Building;
using Merlin.Routes.Templates;
using Merlin.Routes.Trie;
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
	public RouteBuilder Map(string template, Maybe<string> name = default) =>
		Map(M.None, template, name);

	/// <summary>
	/// Start mapping a route template in a group - the full template is the base path, then the group prefix (if any), then the template.
	/// </summary>
	/// <remarks>
	/// If the base path has not been set it is fixed at <c>/</c> first, even if the template is then rejected.
	/// </remarks>
	/// <param name="group">Path prefix of the group - <c>None</c> if the route is not in a group.</param>
	/// <param name="template">Route template, e.g. <c>/posts/{id:int}</c>.</param>
	/// <param name="name">[Optional] Unique route name, for generating URLs - <c>None</c> if the route has no name.</param>
	/// <returns>A builder to add handlers for each HTTP method, which keeps <paramref name="group"/> for the routes chained from it.</returns>
	/// <exception cref="InvalidOperationException">The router is locked, the template is <see langword="null"/>, the prefix or template is invalid, or the name is already in use.</exception>
	internal RouteBuilder Map(Maybe<string> group, string template, Maybe<string> name = default)
	{
		// routes cannot be added once the application has started
		EnsureUnlocked();

		// ensure the base path is set
		if (basePath is None)
		{
			basePath = Sep.ToString();
		}

		// build the full path, which is then split on Router.Sep by Template.Parse
		var path = $"{basePath}{Sep}{group.UnwrapOr(string.Empty)}{Sep}{Trim(template)}";
		var parsed = Template.Parse(path, Types);

		// template names must be unique
		if (name is Some<string>(var n) && !names.TryAdd(n, parsed))
		{
			throw new InvalidOperationException($"Route name '{n}' is already in use.");
		}

		// return RouteBuilder
		return new(this, group, parsed);
	}

	/// <summary>
	/// Remove leading and trailing whitespace, then leading and trailing separators, from part of a path.
	/// </summary>
	/// <param name="part">Path, prefix or template.</param>
	/// <returns>The part without leading or trailing whitespace or separators (whitespace inside the slashes is kept).</returns>
	/// <exception cref="InvalidOperationException"><paramref name="part"/> is <see langword="null"/>.</exception>
	private string Trim(string part) =>
		part?.Trim().Trim(Sep) ?? throw new InvalidOperationException("A route template part cannot be null.");

	/// <summary>
	/// Add a handler to the end of a template's path through the trie for an HTTP method,
	/// creating nodes as needed.
	/// </summary>
	/// <param name="method">HTTP method.</param>
	/// <param name="template">Parsed route template.</param>
	/// <param name="handler">Request handler.</param>
	/// <exception cref="InvalidOperationException">The router is locked, the route is already mapped, or a parameter conflicts with an existing one.</exception>
	internal void Add(Method method, Template template, MappedHandler handler)
	{
		// routes cannot be added once the application has started
		EnsureUnlocked();

		// get existing node if a template with this method has already been added
		var node = tries.TryGetValue(method, out var n) ? n : tries[method] = new();

		// add the template segments to this method's node
		foreach (var segment in template.Segments)
		{
			// create node from segment values
			node = segment switch
			{
				Literal l =>
					node.Literals.TryGetValue(l.Value, out var child)
						? child
						: node.Literals[l.Value] = new(),

				Param p =>
					ParamChild(node, p, template.Source),

				CatchAll c =>
					SetCatchAll(node, c, handler, template.Source)
			};
		}

		// the last node reached is where this route ends (a catch-all sets its own handler)
		if (template.Segments is not [.., CatchAll])
		{
			if (node.Route is not None)
			{
				throw new InvalidOperationException($"{method.Value} {template.Source} is already mapped.");
			}

			node.Route = new NodeRoute(template.Source, handler);
		}
	}

	/// <summary>
	/// Get the child node for a parameter, creating it if needed.
	/// </summary>
	/// <param name="node">Parent node.</param>
	/// <param name="p">Parameter segment.</param>
	/// <param name="source">Route template, for error messages.</param>
	/// <returns>The child node.</returns>
	/// <exception cref="InvalidOperationException">A parameter of the same type but a different name already exists here.</exception>
	private static Node ParamChild(Node node, Param p, string source)
	{
		// if a Node exists of this type and with this name, return it
		var existing = node.Params.FindIndex(x => x.Type.Name == p.Type.Name);
		if (existing >= 0)
		{
			var (name, _, _, child) = node.Params[existing];
			return name == p.Name
				? child
				: throw new InvalidOperationException($"'{source}': {{{p.Name}}} conflicts with {{{name}}}.");
		}

		// create a new Node, sorted by ParamType Priority, or the order in which Nodes to solve a tie
		var created = new Node();
		node.Params.Add(new(p.Name, p.Type, node.Params.Count, created));
		node.Params.Sort((a, b) => a.Type.Priority == b.Type.Priority
			? a.Order.CompareTo(b.Order)
			: a.Type.Priority.CompareTo(b.Type.Priority)
		);
		return created;
	}

	/// <summary>
	/// Set the catch-all route on a node.
	/// </summary>
	/// <param name="node">Node.</param>
	/// <param name="c">Catch-all segment.</param>
	/// <param name="handler">Request handler.</param>
	/// <param name="source">Route template, for error messages.</param>
	/// <returns>The same node (a catch-all is always the last segment).</returns>
	/// <exception cref="InvalidOperationException">A catch-all is already mapped here.</exception>
	private static Node SetCatchAll(Node node, CatchAll c, MappedHandler handler, string source)
	{
		if (node.CatchAll is not None)
		{
			throw new InvalidOperationException($"'{source}': catch-all already mapped here.");
		}

		node.CatchAll = new NodeCatchAll(c.Name, new(source, handler));
		return node;
	}
}
