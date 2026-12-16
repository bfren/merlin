// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using Merlin.Domain;
using Microsoft.Extensions.Primitives;
using Microsoft.Net.Http.Headers;
using Wrap;

namespace Merlin.Extensions;

public static partial class ReqExtensions
{
	/// <summary>
	/// Get a required request header, parsed as <typeparamref name="T"/>.
	/// </summary>
	/// <remarks>
	/// Values parse as they do for <see cref="Query{T}(Req, string)"/>, and a <see cref="DateTimeOffset"/> or
	/// <see cref="DateTime"/> (in UTC) can also be an HTTP date (<c>Wed, 21 Oct 2026 07:28:00 GMT</c>). A repeated header
	/// is joined with <c>", "</c> before it is parsed, as RFC 9110 treats repeated lines of a list header
	/// (<c>Accept: a</c> then <c>Accept: b</c> gives <c>"a, b"</c>). An empty value is missing.
	/// </remarks>
	/// <typeparam name="T">Value type.</typeparam>
	/// <param name="this">Request.</param>
	/// <param name="name">Header name (case is ignored).</param>
	/// <returns>The parsed value, or a <see cref="HttpKind.BadRequest"/> failure if the header is missing or empty, or
	/// its value cannot be parsed.</returns>
	public static Result<T> Header<T>(this Req @this, string name)
		where T : IParsable<T> =>
		HeaderOrNone<T>(@this, name) switch
		{
			Ok<Maybe<T>>(Some<T>(var v)) =>
				v,

			Ok<Maybe<T>>(None) =>
				HeaderIsMissing(name),

			Failure f =>
				f
		};

	[Failure("Header {Name} is missing.", Kind = HttpKind.BadRequestName)]
	private static partial Failure HeaderIsMissing(string name);

	[Failure("Header {Name} is not a valid {Type}.", Kind = HttpKind.BadRequestName)]
	private static partial Failure HeaderIsIncorrectType(string name, Type type);

	/// <summary>
	/// Get an optional request header, parsed as <typeparamref name="T"/>.
	/// </summary>
	/// <remarks>
	/// Values parse as they do for <see cref="Query{T}(Req, string)"/>, and a <see cref="DateTimeOffset"/> or
	/// <see cref="DateTime"/> (in UTC) can also be an HTTP date (<c>Wed, 21 Oct 2026 07:28:00 GMT</c>). A repeated header
	/// is joined with <c>", "</c> before it is parsed, as RFC 9110 treats repeated lines of a list header
	/// (<c>Accept: a</c> then <c>Accept: b</c> gives <c>"a, b"</c>). An empty value is missing.
	/// </remarks>
	/// <typeparam name="T">Value type.</typeparam>
	/// <param name="this">Request.</param>
	/// <param name="name">Header name (case is ignored).</param>
	/// <returns>
	/// Some value; None if the header is missing or its value is empty; or a <see cref="HttpKind.BadRequest"/>
	/// failure if its value cannot be parsed.
	/// </returns>
	public static Result<Maybe<T>> HeaderOrNone<T>(this Req @this, string name)
		where T : IParsable<T> =>
		@this.Headers.TryGetValue(name, out var x) switch
		{
			// an empty value is missing, as for query values and cookies
			true when !StringValues.IsNullOrEmpty(x) =>
				// one value is the usual case, and needs no array to join
				ParseHeader<T>(x.Count == 1 ? x[0] : string.Join(", ", x.ToArray())) switch
				{
					None =>
						HeaderIsIncorrectType(name, typeof(T)),

					{ } v =>
						v
				},

			_ =>
				default(Maybe<T>)
		};

	/// <summary>
	/// Parse a header value, also reading a <see cref="DateTimeOffset"/> or a UTC <see cref="DateTime"/> from an HTTP date
	/// (<c>Wed, 21 Oct 2026 07:28:00 GMT</c>), which is how HTTP writes dates in its own headers.
	/// </summary>
	/// <typeparam name="T">Value type.</typeparam>
	/// <param name="value">Header value.</param>
	/// <returns>The value, or None if it cannot be parsed.</returns>
	private static Maybe<T> ParseHeader<T>(string? value)
		where T : IParsable<T> =>
		(typeof(T) == typeof(DateTimeOffset) || typeof(T) == typeof(DateTime)) && HeaderUtilities.TryParseDate(value, out var date)
			? date is T moment
				? moment
				: date.UtcDateTime is T clock ? clock : M.None
			: TextParser.Parse<T>(value);
}
