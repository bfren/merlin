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
	/// The URL is the route's full path, so it includes the base path and any group prefixes. Each value is formatted by
	/// its parameter's type (<see cref="ParamType.FormatValue"/>), checked by parsing it as that type, and escaped. A
	/// catch-all value keeps its slashes: each of its segments is escaped, and empty segments are dropped. Catch-all and
	/// query string values are formatted with the invariant culture.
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
	/// a required parameter or catch-all has no value, or a value is empty, contains <c>/</c> (except for a catch-all),
	/// is <c>.</c> or <c>..</c> (or a catch-all has one as a segment) or does not parse as its parameter's type.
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
			if (AppendSegment(url, used, s, values, template.Source) is Some<Failure>(var f))
			{
				return f;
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
	/// Values that don't fill a parameter are added to the query string, in the order they were captured or added.
	/// </remarks>
	/// <param name="name">Route name given to <see cref="Map(string, Maybe{string})"/> - case-sensitive, ignoring whitespace around it.</param>
	/// <param name="values">Values for the route's parameters, and for the query string.</param>
	/// <returns>
	/// The URL, starting with <c>/</c>; or a failure if <paramref name="name"/> is <see langword="null"/>, empty or not mapped,
	/// a required parameter or catch-all has no value, or a value is empty, contains <c>/</c> (except for a catch-all),
	/// is <c>.</c> or <c>..</c> (or a catch-all has one as a segment) or does not parse as its parameter's type.
	/// </returns>
	public Result<string> Url(string name, RouteValuesDictionary values) =>
		Url(name, [.. values.Select(kvp => (kvp.Key, kvp.Value))]);

	/// <summary>
	/// Add one template segment to the URL path: a literal as it is, a parameter's value formatted, checked and escaped,
	/// and a catch-all's value with each of its segments escaped (empty segments are dropped).
	/// </summary>
	/// <param name="url">URL path, which the segment is appended to.</param>
	/// <param name="used">Names of the parameters the path used (case is ignored).</param>
	/// <param name="segment">Template segment.</param>
	/// <param name="values">Values passed to <see cref="Url(string, ReadOnlySpan{ValueTuple{string, object}})"/>.</param>
	/// <param name="source">Route template, for the failure message.</param>
	/// <returns>
	/// <see cref="None"/> once the segment has been added, or left out because it is an optional parameter with no value;
	/// or a failure if a required parameter or catch-all has no value, or a parameter's value is not valid
	/// (see <see cref="AppendParam"/>).
	/// </returns>
	private static Maybe<Failure> AppendSegment(StringBuilder url, HashSet<string> used, Segment segment, ReadOnlySpan<(string key, object? val)> values, string source)
	{
		switch (segment)
		{
			case Literal l:
				_ = url.Append(Sep).Append(l.Value);
				return M.None;

			case Param p:
				return AppendParam(url, used, p.Name, p.Type, values, source);

			case OptionalParam p when GetValue(p.Name, values) is not null:
				return AppendParam(url, used, p.Name, p.Type, values, source);

			case CatchAll c:
				// a catch-all keeps its slashes, so split the value and escape each part (Match drops empty parts too)
				var parts = GetValue(c.Name, values) is { } v
					? ParamType.DefaultFormatValue(v).Split(Sep, StringSplitOptions.RemoveEmptyEntries)
					: [];

				// a catch-all needs at least one segment
				if (parts.Length == 0)
				{
					return RouteValueIsMissing(c.Name, source);
				}

				if (parts.Any(IsDotSegment))
				{
					return RouteValueIsNotValid(c.Name, typeof(string), source);
				}

				foreach (var part in parts)
				{
					_ = used.Add(c.Name);
					_ = url.Append(Sep).Append(Uri.EscapeDataString(part));
				}
				return M.None;

			default:
				return M.None;
		}
	}

	/// <summary>
	/// Format, check and escape a parameter's value from <paramref name="values"/>, then add it to the URL path
	/// and the parameter's name to <paramref name="used"/>.
	/// </summary>
	/// <param name="url">URL path, which the value is appended to.</param>
	/// <param name="used">Names of the parameters the path used (case is ignored).</param>
	/// <param name="name">Parameter name.</param>
	/// <param name="type">Parameter type, which the formatted value must parse as.</param>
	/// <param name="values">Values passed to <see cref="Url(string, ReadOnlySpan{ValueTuple{string, object}})"/>.</param>
	/// <param name="source">Route template, for the failure message.</param>
	/// <returns>
	/// <see cref="None"/> once the value has been added; or a failure, adding nothing, if there is no value or it is
	/// <see langword="null"/>, or if the formatted value is empty, contains <c>/</c> or does not parse as <paramref name="type"/>.
	/// </returns>
	private static Maybe<Failure> AppendParam(StringBuilder url, HashSet<string> used, string name, ParamType type, ReadOnlySpan<(string key, object? val)> values, string source)
	{
		switch (GetValue(name, values))
		{
			case null:
				return RouteValueIsMissing(name, source);

			case { } v when type.FormatValue(v) is { Length: > 0 } s && !s.Contains(Sep) && !IsDotSegment(s) && type.TryParse(s, out _):
				_ = used.Add(name);
				_ = url.Append(Sep).Append(Uri.EscapeDataString(s));
				return M.None;

			default:
				return RouteValueIsNotValid(name, type.Type, source);
		}
	}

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
				.Append(Uri.EscapeDataString(ParamType.DefaultFormatValue(val)));
			first = false;
		}
	}

	/// <summary>
	/// Whether a segment is <c>.</c> or <c>..</c>, which a browser resolves before it sends the request, so the URL would
	/// go to another page.
	/// </summary>
	/// <param name="segment">Path segment, before it is escaped.</param>
	/// <returns><see langword="true"/> if the segment can't be used in a URL.</returns>
	// escaping can't help: a browser reads %2e%2e as .. too (#253)
	private static bool IsDotSegment(string segment) =>
		segment is "." or "..";

	[Failure("Route name cannot be null or empty.", Kind = HttpKind.InternalServerErrorName)]
	private static partial Failure RouteNameCannotBeNullOrEmpty();

	[Failure("Route '{Name}' not found.", Kind = HttpKind.InternalServerErrorName)]
	private static partial Failure RouteNotFound(string name);

	[Failure("Route value {Name} is missing for {Route}.", Kind = HttpKind.InternalServerErrorName)]
	private static partial Failure RouteValueIsMissing(string name, string route);

	[Failure("Route value {Name} is not a valid {Type} for {Route}.", Kind = HttpKind.InternalServerErrorName)]
	private static partial Failure RouteValueIsNotValid(string name, Type type, string route);
}
