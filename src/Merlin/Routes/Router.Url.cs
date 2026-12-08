// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Merlin.Domain;
using Merlin.Routes.Templates;
using Wrap;

namespace Merlin.Routes;

public sealed partial class Router
{
	/// <summary>
	/// Build the URL of a named route, e.g. <c>/posts/42</c> from the name <c>post</c> and <c>("id", 42)</c>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The URL is the route's full path, so it includes the base path and any group prefixes. Each value is formatted with
	/// Wrap's <c>F.DefaultCulture</c>, checked by parsing it as its parameter's type, and escaped. A catch-all value keeps
	/// its slashes: each of its segments is escaped, and empty segments are dropped.
	/// </para>
	/// <para>
	/// A <see langword="null"/> value counts as missing: an optional parameter's segment is left out, and it is not added
	/// to the query string. Values that don't fill a parameter are added to the query string in the order given.
	/// </para>
	/// </remarks>
	/// <param name="name">Route name given to <see cref="Map(string, Maybe{string})"/> - case-sensitive, ignoring whitespace around it.</param>
	/// <param name="values">Values for the route's parameters (names are matched ignoring case), and for the query string.</param>
	/// <returns>
	/// The URL, starting with <c>/</c>; or a failure if <paramref name="name"/> is <see langword="null"/>, empty or not mapped,
	/// a required parameter or catch-all has no value, or a value is empty, contains <c>/</c> (except for a catch-all) or
	/// does not parse as its parameter's type.
	/// </returns>
	public Result<string> Url(string name, params ReadOnlySpan<(string key, object? val)> values)
	{
		// trim route name
		var trimmed = name?.Trim();
		if (string.IsNullOrEmpty(trimmed))
		{
			return RouteNameCannotBeNullOrEmpty();
		}

		// attempt to get route template
		if (!names.TryGetValue(trimmed, out var template))
		{
			return RouteNotFound(trimmed);
		}

		// walk the template segments, adding literals and param values
		var url = new StringBuilder();
		var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (var s in template.Segments)
		{
			switch (s)
			{
				case Literal l:
					_ = url.Append(Sep).Append(l.Value);
					break;

				case Param p:
					switch (ParamValue(p.Name, p.Type, values, template.Source))
					{
						case Ok<string>(var x):
							used.Add(p.Name);
							_ = url.Append(Sep).Append(x);
							break;

						case Failure f:
							return f;
					}
					break;

				case OptionalParam p when GetValue(p.Name, values) is not null:
					switch (ParamValue(p.Name, p.Type, values, template.Source))
					{
						case Ok<string>(var x):
							used.Add(p.Name);
							_ = url.Append(Sep).Append(x);
							break;

						case Failure f:
							return f;
					}
					break;

				case CatchAll c:
					// a catch-all keeps its slashes, so split the value and escape each part (Match drops empty parts too)
					var parts = GetValue(c.Name, values) is { } v
						? Format(v).Split(Sep, StringSplitOptions.RemoveEmptyEntries)
						: [];

					// a catch-all needs at least one segment
					if (parts.Length == 0)
					{
						return RouteValueIsMissing(c.Name, template.Source);
					}

					foreach (var part in parts)
					{
						used.Add(c.Name);
						_ = url.Append(Sep).Append(Uri.EscapeDataString(part));
					}
					break;

				default:
					break;
			}
		}

		// ensure the URL at least starts with the default separator
		if (url.Length == 0)
		{
			_ = url.Append(Sep);
		}

		// add any values that weren't used by the path to the query string
		AppendQuery(url, values, used);

		return url.ToString();
	}

	/// <summary>
	/// Build the URL of a named route from route values, e.g. those captured for the current request.
	/// </summary>
	/// <remarks>
	/// Values that don't fill a parameter are added to the query string, in no particular order.
	/// </remarks>
	/// <param name="name">Route name given to <see cref="Map(string, Maybe{string})"/> - case-sensitive, ignoring whitespace around it.</param>
	/// <param name="values">Values for the route's parameters, and for the query string.</param>
	/// <returns>
	/// The URL, starting with <c>/</c>; or a failure if <paramref name="name"/> is <see langword="null"/>, empty or not mapped,
	/// a required parameter or catch-all has no value, or a value is empty, contains <c>/</c> (except for a catch-all) or
	/// does not parse as its parameter's type.
	/// </returns>
	public Result<string> Url(string name, RouteValuesDictionary values) =>
		Url(name, [.. values.Select(kvp => (kvp.Key, kvp.Value))]);

