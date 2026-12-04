// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.Collections.Generic;
using Wrap;

namespace Merlin.Routes.Trie;

/// <summary>
/// One point in a route trie: the ways onward from here (literal, parameter and catch-all children),
/// and the handler of a route that ends here.
/// </summary>
internal sealed class Node
{
	/// <summary>
	/// Gets the literal children, keyed by segment text (case-insensitive).
	/// </summary>
	public Dictionary<string, Node> Literals { get; } =
		[with(StringComparer.OrdinalIgnoreCase)];

	/// <summary>
	/// Gets the parameter children, sorted by <see cref="Templates.ParamType.Priority"/> so lower values are tried first.
	/// In case of a tie, the order in which params are added is used.
	/// </summary>
	public List<NodeParam> Params { get; } =
		[];

	/// <summary>
	/// Gets or sets the catch-all route at this point, which captures the rest of the path - <c>None</c> if there is none.
	/// </summary>
	public Maybe<NodeCatchAll> CatchAll { get; set; }

	/// <summary>
	/// Gets or sets the route that ends at this node - <c>None</c> if no route ends here.
	/// </summary>
	public Maybe<NodeRoute> Route { get; set; }
}
