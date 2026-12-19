// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Merlin.Analyzers;

/// <summary>
/// What is known about the route a handler is mapped to.
/// </summary>
/// <param name="Template">Template, with the prefixes of the groups chained before it.</param>
/// <param name="Parameters">Parameters in <paramref name="Template"/>.</param>
/// <param name="IsComplete">Whether that is all of its parameters: not if a group is in a variable, say.</param>
internal sealed record class Route(string Template, ImmutableArray<RouteParam> Parameters, bool IsComplete)
{
	/// <summary>
	/// A route whose template can't be read, so nothing is known about it.
	/// </summary>
	internal static readonly Route Unknown =
		new(string.Empty, [], IsComplete: false);

	/// <summary>
	/// Get the parameter with the given name.
	/// </summary>
	/// <param name="name">Parameter name (case is ignored).</param>
	/// <returns>The parameter - empty if there isn't one.</returns>
	internal IEnumerable<RouteParam> Named(string name) =>
		Parameters.Where(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));

	/// <summary>
	/// Read a route from the calls chained before a handler is added to it.
	/// </summary>
	/// <param name="builder">What the method that adds the handler, e.g. <c>Get</c>, is called on.</param>
	/// <param name="types">Merlin's types.</param>
	/// <returns>The route - <see cref="Unknown"/> if its template isn't constant, valid and in the chain.</returns>
	internal static Route Read(IOperation? builder, MerlinTypes types)
	{
		var path = string.Empty;
		var hasTemplate = false;

		// go back along the chain, to the router if it starts there
		while (builder is IInvocationOperation call && IsBuilder(call.TargetMethod.ContainingType, types))
		{
			var isTemplate = call.TargetMethod.Name == "Map" && !hasTemplate;

			// an earlier Map in the chain is another route, and the rest (Use, Get, ...) don't change the path
			if (isTemplate || call.TargetMethod.Name == "Group")
			{
				if (call.Argument(0).ConstantValue is not { HasValue: true, Value: string part })
				{
					break;
				}

				path = $"{part}/{path}";
				hasTemplate |= isTemplate;
			}

			builder = call.Instance;
		}

		return hasTemplate && RouteParam.TryParse(path, out var parameters)
			? new(Normalise(path), parameters, IsComplete: Is(builder?.Type, types.Router))
			: Unknown;
	}

	private static bool IsBuilder(ITypeSymbol type, MerlinTypes types) =>
		Is(type, types.Router) ||
		Is(type, types.GroupBuilder) ||
		Is(type, types.RouteBuilder) ||
		Is(type.BaseType, types.RouteBuilder); // HookableRouteBuilder, which Map returns

	private static bool Is(ITypeSymbol? type, ITypeSymbol other) =>
		SymbolEqualityComparer.Default.Equals(type, other);

	private static string Normalise(string path) =>
		$"/{string.Join("/", path.Split('/').Select(x => x.Trim()).Where(x => x.Length > 0))}";
}
