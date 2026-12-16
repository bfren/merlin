// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using Wrap;

namespace Merlin.Domain;

/// <summary>
/// The rules for reading a value from request text, shared by every binder and by route params (#128), so the same text
/// means the same value wherever it was sent.
/// </summary>
/// <remarks>
/// Numbers (the types in <see cref="Rules"/>) have an optional sign, and no spaces or group separators. Dates and times
/// are ISO 8601. GUIDs have hyphens. A <see langword="bool"/> is read as a checkbox. Any other type uses its own parser,
/// with the invariant culture.
/// </remarks>
internal static class TextParser
{
	/// <summary>
	/// Attempt to read text as a <typeparamref name="T"/>.
	/// </summary>
	/// <typeparam name="T">Value type.</typeparam>
	/// <param name="text">Text.</param>
	/// <param name="value">The value, if successful.</param>
	/// <returns>True if the text was read.</returns>
	internal delegate bool TryRead<T>(ReadOnlySpan<char> text, [MaybeNullWhen(false)] out T value);

	/// <summary>
	/// Whole numbers: an optional sign and digits.
	/// </summary>
	private const NumberStyles Whole =
		NumberStyles.AllowLeadingSign;

	/// <summary>
	/// Numbers with a fraction: whole numbers, with an optional decimal point and exponent.
	/// </summary>
	private const NumberStyles Fraction =
		NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent;

	/// <summary>
	/// Length of a GUID with hyphens.
	/// </summary>
	private const int GuidLength =
		36;

	/// <summary>
	/// Digits in the smallest fraction of a second .NET can hold (a tick).
	/// </summary>
	private const int MaxFractionDigits =
		7;

	/// <summary>
	/// ISO 8601 date.
	/// </summary>
	private const string DateFormat =
		"yyyy-MM-dd";

	/// <summary>
	/// ISO 8601 times: minutes, with optional seconds and fraction - <c>&lt;input type="time"&gt;</c> sends <c>10:30</c>.
	/// </summary>
	private static readonly string[] TimeFormats =
		["HH':'mm", "HH':'mm':'ss.FFFFFFF"];

	/// <summary>
	/// ISO 8601 dates with a time: minutes, with optional seconds and fraction, and an optional offset.
	/// </summary>
	private static readonly string[] MomentFormats =
		[
			"yyyy-MM-dd'T'HH':'mmK", "yyyy-MM-dd'T'HH':'mm':'ss.FFFFFFFK",
			"yyyy-MM-dd'T'HH':'mmzz", "yyyy-MM-dd'T'HH':'mm':'ss.FFFFFFFzz"   // an offset in hours only (+05)
		];

	/// <summary>
	/// <see cref="MomentFormats"/>, or a date on its own, which is midnight - <c>&lt;input type="date"&gt;</c> sends one.
	/// </summary>
	private static readonly string[] ClockFormats =
		[DateFormat, .. MomentFormats];

	/// <summary>
	/// The types with rules of their own, each with a <see cref="TryRead{T}"/> for that type.
	/// </summary>
	private static readonly FrozenDictionary<Type, Delegate> Rules =
		new Dictionary<Type, Delegate>
		{
			[typeof(sbyte)] = Number<sbyte>(Whole),
			[typeof(byte)] = Number<byte>(Whole),
			[typeof(short)] = Number<short>(Whole),
			[typeof(ushort)] = Number<ushort>(Whole),
			[typeof(int)] = Number<int>(Whole),
			[typeof(uint)] = Number<uint>(Whole),
			[typeof(long)] = Number<long>(Whole),
			[typeof(ulong)] = Number<ulong>(Whole),
			[typeof(float)] = Number<float>(Fraction),
			[typeof(double)] = Number<double>(Fraction),
			[typeof(decimal)] = Number<decimal>(Fraction),
			[typeof(bool)] = new TryRead<bool>(TryReadCheckbox),

			// Guid.TryParseExact ignores spaces around the text, so check the length too
			[typeof(Guid)] = new TryRead<Guid>(static (s, out v) =>
			{
				v = default;
				return s.Length == GuidLength && Guid.TryParseExact(s, "D", out v);
			}),

			[typeof(DateOnly)] = new TryRead<DateOnly>(static (s, out v) =>
				DateOnly.TryParseExact(s, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out v)),

			[typeof(TimeOnly)] = new TryRead<TimeOnly>(static (s, out v) =>
				TimeOnly.TryParseExact(CutFraction(s), TimeFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out v)),

			// a moment: without an offset it is UTC, not the server's time zone
			[typeof(DateTimeOffset)] = new TryRead<DateTimeOffset>(static (s, out v) =>
				DateTimeOffset.TryParseExact(CutFraction(s), MomentFormats, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out v)),

			// a clock reading: without an offset it has no zone, and with one it is converted to UTC
			[typeof(DateTime)] = new TryRead<DateTime>(static (s, out v) =>
				DateTime.TryParseExact(CutFraction(s), ClockFormats, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out v))
		}.ToFrozenDictionary();

