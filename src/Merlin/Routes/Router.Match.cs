// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.Collections.Generic;
using System.Linq;
using Merlin.Domain;
using Merlin.Routes.Matching;
using Merlin.Routes.Trie;
using Wrap;

namespace Merlin.Routes;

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
	/// <param name="requestedMethod">The request's HTTP method.</param>
	/// <param name="path">Request path.</param>
	/// <returns>
	/// <see cref="Matched"/> with the route's handler and captured values; <see cref="MethodNotAllowed"/> if the path
	/// matches a route for other methods only; otherwise <see cref="NotFound"/>. A route whose handler is not resolved
	/// yet (before the router is locked) counts as no route.
	/// </returns>
	public RouteMatch Match(Method requestedMethod, string path)
	{
		// HEAD falls back to GET, unless HEAD is mapped explicitly
		var found = Find(requestedMethod, path);
		if (found is None && requestedMethod == Method.Head)
		{
			found = Find(Method.Get, path);
		}

		// Find has already built the Matched, so return it rather than copying it
		if (found is Some<Matched>(var matched))
		{
			return matched;
		}

		// no route for this method: which methods does the path match?
		List<Method>? allowed = null;
		foreach (var registeredMethod in tries.Keys)
		{
			// we already know this method didn't match, so don't check it again
			if (registeredMethod.Matches(requestedMethod))
			{
				continue;
			}

			// try other methods for this path
			if (Find(registeredMethod, path) is Some<Matched>)
			{
				(allowed ??= []).Add(registeredMethod);
			}
		}

		// if no paths were found for any method, that means the path doesn't match any route at all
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
	/// <param name="path">Request path.</param>
	/// <returns>The route's handler and captured values, or none if no route matches.</returns>
	private Maybe<Matched> Find(Method method, string path) =>
		tries.TryGetValue(method, out var root) ? Walk(root, path, 0, RouteValuesDictionary.Empty) : M.None;

	/// <summary>
	/// Walk the trie from a node, trying literal, then params in priority order, then catch-all,
	/// and backtracking when a branch dead-ends.
	/// </summary>
	/// <remarks>
	/// The path is read in place, segment by segment, and is not decoded (Kestrel already has, except %2F for security reasons).
	/// Empty segments are skipped, and only a captured value becomes a new string.
	/// </remarks>
	/// <param name="node">Current node.</param>
	/// <param name="path">Request path.</param>
	/// <param name="start">Index in <paramref name="path"/> where the segment to match at this node starts (or the slashes before it).</param>
	/// <param name="values">Values captured so far (immutable, so backtracking discards a branch's values for free).</param>
	/// <returns>The route's handler and captured values, or none if no route matches.</returns>
	private static Maybe<Matched> Walk(Node node, string path, int start, RouteValuesDictionary values)
	{
		// skip empty segments
		while (start < path.Length && path[start] == '/')
		{
			start++;
		}

		// the whole path is used: a route ends here or this branch is a dead end
		if (start == path.Length)
		{
			return node.Route switch
			{
				Some<NodeRoute>({ Handler.Resolved: Some<RequestHandler>(var h) }) =>
					new Matched(h, values),

				_ =>
					M.None
			};
		}

		var rest = path.AsSpan(start);
		var length = rest.IndexOf('/') is var slash and >= 0
			? slash
			: rest.Length;
		var part = rest[..length];
		var next = start + length;

		if (node.Literals.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(part, out var literal)
			&& Walk(literal, path, next, values) is Some<Matched> l)
		{
			return l;
		}

		foreach (var (name, type, _, child) in node.Params)
		{
			if (!type.TryParse(part, out var value))
			{
				continue;
			}

			if (Walk(child, path, next, values.Add(name, value)) is Some<Matched> p)
			{
				return p;
			}
		}

		// at least one segment is left here, which a catch-all needs
		return node.CatchAll switch
		{
			Some<NodeCatchAll>({ Name: var name, Route.Handler.Resolved: Some<RequestHandler>(var h) }) =>
				new Matched(h, values.Add(name, CatchAllValue(rest))),

			_ =>
				M.None
		};
	}

	/// <summary>
	/// Get the rest of the path as a catch-all value: its segments joined with <c>/</c>, without empty segments.
	/// </summary>
	/// <param name="rest">The rest of the path, starting with a segment that is not empty.</param>
	/// <returns>The catch-all value.</returns>
	private static string CatchAllValue(ReadOnlySpan<char> rest)
	{
		rest = rest.TrimEnd('/');

		// usually there are no empty segments left, so the value is the rest of the path as it is
		return rest.Contains("//", StringComparison.Ordinal)
			? string.Join('/', rest.ToString().Split('/', StringSplitOptions.RemoveEmptyEntries))
			: rest.ToString();
	}
}
