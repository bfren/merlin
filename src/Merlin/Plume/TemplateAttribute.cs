// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;

namespace Merlin.Plume;

/// <summary>
/// Names the template file for a method.
/// </summary>
/// <param name="path">
/// Path to the template file, which can leave out <c>.plume</c>. It is relative to the folder of the C# file that has the
/// method, or to the type's <see cref="TemplateBaseAttribute"/>. The default is <c>index</c>.
/// </param>
[AttributeUsage(AttributeTargets.Method)]
public sealed class TemplateAttribute(string path = "index") : Attribute
{
	/// <summary>
	/// Gets the path to the template file.
	/// </summary>
	public string Path { get; } =
		path;
}
