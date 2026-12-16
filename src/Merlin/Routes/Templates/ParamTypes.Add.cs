// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using Merlin.Domain;

namespace Merlin.Routes.Templates;

public sealed partial class ParamTypes
{
	/// <summary>
	/// Add a param type that formats values with the invariant culture.
	/// </summary>
	/// <typeparam name="T">Value type.</typeparam>
	/// <param name="name">Name used in route templates, e.g. <c>postid</c> for <c>{id:postid}</c>.</param>
	/// <param name="priority">Order among sibling parameters - lower is tried first (built-in types use 10-40, <c>bool</c> 60, <c>string</c> 100).</param>
	/// <exception cref="InvalidOperationException"><paramref name="name"/> is reserved.</exception>
	/// <exception cref="ArgumentException">A param type called <paramref name="name"/> already exists.</exception>
	public void Add<T>(string name, int priority = 50)
		where T : ISpanParsable<T> =>
		Add(ParamType.Create<T>(name, priority));

	/// <summary>
	/// Add a param type with its own formatter.
	/// </summary>
	/// <typeparam name="T">Value type.</typeparam>
	/// <param name="name">Name used in route templates, e.g. <c>postid</c> for <c>{id:postid}</c>.</param>
	/// <param name="priority">Order among sibling parameters - lower is tried first (built-in types use 10-40, <c>bool</c> 60, <c>string</c> 100).</param>
	/// <param name="formatValue">Formatter for a value, used to build URLs: it should write text the parser reads.</param>
	/// <exception cref="InvalidOperationException"><paramref name="name"/> is reserved.</exception>
	/// <exception cref="ArgumentException">A param type called <paramref name="name"/> already exists.</exception>
	public void Add<T>(string name, int priority, FormatValue formatValue)
		where T : ISpanParsable<T> =>
		Add(ParamType.Create<T>(name, priority, formatValue));

	/// <summary>
	/// Add a param type, using its name.
	/// </summary>
	/// <remarks>
	/// Use this for a type that needs its own parser, e.g. a <see cref="Guid"/> written without hyphens.
	/// </remarks>
	/// <param name="type">Param type.</param>
	/// <exception cref="InvalidOperationException">The type's name is reserved.</exception>
	/// <exception cref="ArgumentException">A param type with the same name already exists.</exception>
	public void Add(ParamType type)
	{
		// check for reserved names to avoid breaking segment parsing
		var reserved = new[] { "*" };
		if (reserved.Contains(type.Name))
		{
			throw new InvalidOperationException($"Route param types cannot be {string.Join(',', reserved)}.");
		}

		// throws on adding a duplicate
		types.Add(type.Name, type);
	}
}
