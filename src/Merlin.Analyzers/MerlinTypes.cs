// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace Merlin.Analyzers;

/// <summary>
/// Merlin's types, as the project being built sees them.
/// </summary>
/// <param name="Router"><c>Merlin.Routes.Router</c>.</param>
/// <param name="RouteBuilder"><c>Merlin.Routes.Building.RouteBuilder</c>.</param>
/// <param name="GroupBuilder"><c>Merlin.Routes.Building.GroupBuilder</c>.</param>
/// <param name="ReqExtensions"><c>Merlin.Extensions.ReqExtensions</c>.</param>
/// <param name="Handlers">The delegates a handler can be: <c>Handler</c> and <c>HandlerAsync</c>.</param>
/// <param name="ParamTypes">The type each built-in param type parses values into, by its name in a template.</param>
internal sealed record class MerlinTypes(
	INamedTypeSymbol Router,
	INamedTypeSymbol RouteBuilder,
	INamedTypeSymbol GroupBuilder,
	INamedTypeSymbol ReqExtensions,
	ImmutableArray<INamedTypeSymbol> Handlers,
	ImmutableDictionary<string, INamedTypeSymbol> ParamTypes
)
{
	/// <summary>
	/// Full name of the type each built-in param type parses values into, by its name in a template.
	/// </summary>
	/// <remarks>
	/// A copy of the types in <c>Merlin.Routes.Templates.ParamTypes</c>, with the catch-all. A test compares the two.
	/// </remarks>
	internal static readonly ImmutableDictionary<string, string> ParamTypeNames =
		new Dictionary<string, string>
		{
			["int"] = "System.Int32",
			["long"] = "System.Int64",
			["decimal"] = "System.Decimal",
			["double"] = "System.Double",
			["guid"] = "System.Guid",
			["bool"] = "System.Boolean",
			["dateonly"] = "System.DateOnly",
			["timeonly"] = "System.TimeOnly",
			["datetime"] = "System.DateTimeOffset",
			["string"] = "System.String",
			["*"] = "System.String"
		}
		.ToImmutableDictionary(System.StringComparer.OrdinalIgnoreCase);

	/// <summary>
	/// Find Merlin's types in a project.
	/// </summary>
	/// <param name="compilation">The project being built.</param>
	/// <returns>The types - empty if the project doesn't use Merlin.</returns>
	internal static ImmutableArray<MerlinTypes> Find(Compilation compilation)
	{
		if (compilation.GetTypeByMetadataName("Merlin.Routes.Router") is not { } router ||
			compilation.GetTypeByMetadataName("Merlin.Routes.Building.RouteBuilder") is not { } routeBuilder ||
			compilation.GetTypeByMetadataName("Merlin.Routes.Building.GroupBuilder") is not { } groupBuilder ||
			compilation.GetTypeByMetadataName("Merlin.Extensions.ReqExtensions") is not { } reqExtensions ||
			compilation.GetTypeByMetadataName("Merlin.Domain.Handler") is not { } handler ||
			compilation.GetTypeByMetadataName("Merlin.Domain.HandlerAsync") is not { } handlerAsync)
		{
			return [];
		}

		var paramTypes = ParamTypeNames
			.SelectMany(x => compilation.GetTypeByMetadataName(x.Value) is { } type
				? ImmutableArray.Create((Name: x.Key, Type: type))
				: [])
			.ToImmutableDictionary(x => x.Name, x => x.Type, ParamTypeNames.KeyComparer);

		return [new(router, routeBuilder, groupBuilder, reqExtensions, [handler, handlerAsync], paramTypes)];
	}

	/// <summary>
	/// Whether a type is one of the delegates a handler can be.
	/// </summary>
	/// <param name="type">Type to check.</param>
	/// <returns>True if <paramref name="type"/> is <c>Handler</c> or <c>HandlerAsync</c>.</returns>
	internal bool IsHandler(ITypeSymbol type) =>
		Handlers.Any(x => SymbolEqualityComparer.Default.Equals(x, type));
}
