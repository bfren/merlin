// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;

namespace Merlin.Plume;

/// <summary>
/// Sets the folder that the <see cref="TemplateAttribute"/> paths in a type start from.
/// </summary>
/// <remarks>
/// It also applies to nested types, unless they have their own. Without it, each path starts from the folder of the C#
/// file that has the method.
/// </remarks>
/// <param name="path">
/// Path to the folder, relative to the folder of the C# file that has this attribute. The default is <c>Views</c>.
/// </param>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Interface, Inherited = false)]
public sealed class TemplateBaseAttribute(string path = "Views") : Attribute
{
	/// <summary>
	/// Gets the path to the folder.
	/// </summary>
	public string Path { get; } =
		path;
}
