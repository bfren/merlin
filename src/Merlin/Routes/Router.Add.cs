// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.Diagnostics;
using Merlin.Domain;
using Merlin.Routes.Building;
using Merlin.Routes.Templates;
using Merlin.Routes.Trie;
using Wrap;

namespace Merlin.Routes;

public sealed partial class Router
{
	/// <summary>
	/// Add a handler to the end of a template's path through the trie for an HTTP method,
	/// creating nodes as needed.
	/// </summary>
	/// <param name="method">HTTP method.</param>
	/// <param name="template">Parsed route template.</param>
	/// <param name="hooks">The route's own hooks, which lead through its groups' to the router's - both routes of an optional param share them.</param>
	/// <param name="factory">Creates the request handler when the router is locked.</param>
	/// <exception cref="InvalidOperationException">The router is locked, the route is already mapped, or a parameter conflicts with an existing one.</exception>
	internal void Add(Method method, Template template, Hooks hooks, HandlerFactory factory)
	{
		// routes cannot be added once the application has started
		EnsureUnlocked();

		// an optional param is two routes: one without its segment and one with it as a required param. The trie and
		// matching don't know about it, where optional param nodes would spread the rule across both (#51)
		if (template.Segments is [.. var before, OptionalParam optional])
		{
			Add(method, template with { Segments = [.. before] }, hooks, factory);
			Add(method, template with { Segments = [.. before, new Param(optional.Name, optional.Type)] }, hooks, factory);
			return;
		}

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
					SetCatchAll(node, c, hooks, factory, template.Source),

				// expanded into two routes at the top of Add, so should never reach here
				OptionalParam =>
					throw new UnreachableException()
			};
		}

		// the last node reached is where this route ends (a catch-all sets its own route)
		if (template.Segments is not [.., CatchAll])
		{
			if (node.Route is not None)
			{
				throw new InvalidOperationException($"{method.Value} {template.Source} is already mapped.");
			}

			node.Route = new NodeRoute(template.Source, hooks, factory);
		}

		// a set, because both routes of an optional param have the same template
		_ = Mapped.Add((method, template.Source));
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
	/// <param name="hooks">The route's own hooks.</param>
	/// <param name="factory">Creates the request handler when the router is locked.</param>
	/// <param name="source">Route template, for error messages.</param>
	/// <returns>The same node (a catch-all is always the last segment).</returns>
	/// <exception cref="InvalidOperationException">A catch-all is already mapped here.</exception>
	private static Node SetCatchAll(Node node, CatchAll c, Hooks hooks, HandlerFactory factory, string source)
	{
		if (node.CatchAll is not None)
		{
			throw new InvalidOperationException($"'{source}': catch-all already mapped here.");
		}

		node.CatchAll = new NodeCatchAll(c.Name, new(source, hooks, factory));
		return node;
	}
}
