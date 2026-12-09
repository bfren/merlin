// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.Globalization;
using Wrap;

namespace Merlin.Extensions;

public static partial class ReqExtensions
{
	/// <summary>
	/// Get a required request header, parsed as <typeparamref name="T"/>.
	/// </summary>
	/// <remarks>
	/// Values parse with the invariant culture. A repeated header is joined with <c>", "</c> before it is parsed, as
	/// RFC 9110 treats repeated lines of a list header (<c>Accept: a</c> then <c>Accept: b</c> gives <c>"a, b"</c>).
	/// </remarks>
	/// <typeparam name="T">Value type.</typeparam>
	/// <param name="this">Request.</param>
	/// <param name="name">Header name (case is ignored).</param>
	/// <returns>The parsed value, or an <see cref="FailureKind.Invalid"/> failure if the header is missing or its value
	/// cannot be parsed.</returns>
	public static Result<T> Header<T>(this Req @this, string name)
		where T : IParsable<T> =>
		HeaderOrNone<T>(@this, name) switch
		{
			Ok<Maybe<T>>(Some<T>(var x)) =>
				x,

			Failure f =>
				f,

			_ =>
				HeaderMissingOrInvalidType(name, typeof(T))
		};

	[Failure("Header {Name} is missing or not a valid {Type}.", Kind = nameof(FailureKind.Invalid))]
	private static partial Failure HeaderMissingOrInvalidType(string name, Type type);

	/// <summary>
	/// Get an optional request header, parsed as <typeparamref name="T"/>.
	/// </summary>
	/// <remarks>
	/// Values parse with the invariant culture. A repeated header is joined with <c>", "</c> before it is parsed, as
	/// RFC 9110 treats repeated lines of a list header (<c>Accept: a</c> then <c>Accept: b</c> gives <c>"a, b"</c>).
	/// </remarks>
	/// <typeparam name="T">Value type.</typeparam>
	/// <param name="this">Request.</param>
	/// <param name="name">Header name (case is ignored).</param>
	/// <returns>
	/// Some value; None if the header is missing; or an <see cref="FailureKind.Invalid"/> failure if its value cannot
	/// be parsed.
	/// </returns>
	public static Result<Maybe<T>> HeaderOrNone<T>(this Req @this, string name)
		where T : IParsable<T> =>
		@this.Http.Request.Headers.TryGetValue(name, out var x) switch
		{
			// one value is the usual case, and needs no array to join
			true when T.TryParse(x.Count == 1 ? x[0] : string.Join(", ", x.ToArray()), CultureInfo.InvariantCulture, out var y) =>
				M.Wrap(y),

			false =>
				default(Maybe<T>),

			_ =>
				HeaderMissingOrInvalidType(name, typeof(T))
		};
}
