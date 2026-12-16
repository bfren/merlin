// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.Collections.Immutable;
using System.Linq;
using Merlin.Domain;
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
	/// <para>
	/// A repeated key (<c>?page=1&amp;page=2</c>) uses the first value (use <see cref="QueryAll{T}(Req, string)"/> for
	/// every value), and an empty value (<c>?page=</c>) is missing.
	/// </para>
	/// <para>
	/// Every binder that reads text, and every route param, parses it by the same strict rules, whatever the server's
	/// culture or time zone:
	/// </para>
	/// <list type="bullet">
	/// <item><description>Numbers (<see langword="byte"/> to <see langword="long"/>, signed or unsigned,
	/// <see langword="float"/>, <see langword="double"/> and <see langword="decimal"/>) have an optional sign, and no
	/// spaces or group separators, so <c>1,5</c> is not valid. The last three also accept a <c>.</c> decimal point and an
	/// exponent.</description></item>
	/// <item><description>A <see langword="bool"/> is read as a checkbox: <c>on</c>, <c>true</c> and <c>1</c>, or
	/// <c>off</c>, <c>false</c> and <c>0</c>, ignoring case.</description></item>
	/// <item><description>A <see cref="Guid"/> needs its hyphens, and has no braces.</description></item>
	/// <item><description>Dates and times are ISO 8601. A <see cref="DateTimeOffset"/> keeps its offset, and without one is
	/// UTC; it needs a time. A <see cref="DateTime"/> with an offset is converted to UTC, and without one has no zone; a
	/// date on its own is midnight.</description></item>
	/// <item><description>Any other type uses its own parser, with the invariant culture.</description></item>
	/// </list>
	/// </remarks>
	/// <typeparam name="T">Value type.</typeparam>
	/// <param name="this">Request.</param>
	/// <param name="name">Query string key (case is ignored).</param>
	/// <returns>The parsed value, or a <see cref="HttpKind.BadRequest"/> failure if the key is missing or empty, or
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

	[Failure("Query value {Name} is missing.", Kind = HttpKind.BadRequestName)]
	private static partial Failure QueryValueIsMissing(string name);

	[Failure("Query value {Name} is not a valid {Type}.", Kind = HttpKind.BadRequestName)]
	private static partial Failure QueryValueIsIncorrectType(string name, Type type);

	/// <summary>
	/// Get an optional query string value, parsed as <typeparamref name="T"/>.
	/// </summary>
	/// <remarks>
	/// Values parse as they do for <see cref="Query{T}(Req, string)"/>. A repeated key (<c>?page=1&amp;page=2</c>) uses
	/// the first value (use <see cref="QueryAll{T}(Req, string)"/> for every value), and an empty value (<c>?page=</c>)
	/// is missing.
	/// </remarks>
	/// <typeparam name="T">Value type.</typeparam>
	/// <param name="this">Request.</param>
	/// <param name="name">Query string key (case is ignored).</param>
	/// <returns>
	/// Some value; None if the key is missing or its value is empty; or a <see cref="HttpKind.BadRequest"/> failure
	/// if its value cannot be parsed.
	/// </returns>
	public static Result<Maybe<T>> QueryOrNone<T>(this Req @this, string name)
		where T : IParsable<T> =>
		@this.Query.TryGetValue(name, out var x) switch
		{
			// an empty value (?page= or ?page) is missing: a GET form sends every field, so it means the field was
			// left blank
			true when !string.IsNullOrEmpty(x[0]) =>
				TextParser.Parse<T>(x[0]) switch
				{
					None =>
						QueryValueIsIncorrectType(name, typeof(T)),

					{ } v =>
						v
				},

			_ =>
				default(Maybe<T>)
		};

	/// <summary>
	/// Get every valid query string value for a key, parsed as <typeparamref name="T"/>.
	/// </summary>
	/// <remarks>
	/// Values parse as they do for <see cref="Query{T}(Req, string)"/>, and keep their order in the query string,
	/// duplicates included. An empty value (<c>?tag=</c> or <c>?tag</c>) is skipped, for every type, and so is a value
	/// that cannot be parsed: unlike there, an invalid value is not a failure, so <c>?id=1&amp;id=abc</c> gives
	/// <c>[1]</c> for <see langword="int"/>.
	/// </remarks>
	/// <typeparam name="T">Value type.</typeparam>
	/// <param name="this">Request.</param>
	/// <param name="name">Query string key (case is ignored).</param>
	/// <returns>Every valid value, in order; or an empty list if the key is missing or none of its values is
	/// valid.</returns>
	public static ImmutableArray<T> QueryAll<T>(this Req @this, string name)
		where T : IParsable<T> =>
		@this.Query.TryGetValue(name, out var x) switch
		{
			true =>
				[.. x.Where(s => !string.IsNullOrEmpty(s)).FilterMap(s => TextParser.Parse<T>(s))],

			false =>
				[]
		};
}
