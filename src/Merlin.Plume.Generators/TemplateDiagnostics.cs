// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Microsoft.CodeAnalysis;

namespace Merlin.Plume.Generators;

/// <summary>
/// The mistakes in templates and their methods that the generator reports itself. The compiler reports the rest.
/// </summary>
internal static class TemplateDiagnostics
{
	/// <summary>
	/// A <c>[Template]</c> file does not exist.
	/// </summary>
	internal static readonly DiagnosticDescriptor MissingTemplate =
		Error("PLUME001", "Template does not exist", "There is no template at '{0}'");

	/// <summary>
	/// A tag has no <c>~}</c>.
	/// </summary>
	internal static readonly DiagnosticDescriptor UnclosedTag =
		Error("PLUME002", "Tag is not closed", "This tag has no closing '~}'");

	/// <summary>
	/// An <c>if</c> or <c>each</c> has no <c>/if</c> or <c>/each</c>.
	/// </summary>
	internal static readonly DiagnosticDescriptor UnclosedBlock =
		Error("PLUME003", "Block is not closed", "This '{0}' has no '/{0}'");

	/// <summary>
	/// A statement does not fit the block it is in.
	/// </summary>
	internal static readonly DiagnosticDescriptor UnmatchedBlock =
		Error("PLUME004", "Statement does not match an open block", "'{0}' does not match {1}");

	/// <summary>
	/// A statement does not exist.
	/// </summary>
	internal static readonly DiagnosticDescriptor UnknownStatement =
		Error("PLUME005", "Statement does not exist", "'{0}' is not a statement: use {1}");

	/// <summary>
	/// A statement that takes no code has some after it.
	/// </summary>
	internal static readonly DiagnosticDescriptor ExtraCode =
		Error("PLUME005", "Statement does not exist", "'{0}' takes nothing after it: write '{{~@ {0} ~}}', then the rest in its own tag");

	/// <summary>
	/// A tag has no C# in it.
	/// </summary>
	internal static readonly DiagnosticDescriptor MissingCode =
		Error("PLUME006", "Tag has no code", "This tag needs {0}");

	/// <summary>
	/// The C# in a tag can't be parsed.
	/// </summary>
	internal static readonly DiagnosticDescriptor InvalidCode =
		Error("PLUME007", "Code is not valid C#", "{0}");

	/// <summary>
	/// A <c>[Template]</c> method can't be generated.
	/// </summary>
	internal static readonly DiagnosticDescriptor InvalidMethod =
		Error("PLUME008", "Template method is not valid", "'{0}' must be static and partial in a partial type, return Html, and have no type parameters or ref, out or in parameters");

	private static DiagnosticDescriptor Error(string id, string title, string message) =>
		new(id, title, message, "Merlin.Plume", DiagnosticSeverity.Error, isEnabledByDefault: true);
}
