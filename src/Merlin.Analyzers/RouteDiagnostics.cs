// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Microsoft.CodeAnalysis;

namespace Merlin.Analyzers;

/// <summary>
/// The ways a handler and its route template can disagree.
/// </summary>
internal static class RouteDiagnostics
{
	/// <summary>
	/// A route value is read as a type it is not.
	/// </summary>
	internal static readonly DiagnosticDescriptor WrongType =
		Error("MERLIN001", "Route value has a different type", "Route value '{0}' in '{1}' is '{2}', not '{3}'");

	/// <summary>
	/// A route value is read that the route does not have.
	/// </summary>
	internal static readonly DiagnosticDescriptor MissingName =
		Error("MERLIN002", "Route has no parameter with this name", "Route '{1}' has no parameter '{0}'");

	/// <summary>
	/// An optional route value is read as if it is always there.
	/// </summary>
	internal static readonly DiagnosticDescriptor OptionalValue =
		Error(
			"MERLIN003",
			"Route value is optional",
			"Route value '{0}' in '{1}' is optional, so read it with 'RouteOrNone'"
		);

	// the tag is needed because a handler in a method is checked once the whole project has been read
	private static DiagnosticDescriptor Error(string id, string title, string message) =>
		new(
			id,
			title,
			message,
			"Merlin",
			DiagnosticSeverity.Error,
			isEnabledByDefault: true,
			customTags: WellKnownDiagnosticTags.CompilationEnd
		);
}
