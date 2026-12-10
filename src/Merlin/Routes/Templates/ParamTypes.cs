// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Merlin.Domain;

namespace Merlin.Routes.Templates;

/// <summary>
/// The param types route templates can use, e.g. <c>int</c> in <c>{id:int}</c>.
/// </summary>
/// <remarks>
/// <para>
/// Built in: <c>int</c>, <c>guid</c>, <c>bool</c>, <c>dateonly</c> and <c>timeonly</c> (priority 10), <c>long</c> and
/// <c>datetime</c> (20), <c>decimal</c> (30), <c>double</c> (40), and <c>string</c> (100), which an untyped <c>{name}</c>
/// uses. Names ignore case. Values parse and format with the invariant culture, whatever the app's
/// <c>F.DisplayCulture</c> or the server's culture, because clients write URLs that way whatever the user's locale.
/// </para>
/// <para>
/// Numbers follow each type's own parsing rules, with the invariant symbols. <c>int</c> and <c>long</c> accept digits,
/// a leading sign and surrounding spaces. <c>decimal</c> and <c>double</c> also accept a <c>.</c> decimal point, and the
/// <c>,</c> group separator without checking group sizes, so <c>1,000</c> is 1000 and <c>1,5</c> is 15. <c>double</c>
/// also accepts exponents (<c>1e5</c>), <c>NaN</c> and <c>Infinity</c>; <c>decimal</c> accepts neither.
/// </para>
/// <para>
/// Dates and times are ISO 8601, read in exact forms with no spaces around them. <c>dateonly</c> is <c>yyyy-MM-dd</c>
/// only. <c>timeonly</c> is written <c>HH:mm:ss</c>, with fractional seconds when there are any, and reads <c>HH:mm</c>
/// too (what <c>&lt;input type="time"&gt;</c> sends). <c>datetime</c> is a <see cref="DateTimeOffset"/>,
/// written in the round-trip <c>O</c> form: an offset is kept as sent, and a value without one is UTC, not the server's
/// time zone. It reads <c>yyyy-MM-ddTHH:mm</c>, with optional seconds and fractional seconds, and an optional <c>Z</c> or
/// offset: what <c>&lt;input type="datetime-local"&gt;</c>, JavaScript's <c>toISOString()</c> and the <c>O</c> form send.
/// A space instead of <c>T</c>, a plain date (use <c>dateonly</c>) and a time on its own do not match. To build a URL,
/// pass a <see cref="DateTimeOffset"/> (or text): a <see cref="DateTime"/> does not say which instant it means, so it is
/// not a valid value.
/// </para>
/// <para>
/// Priority only matters between sibling parameters: routes with a parameter in the same position, under the same path,
/// for the same method.
/// </para>
/// </remarks>
public sealed partial class ParamTypes
{
	/// <summary>
	/// ISO 8601 date, used to parse and format <c>dateonly</c> values.
	/// </summary>
	internal const string DateOnlyFormat =
		"yyyy-MM-dd";

	/// <summary>
	/// ISO 8601 round-trip date and time, with offset, used to format <c>datetime</c> values.
	/// </summary>
	internal const string DateTimeFormat =
		"O";

	/// <summary>
	/// ISO 8601 date and time with no zone, used to format a <see cref="DateTime"/> that has no param type (a query or
	/// catch-all value): a <see cref="DateTime"/> is a clock time, and with a zone <see cref="DateTime.TryParse(string?, IFormatProvider?, out DateTime)"/>
	/// would read it back converted to the server's time zone.
	/// </summary>
	internal const string ZonelessDateTimeFormat =
		"yyyy-MM-dd'T'HH':'mm':'ss.FFFFFFF";

	/// <summary>
	/// ISO 8601 time, used to format <c>timeonly</c> values: fractional seconds are written only when there are any, and
	/// <c>:</c> is quoted because unquoted it means the culture's time separator.
	/// </summary>
	internal const string TimeOnlyFormat =
		"HH':'mm':'ss.FFFFFFF";

	/// <summary>
	/// ISO 8601 date and time forms <c>datetime</c> accepts: minutes, with optional seconds and fraction, and an optional
	/// offset (without one, the value is UTC).
	/// </summary>
	private static readonly string[] DateTimeParseFormats =
		["yyyy-MM-dd'T'HH':'mmK", "yyyy-MM-dd'T'HH':'mm':'ss.FFFFFFFK"];

	/// <summary>
	/// ISO 8601 time forms <c>timeonly</c> accepts: minutes, with optional seconds and fraction - <c>&lt;input type="time"&gt;</c>
	/// sends <c>10:30</c>.
	/// </summary>
	private static readonly string[] TimeOnlyParseFormats =
		["HH':'mm", TimeOnlyFormat];

	private readonly Dictionary<string, ParamType> types = new(StringComparer.OrdinalIgnoreCase)
	{
		["int"] = ParamType.Create<int>("int", 10),
		["long"] = ParamType.Create<long>("long", 20),
		["decimal"] = ParamType.Create<decimal>("decimal", 30),
		["double"] = ParamType.Create<double>("double", 40),
		["guid"] = ParamType.Create<Guid>("guid", 10),
		["bool"] = ParamType.Create<bool>("bool", 10),
		["dateonly"] = new("dateonly", typeof(DateOnly), 10, static (s, [NotNullWhen(true)] out v) =>
		{
			var ok = DateOnly.TryParseExact(s, DateOnlyFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d);
			v = ok ? d : null;
			return ok;
		}, FormatWith<DateOnly>(DateOnlyFormat)),
		["timeonly"] = new("timeonly", typeof(TimeOnly), 10, static (s, [NotNullWhen(true)] out v) =>
		{
			var ok = TimeOnly.TryParseExact(s, TimeOnlyParseFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var t);
			v = ok ? t : null;
			return ok;
		}, FormatWith<TimeOnly>(TimeOnlyFormat)),
		["datetime"] = new("datetime", typeof(DateTimeOffset), 20, static (s, [NotNullWhen(true)] out v) =>
		{
			var ok = DateTimeOffset.TryParseExact(s, DateTimeParseFormats, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var d);
			v = ok ? d : null;
			return ok;
		}, static v => v switch
		{
			DateTimeOffset x =>
				x.ToString(DateTimeFormat, CultureInfo.InvariantCulture),

			// a DateTime does not say which instant it means, so write nothing and let building the URL fail
			DateTime =>
				string.Empty,

			_ =>
				ParamType.DefaultFormatValue(v)
		}),
		["string"] = ParamType.Create<string>("string", 100)   // the default for {name}
	};

	/// <summary>
	/// Build a formatter that writes a <typeparamref name="T"/> with <paramref name="format"/> and the invariant culture,
	/// and any other value as <see cref="ParamType.DefaultFormatValue"/> does.
	/// </summary>
	/// <typeparam name="T">Value type.</typeparam>
	/// <param name="format">Format string.</param>
	/// <returns>A formatter.</returns>
	private static FormatValue FormatWith<T>(string format)
		where T : IFormattable =>
		v => v switch
		{
			T x =>
				x.ToString(format, CultureInfo.InvariantCulture),

			_ =>
				ParamType.DefaultFormatValue(v)
		};

	/// <summary>
	/// Get a param type by name.
	/// </summary>
	/// <param name="name">Param type name.</param>
	/// <returns>The param type.</returns>
	/// <exception cref="InvalidOperationException">No param type called <paramref name="name"/> exists.</exception>
	internal ParamType Get(string name) =>
		types.TryGetValue(name, out var t)
			? t
			: throw new InvalidOperationException($"Unknown route param type '{name}'.");
}