	/// <summary>
	/// Cut a fraction of a second to the 7 digits .NET can hold, because Go and Java write 9.
	/// </summary>
	/// <param name="text">ISO 8601 time, with or without a date.</param>
	/// <returns>The text, with any later digits of the fraction removed.</returns>
	private static ReadOnlySpan<char> CutFraction(ReadOnlySpan<char> text)
	{
		var start = text.IndexOf('.') + 1;
		if (start == 0)
		{
			return text;
		}

		var length = text[start..].IndexOfAnyExceptInRange('0', '9') is var i and >= 0
			? i
			: text.Length - start;

		return length > MaxFractionDigits
			? string.Concat(text[..(start + MaxFractionDigits)], text[(start + length)..])
			: text;
	}

	/// <summary>
	/// Build the rule for a number type.
	/// </summary>
	/// <typeparam name="T">Number type.</typeparam>
	/// <param name="style">What the text can contain.</param>
	/// <returns>The rule.</returns>
	private static TryRead<T> Number<T>(NumberStyles style)
		where T : INumberBase<T> =>
		(s, [MaybeNullWhen(false)] out v) => T.TryParse(s, style, CultureInfo.InvariantCulture, out v);

	/// <summary>
	/// Read a checkbox value, ignoring case: one with no <c>value</c> attribute sends <c>on</c>.
	/// </summary>
	/// <param name="text">Text.</param>
	/// <param name="value">The value, if successful.</param>
	/// <returns>True if the text is a checkbox value.</returns>
	private static bool TryReadCheckbox(ReadOnlySpan<char> text, out bool value)
	{
		value = Is(text, "on") || Is(text, "true") || Is(text, "1");
		return value || Is(text, "off") || Is(text, "false") || Is(text, "0");

		static bool Is(ReadOnlySpan<char> text, string word) =>
			text.Equals(word, StringComparison.OrdinalIgnoreCase);
	}

	/// <summary>
	/// Read text as a <typeparamref name="T"/>.
	/// </summary>
	/// <typeparam name="T">Value type.</typeparam>
	/// <param name="text">Text.</param>
	/// <returns>The value, or None if the text is not a <typeparamref name="T"/>.</returns>
	internal static Maybe<T> Parse<T>(string? text)
		where T : IParsable<T> =>
		Rules.TryGetValue(typeof(T), out var rule) && rule is TryRead<T> tryRead
			? tryRead(text, out var value) ? value : M.None
			: M.Parse<T>(text, CultureInfo.InvariantCulture);

	/// <summary>
	/// Attempt to read text in place as a <typeparamref name="T"/>.
	/// </summary>
	/// <typeparam name="T">Value type.</typeparam>
	/// <param name="text">Text.</param>
	/// <param name="value">The value, if successful.</param>
	/// <returns>True if the text was read.</returns>
	internal static bool TryParse<T>(ReadOnlySpan<char> text, [MaybeNullWhen(false)] out T value)
		where T : ISpanParsable<T> =>
		Rules.TryGetValue(typeof(T), out var rule) && rule is TryRead<T> tryRead
			? tryRead(text, out value)
			: T.TryParse(text, CultureInfo.InvariantCulture, out value);
}