	/// <summary>
	/// Get a parameter's value from <paramref name="values"/>, formatted, checked and escaped.
	/// </summary>
	/// <param name="name">Parameter name.</param>
	/// <param name="type">Parameter type, which the formatted value must parse as.</param>
	/// <param name="values">Values passed to <see cref="Url(string, ReadOnlySpan{ValueTuple{string, object}})"/>.</param>
	/// <param name="source">Route template, for the failure message.</param>
	/// <returns>
	/// The escaped value; or a failure if there is no value or it is <see langword="null"/>, or if the formatted value
	/// is empty, contains <c>/</c> or does not parse as <paramref name="type"/>.
	/// </returns>
	private static Result<string> ParamValue(string name, ParamType type, ReadOnlySpan<(string key, object? val)> values, string source) =>
		GetValue(name, values) switch
		{
			null =>
				RouteValueIsMissing(name, source),

			{ } v when Format(v) is { Length: > 0 } s && !s.Contains(Sep) && type.TryParse(s, out _) =>
				Uri.EscapeDataString(s),

			_ =>
				RouteValueIsNotValid(name, type.Type, source)
		};

	/// <summary>
	/// Format a value for a URL with Wrap's <c>F.DefaultCulture</c>.
	/// </summary>
	/// <param name="value">Value.</param>
	/// <returns>The formatted value - empty if <paramref name="value"/> formats as <see langword="null"/>.</returns>
	private static string Format(object value) =>
		value switch
		{
			IFormattable f =>
				f.ToString(null, F.DefaultCulture),

			_ =>
				value.ToString() ?? string.Empty
		};

	/// <summary>
	/// Find the first value with a name, ignoring case.
	/// </summary>
	/// <param name="key">Value name.</param>
	/// <param name="values">Values passed to <see cref="Url(string, ReadOnlySpan{ValueTuple{string, object}})"/>.</param>
	/// <returns>The value - <see langword="null"/> if there is none, or it is <see langword="null"/>.</returns>
	private static object? GetValue(string key, ReadOnlySpan<(string key, object? val)> values)
	{
		foreach (var kvp in values)
		{
			if (string.Equals(key, kvp.key, StringComparison.OrdinalIgnoreCase))
			{
				return kvp.val;
			}
		}

		return null;
	}

	/// <summary>
	/// Add the values that weren't used by the path to the URL's query string, in order, skipping <see langword="null"/> values.
	/// </summary>
	/// <param name="url">URL path, which the query string is appended to.</param>
	/// <param name="values">Values passed to <see cref="Url(string, ReadOnlySpan{ValueTuple{string, object}})"/>.</param>
	/// <param name="used">Names of the parameters the path used (case is ignored).</param>
	private static void AppendQuery(StringBuilder url, ReadOnlySpan<(string key, object? val)> values, HashSet<string> used)
	{
		var first = true;
		foreach (var (key, val) in values)
		{
			if (val is null || used.Contains(key))
			{
				continue;
			}

			_ = url.Append(first ? '?' : '&')
				.Append(Uri.EscapeDataString(key))
				.Append('=')
				.Append(Uri.EscapeDataString(Format(val)));
			first = false;
		}
	}

	[Failure("Route name cannot be null or empty.", Kind = nameof(FailureKind.Unexpected))]
	private static partial Failure RouteNameCannotBeNullOrEmpty();

	[Failure("Route '{Name}' not found.", Kind = nameof(FailureKind.Unexpected))]
	private static partial Failure RouteNotFound(string name);

	[Failure("Route value {Name} is missing for {Route}.", Kind = nameof(FailureKind.Unexpected))]
	private static partial Failure RouteValueIsMissing(string name, string route);

	[Failure("Route value {Name} is not a valid {Type} for {Route}.", Kind = nameof(FailureKind.Unexpected))]
	private static partial Failure RouteValueIsNotValid(string name, Type type, string route);
}
