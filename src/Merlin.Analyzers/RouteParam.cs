// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace Merlin.Analyzers;

/// <summary>
/// A parameter in a route template.
/// </summary>
/// <param name="Name">Parameter name.</param>
/// <param name="Type">Name of its param type, e.g. <c>int</c> - <c>*</c> for a catch-all.</param>
/// <param name="IsOptional">Whether a path can leave it out.</param>
internal sealed record class RouteParam(string Name, string Type, bool IsOptional)
{
	/// <summary>
	/// Read the parameters in a route template.
	/// </summary>
	/// <remarks>
	/// An analyzer can't load Merlin, so this is a copy of the rules in <c>Merlin.Routes.Templates.Template.Parse</c>.
	/// A test runs the same templates through both. It can't know an app's own param types, so it accepts any type.
	/// </remarks>
	/// <param name="template">Route template, with the prefixes of its groups.</param>
	/// <param name="parameters">The parameters, in path order - empty if the template is not valid.</param>
	/// <returns>Whether the template is valid: if not, Merlin throws when the app starts.</returns>
	internal static bool TryParse(string template, out ImmutableArray<RouteParam> parameters)
	{
		var parts = template
			.Split('/')
			.Select(x => x.Trim())
			.Where(x => x.Length > 0)
			.ToArray();

		var found = new List<RouteParam>();
		for (var i = 0; i < parts.Length; i++)
		{
			if (!TryParsePart(parts[i], isLast: i == parts.Length - 1, found))
			{
				parameters = [];
				return false;
			}
		}

		var isValid = found.Select(x => x.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() == found.Count;
		parameters = isValid ? [.. found] : [];
		return isValid;
	}

	private static bool TryParsePart(string part, bool isLast, List<RouteParam> found)
	{
		if (part.Length < 2 || part[0] != '{' || part[part.Length - 1] != '}')
		{
			// a literal
			return part.IndexOfAny(['{', '}']) < 0;
		}

		var inner = part.Substring(1, part.Length - 2).Split(':');
		var name = inner[0];
		var type = inner.Length == 1 ? "string" : inner[1];
		var isOptional = type.EndsWith("?", StringComparison.Ordinal);

		if (inner.Length > 2 ||
			name.Length == 0 ||
			(inner.Length == 1 && name.EndsWith("?", StringComparison.Ordinal)) ||
			type == "*?" ||
			((type == "*" || isOptional) && !isLast))
		{
			return false;
		}

		found.Add(new(name, isOptional ? type.Substring(0, type.Length - 1) : type, isOptional));
		return true;
	}
}
