// Merlin: .NET HTTP Server.
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.Collections.Generic;
using System.Linq;
using Merlin.Domain;
using Wrap;

namespace Merlin.Routing;

public sealed partial class Router
{
	/// <summary>
	/// The result for a path no route matches, shared because it holds nothing.
	/// </summary>
	private static readonly NotFound NotFoundMatch =
		new();

	/// <summary>
	/// Match an HTTP method and path against the routes.
	/// </summary>
	/// <param name="method">HTTP method.</param>
	/// <param name="path">Request path.</param>
	/// <returns>The match result.</returns>
	public RouteMatch Match(Method method, string path)
	{
		// split but don't decode (Kestrel already has, except %2F for security reasons)
		var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);

		// HEAD falls back to GET, unless HEAD is mapped explicitly
		var found = Find(method, parts);
		if (found is None && method == Method.Head)
		{
			found = Find(Method.Get, parts);
		}

		// Find has already built the Matched, so return it rather than copying it
		if (found is Some<Matched>(var matched))
		{
			return matched;
		}

		// no route for this method: which methods does the path match?
		List<Method>? allowed = null;
		foreach (var m in tries.Keys)
		{
			if (Find(m, parts) is Some<Matched>)
			{
				(allowed ??= []).Add(m);
			}
		}

		if (allowed is null)
		{
			return NotFoundMatch;
		}

		// a route with GET answers HEAD too
		if (allowed.Contains(Method.Get))
		{
			allowed.Add(Method.Head);
		}

		// sorted so the Allow header is the same on every request
		return new MethodNotAllowed([.. allowed.Distinct().Order()]);
	}

	/// <summary>
	/// Find the route for a path in an HTTP method's trie.
	/// </summary>
	/// <param name="method">HTTP method.</param>
	/// <param name="parts">Request path segments.</param>
	/// <returns>The route's handler and captured values, or none if no route matches.</returns>
	private Maybe<Matched> Find(Method method, string[] parts) =>
		tries.TryGetValue(method, out var root) ? Walk(root, parts, 0, RouteValuesDictionary.Empty) : M.None;

	/// <summary>
	/// Walk the trie from a node, trying literal, then params in priority order, then catch-all,
	/// and backtracking when a branch dead-ends.
	/// </summary>
	/// <param name="node">Current node.</param>
	/// <param name="parts">Request path segments.</param>
	/// <param name="i">Index of the segment to match at this node.</param>
	/// <param name="values">Values captured so far (immutable, so backtracking discards a branch's values for free).</param>
	/// <returns>The route's handler and captured values, or none if no route matches.</returns>
	private static Maybe<Matched> Walk(Node node, string[] parts, int i, RouteValuesDictionary values)
	{
		// the whole path is used: a route ends here or this branch is a dead end
		if (i == parts.Length)
		{
			return node.Route switch
			{
				Some<NodeRoute>(var h) when h.Handler is Handler or HandlerAsync =>
					new Matched(h.Handler, values),

				_ =>
					M.None
			};
		}

		var part = parts[i];

		if (node.Literals.TryGetValue(part, out var literal) && Walk(literal, parts, i + 1, values) is Some<Matched> l)
		{
			return l;
		}

		foreach (var (name, type, _, child) in node.Params)
		{
			if (!type.TryParse(part, out var value))
			{
				continue;
			}

			if (Walk(child, parts, i + 1, values.Add(name, value)) is Some<Matched> p)
			{
				return p;
			}
		}

		// at least one segment is left here, which a catch-all needs
		return node.CatchAll switch
		{
			Some<NodeCatchAll>(var c) when c.Route.Handler is Handler or HandlerAsync =>
				new Matched(c.Route.Handler, values.Add(c.Name, string.Join('/', parts[i..]))),

			_ =>
				M.None
		};
	}
}
