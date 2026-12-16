// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Merlin.Plume.Generators;

/// <summary>
/// A valid <c>[Template]</c> method, as text: it compares by value, so a view is generated again only when its method
/// or its template has changed.
/// </summary>
/// <param name="TemplatePath">Full path to the template, as <see cref="TemplatePath.Normalise"/> returns it.</param>
/// <param name="HintName">Name of the generated file.</param>
/// <param name="Before">C# that goes before the body, from the usings to the method's opening brace.</param>
/// <param name="After">C# that goes after the body.</param>
internal sealed record class TemplateMethod(string TemplatePath, string HintName, string Before, string After);

/// <summary>
/// Where a <c>[Template]</c> method is. It is apart from <see cref="TemplateMethod"/> because it changes whenever the
/// code above the method does, and the generated code does not depend on it.
/// </summary>
/// <param name="Method">The method, or null if it is not valid.</param>
/// <param name="Name">Method name.</param>
/// <param name="Path">C# file the method is in.</param>
/// <param name="Span">Where the method's name is in that file.</param>
/// <param name="Lines">The same place, as lines.</param>
internal sealed record class TemplateDeclaration(TemplateMethod? Method, string Name, string Path, TextSpan Span, LinePositionSpan Lines)
{
	/// <summary>
	/// Where the method's name is.
	/// </summary>
	internal Location Location =>
		Location.Create(Path, Span, Lines);
}
