// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Merlin.Domain;

namespace Merlin.Routes.Templates;

/// <summary>
/// A type route parameters can be declared as, e.g. <c>int</c> in <c>{id:int}</c>.
/// </summary>
/// <param name="Name">Name used in route templates.</param>
/// <param name="Type">Type that values are parsed into.</param>
/// <param name="Priority">Order in which sibling parameters are tried during matching - lower first.</param>
/// <param name="TryParse">Parser for segment text.</param>
/// <param name="FormatValue">Formatter for a value, used to build URLs: it should write text <paramref name="TryParse"/> reads.</param>
public sealed record class ParamType(string Name, Type Type, int Priority, TryParseValue TryParse, FormatValue FormatValue)
{
	/// <summary>
	/// Format a value with the invariant culture: dates and times as ISO 8601 (the formats in <see cref="ParamTypes"/>,
	/// with a <see cref="DateTime"/> written as a clock time with no zone), other <see cref="IFormattable"/> values with no
	/// format string, and anything else with <see cref="object.ToString"/>.
	/// </summary>
	internal static readonly FormatValue DefaultFormatValue =
		v => v switch
		{
			IFormattable x =>
				x switch
				{
					DateOnly y =>
						y.ToString(ParamTypes.DateOnlyFormat, CultureInfo.InvariantCulture),

					DateTime y =>
						y.ToString(ParamTypes.ZonelessDateTimeFormat, CultureInfo.InvariantCulture),

					DateTimeOffset y =>
						y.ToString(ParamTypes.DateTimeFormat, CultureInfo.InvariantCulture),

					TimeOnly y =>
						y.ToString(ParamTypes.TimeOnlyFormat, CultureInfo.InvariantCulture),

					{ } y =>
						y.ToString(null, CultureInfo.InvariantCulture),
				},

			_ =>
				v?.ToString() ?? string.Empty
		};

	/// <summary>
	/// Create a param type from any <see cref="ISpanParsable{TSelf}"/> type, parsing the segment in place, and
	/// formatting values with the invariant culture.
	/// </summary>
	/// <remarks>
	/// Number, date, time, <see cref="Guid"/> and <see langword="bool"/> types parse by the rules the binders use for query
	/// values; any other type uses its own parser, with the invariant culture.
	/// </remarks>
	/// <typeparam name="T">Value type.</typeparam>
	/// <param name="name">Name used in route templates.</param>
	/// <param name="priority">Order in which sibling parameters are tried during matching - lower first.</param>
	/// <returns>A param type.</returns>
	internal static ParamType Create<T>(string name, int priority)
		where T : ISpanParsable<T> =>
		Create<T>(name, priority, DefaultFormatValue);

	/// <summary>
	/// Create a param type from any <see cref="ISpanParsable{TSelf}"/> type, parsing the segment in place.
	/// </summary>
	/// <remarks>
	/// Number, date, time, <see cref="Guid"/> and <see langword="bool"/> types parse by the rules the binders use for query
	/// values; any other type uses its own parser, with the invariant culture.
	/// </remarks>
	/// <typeparam name="T">Value type.</typeparam>
	/// <param name="name">Name used in route templates.</param>
	/// <param name="priority">Order in which sibling parameters are tried during matching - lower first.</param>
	/// <param name="formatValue">Formatter for a value, used to build URLs: it should write text the parser reads.</param>
	/// <returns>A param type.</returns>
	// ISpanParsable<T>, not IParsable<T>, so that no substring is made only to try a parser (#4)
	internal static ParamType Create<T>(string name, int priority, FormatValue formatValue)
		where T : ISpanParsable<T> =>
		new(name, typeof(T), priority, (s, [NotNullWhen(true)] out v) =>
		{
			if (TextParser.TryParse<T>(s, out var t))
			{
				v = t;
				return true;
			}

			v = null;
			return false;
		}, formatValue);
}
