// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.Collections.Immutable;
using System.Linq;
using Wrap;
using Wrap.Extensions;

namespace Merlin.Routes.Templates;

/// <summary>
/// A parsed and validated route template.
/// </summary>
/// <param name="Source">Template with one <c>/</c> before each segment and none after, e.g. <c>/posts/{id:int}</c> (<c>/</c> for the root).</param>
/// <param name="Segments">Parsed segments, in path order.</param>
internal sealed record class Template(string Source, ImmutableArray<Segment> Segments)
{
	/// <summary>
	/// Parse and validate a route template.
	/// </summary>
	/// <remarks>
	/// Empty segments and whitespace around each segment are dropped, so <c>posts//{id:int}/</c> parses the same as <c>/posts/{id:int}</c>.
	/// </remarks>
	/// <param name="source">Route template, e.g. <c>/posts/{id:int}</c>.</param>
	/// <param name="types">Param types the template can use.</param>
	/// <returns>The parsed template, with <see cref="Source"/> rebuilt from its segments.</returns>
	/// <exception cref="InvalidOperationException">The template is null, invalid, uses an unknown param type, or repeats a parameter name.</exception>
	public static Template Parse(string source, ParamTypes types)
	{
		// split the source into parts
		var parts = Router.Split(source);

		// rebuild the source template
		var template = $"{Router.Sep}{string.Join(Router.Sep, parts)}";

		// parse each segment
		var segments = parts
			.Select((p, i) => ParseSegment(p, isLast: i == parts.Length - 1, types, template))
			.ToImmutableArray();

		// ensure each part has a unique name
		var names = segments
			.FilterMap<Segment, string>(s => s switch
			{
				Param p =>
					p.Name,

				OptionalParam p =>
					p.Name,

				CatchAll p =>
					p.Name,

				Literal =>
					M.None
			})
			.ToList();

		if (names.Count != names.Distinct(StringComparer.OrdinalIgnoreCase).Count())
		{
			throw new InvalidOperationException($"'{template}' repeats a parameter name.");
		}

		// return the parsed and validated segment
		return new(template, segments);
	}

	/// <summary>
	/// Parse one part of a route template.
	/// </summary>
	/// <param name="part">Template part (between slashes).</param>
	/// <param name="isLast">Whether this is the last part (a catch-all must be).</param>
	/// <param name="types">Param types the template can use.</param>
	/// <param name="source">Route template, for error messages.</param>
	/// <returns>The parsed segment.</returns>
	/// <exception cref="InvalidOperationException">The part is invalid.</exception>
	private static Segment ParseSegment(string part, bool isLast, ParamTypes types, string source) =>
		part switch
		{
			['{', .. var inner, '}'] =>
				inner.Split(':') switch
				{
					[var name] when name.EndsWith('?') =>
						throw new InvalidOperationException($"'{source}': an optional parameter must have a type, e.g. {{slug:string?}}."),

					[var name] when name.Length > 0 =>
						new Param(name, types.Get("string")),

					[var name, "*"] when name.Length > 0 && isLast =>
						new CatchAll(name),

					[var _, "*?"] =>
						throw new InvalidOperationException($"'{source}': a catch-all must not be optional."),

					[var _, "*"] when !isLast =>
						throw new InvalidOperationException($"'{source}': a catch-all must be the last segment."),

					[var name, var type] when name.Length > 0 && type.EndsWith('?') =>
						isLast
							? new OptionalParam(name, types.Get(type[..^1]))
							: throw new InvalidOperationException($"'{source}': an optional parameter must be the last segment."),

					[var name, var type] when name.Length > 0 =>
						new Param(name, types.Get(type)),

					_ =>
						throw new InvalidOperationException($"'{source}': invalid parameter '{part}'.")
				},

			_ when part.AsSpan().IndexOfAny('{', '}') >= 0 =>
				throw new InvalidOperationException($"'{source}': unbalanced braces in '{part}'."),

			_ =>
				new Literal(part)
		};
}
