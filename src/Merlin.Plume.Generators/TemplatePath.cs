// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.Collections.Generic;
using System.Linq;

namespace Merlin.Plume.Generators;

/// <summary>
/// Works out which file a <c>[Template]</c> path means.
/// </summary>
internal static class TemplatePath
{
	/// <summary>
	/// The extension of a template, which the attribute can leave out.
	/// </summary>
	internal const string Extension =
		".plume";

	/// <summary>
	/// How paths are compared: ignoring case on every system, so that a project builds the same on all of them.
	/// </summary>
	internal static StringComparer Comparer =>
		StringComparer.OrdinalIgnoreCase;

	/// <summary>
	/// Get the full path to a template.
	/// </summary>
	/// <param name="declaredIn">C# file that has the <c>[Template]</c> method.</param>
	/// <param name="file">Path in the attribute, relative to the folder of <paramref name="declaredIn"/>.</param>
	/// <returns>The full path, normalised.</returns>
	internal static string Resolve(string declaredIn, string file)
	{
		var from = Normalise(declaredIn);
		var folder = from.Substring(0, from.LastIndexOf('/') + 1);
		var path = Normalise(folder + file);
		return path.EndsWith(Extension, StringComparison.OrdinalIgnoreCase) ? path : path + Extension;
	}

	/// <summary>
	/// Use <c>/</c> in a path, and work out any <c>.</c>, <c>..</c> and doubled <c>/</c> in it.
	/// </summary>
	/// <param name="path">Full path.</param>
	/// <returns>The path, so that two paths to one file are the same text.</returns>
	internal static string Normalise(string path)
	{
		var parts = new List<string>();
		foreach (var part in path.Replace('\\', '/').Split('/'))
		{
			if (part == ".." && parts.Any(x => x.Length > 0))
			{
				parts.RemoveAt(parts.Count - 1);
			}
			else if (part != "." && (part.Length > 0 || parts.All(x => x.Length == 0)))
			{
				parts.Add(part);
			}
		}

		return string.Join("/", parts);
	}
}
