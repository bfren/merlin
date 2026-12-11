// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using Wrap;
using Wrap.Extensions;
using Wrap.Linq;

namespace Merlin.Extensions;

public static partial class ReqExtensions
{
	/// <summary>
	/// Get a required query string value, parsed as <typeparamref name="T"/>.
	/// </summary>
	/// <remarks>
	/// Values parse with the invariant culture. A repeated key (<c>?page=1&amp;page=2</c>) uses the first value (use
	/// <see cref="QueryAll{T}(Req, string)"/> for every value), and an empty value (<c>?page=</c>) is missing.
	/// </remarks>
	/// <typeparam name="T">Value type.</typeparam>
	/// <param name="this">Request.</param>
	/// <param name="name">Query string key (case is ignored).</param>
	/// <returns>The parsed value, or an <see cref="FailureKind.Invalid"/> failure if the key is missing or empty, or
	/// its value cannot be parsed.</returns>
	public static Result<T> Query<T>(this Req @this, string name)
		where T : IParsable<T> =>
		QueryOrNone<T>(@this, name) switch
		{
			Ok<Maybe<T>>(Some<T>(var v)) =>
				v,

			Ok<Maybe<T>>(None) =>
				QueryValueIsMissing(name),

			Failure f =>
				f
		};

	[Failure("Query value {Name} is missing.", Kind = nameof(FailureKind.Invalid))]
	private static partial Failure QueryValueIsMissing(string name);

	[Failure("Query value {Name} is not a valid {Type}.", Kind = nameof(FailureKind.Invalid))]
	private static partial Failure QueryValueIsIncorrectType(string name, Type type);

	/// <summary>
	/// Get an optional query string value, parsed as <typeparamref name="T"/>.
	/// </summary>
	/// <remarks>
	/// Values parse with the invariant culture. A repeated key (<c>?page=1&amp;page=2</c>) uses the first value (use
	/// <see cref="QueryAll{T}(Req, string)"/> for every value), and an empty value (<c>?page=</c>) is missing.
	/// </remarks>
	/// <typeparam name="T">Value type.</typeparam>
	/// <param name="this">Request.</param>
	/// <param name="name">Query string key (case is ignored).</param>
	/// <returns>
	/// Some value; None if the key is missing or its value is empty; or an <see cref="FailureKind.Invalid"/> failure
	/// if its value cannot be parsed.
	/// </returns>
	public static Result<Maybe<T>> QueryOrNone<T>(this Req @this, string name)
		where T : IParsable<T> =>
		@this.Query.TryGetValue(name, out var x) switch
		{
			// an empty value (?page= or ?page) is missing: a GET form sends every field, so it means the field was
			// left blank
			true when !string.IsNullOrEmpty(x[0]) =>
				T.TryParse(x[0], CultureInfo.InvariantCulture, out var v) switch
				{
					true =>
						M.Wrap(v),

					false =>
						QueryValueIsIncorrectType(name, typeof(T))
				},

			_ =>
				default(Maybe<T>)
		};

	/// <summary>
	/// Get every valid query string value for a key, parsed as <typeparamref name="T"/>.
	/// </summary>
	/// <remarks>
	/// Values parse with the invariant culture and keep their order in the query string, duplicates included. An
	/// empty value (<c>?tag=</c> or <c>?tag</c>) is skipped, for every type, and so is a value that cannot be parsed:
	/// unlike <see cref="Query{T}(Req, string)"/>, an invalid value is not a failure, so <c>?id=1&amp;id=abc</c> gives
	/// <c>[1]</c> for <see langword="int"/>.
	/// </remarks>
	/// <typeparam name="T">Value type.</typeparam>
	/// <param name="this">Request.</param>
	/// <param name="name">Query string key (case is ignored).</param>
	/// <returns>Every valid value, in order; or an empty list if the key is missing or none of its values is
	/// valid.</returns>
	public static IReadOnlyList<T> QueryAll<T>(this Req @this, string name)
		where T : IParsable<T> =>
		@this.Query.TryGetValue(name, out var x) switch
		{
			true =>
				x.Where(s => !string.IsNullOrEmpty(s))
					.Select(s => T.TryParse(s, CultureInfo.InvariantCulture, out var v) ? M.Wrap(v) : M.None)
					.Values()
					.ToImmutableList(),

			false =>
				[]
		};
}
