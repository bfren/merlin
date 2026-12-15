// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.Globalization;
using Merlin.Domain;
using Wrap;

namespace Merlin.Extensions;

public static partial class ReqExtensions
{
	/// <summary>
	/// Get a required request cookie, parsed as <typeparamref name="T"/>.
	/// </summary>
	/// <remarks>
	/// Values parse with the invariant culture. Cookies are read by ASP.NET's parser, so names ignore case, values are
	/// percent-decoded, and a cookie with no value (<c>name=</c>) is missing.
	/// </remarks>
	/// <typeparam name="T">Value type.</typeparam>
	/// <param name="this">Request.</param>
	/// <param name="name">Cookie name (case is ignored).</param>
	/// <returns>The parsed value, or a <see cref="HttpKind.BadRequest"/> failure if the cookie is missing or its value
	/// cannot be parsed.</returns>
	public static Result<T> Cookie<T>(this Req @this, string name)
		where T : IParsable<T> =>
		CookieOrNone<T>(@this, name) switch
		{
			Ok<Maybe<T>>(Some<T>(var v)) =>
				v,

			Ok<Maybe<T>>(None) =>
				CookieIsMissing(name),

			Failure f =>
				f
		};

	[Failure("Cookie {Name} is missing.", Kind = HttpKind.BadRequestName)]
	private static partial Failure CookieIsMissing(string name);

	[Failure("Cookie {Name} is not a valid {Type}.", Kind = HttpKind.BadRequestName)]
	private static partial Failure CookieIsIncorrectType(string name, Type type);

	/// <summary>
	/// Get an optional request cookie, parsed as <typeparamref name="T"/>.
	/// </summary>
	/// <remarks>
	/// Values parse with the invariant culture. Cookies are read by ASP.NET's parser, so names ignore case, values are
	/// percent-decoded, and a cookie with no value (<c>name=</c>) is missing.
	/// </remarks>
	/// <typeparam name="T">Value type.</typeparam>
	/// <param name="this">Request.</param>
	/// <param name="name">Cookie name (case is ignored).</param>
	/// <returns>
	/// Some value; None if the cookie is missing; or a <see cref="HttpKind.BadRequest"/> failure if its value cannot
	/// be parsed.
	/// </returns>
	public static Result<Maybe<T>> CookieOrNone<T>(this Req @this, string name)
		where T : IParsable<T> =>
		@this.Cookies.TryGetValue(name, out var x) switch
		{
			true =>
				M.Parse<T>(x, CultureInfo.InvariantCulture) switch
				{
					None =>
						CookieIsIncorrectType(name, typeof(T)),

					{ } v =>
						v
				},

			false =>
				default(Maybe<T>)
		};
}
