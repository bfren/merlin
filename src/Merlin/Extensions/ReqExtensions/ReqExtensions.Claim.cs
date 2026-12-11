// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.Globalization;
using System.Linq;
using System.Security.Claims;
using Wrap;

namespace Merlin.Extensions;

public static partial class ReqExtensions
{
	/// <summary>
	/// Get a required claim from the request's user, parsed as <typeparamref name="T"/>.
	/// </summary>
	/// <remarks>
	/// Reads <see cref="Req.User"/>, so a user set by a hook is the one seen. Values parse with the invariant culture.
	/// Like <see cref="ClaimsPrincipal.FindFirst(string)"/>, claim types ignore case, every identity is searched (also
	/// one that isn't authenticated), and a repeated claim uses its first value.
	/// </remarks>
	/// <typeparam name="T">Value type.</typeparam>
	/// <param name="this">Request.</param>
	/// <param name="name">Claim type (case is ignored).</param>
	/// <returns>The parsed value; if the claim is missing, an <see cref="FailureKind.Unauthenticated"/> failure when the
	/// user is not authenticated, or an <see cref="FailureKind.Unexpected"/> failure when they are; or an
	/// <see cref="FailureKind.Unexpected"/> failure if its value cannot be parsed.</returns>
	public static Result<T> Claim<T>(this Req @this, string name)
		where T : IParsable<T> =>
		ClaimOrNone<T>(@this, name) switch
		{
			Ok<Maybe<T>>(Some<T>(var v)) =>
				v,

			// check every identity - User.Identity uses FindFirst() so may miss a later IPrincipal that is authenticated
			Ok<Maybe<T>>(None) when @this.User.Identities.Any(i => i.IsAuthenticated) =>
				ClaimIsMissingUnexpected(name),

			Ok<Maybe<T>>(None) =>
				ClaimIsMissingUnauthenticated(name),

			Failure f =>
				f
		};

	[Failure("Claim {Name} is not a valid {Type}.", Kind = nameof(FailureKind.Unexpected))]
	private static partial Failure ClaimIsIncorrectType(string name, Type type);

	[Failure("Claim {Name} is missing.", Kind = nameof(FailureKind.Unexpected))]
	private static partial Failure ClaimIsMissingUnexpected(string name);

	[Failure("Claim {Name} is missing because the user is not authenticated.", Kind = nameof(FailureKind.Unauthenticated))]
	private static partial Failure ClaimIsMissingUnauthenticated(string name);

	/// <summary>
	/// Get an optional claim from the request's user, parsed as <typeparamref name="T"/>.
	/// </summary>
	/// <remarks>
	/// Reads <see cref="Req.User"/>, so a user set by a hook is the one seen. Values parse with the invariant culture.
	/// Like <see cref="ClaimsPrincipal.FindFirst(string)"/>, claim types ignore case, every identity is searched (also
	/// one that isn't authenticated), and a repeated claim uses its first value.
	/// </remarks>
	/// <typeparam name="T">Value type.</typeparam>
	/// <param name="this">Request.</param>
	/// <param name="name">Claim type (case is ignored).</param>
	/// <returns>
	/// Some value; None if the claim is missing, whether or not the user is authenticated; or an
	/// <see cref="FailureKind.Unexpected"/> failure if its value cannot be parsed.
	/// </returns>
	public static Result<Maybe<T>> ClaimOrNone<T>(this Req @this, string name)
		where T : IParsable<T> =>
		@this.User.FindFirst(name) switch
		{
			Claim c =>
				T.TryParse(c.Value, CultureInfo.InvariantCulture, out var v) switch
				{
					true =>
						M.Wrap(v),

					false =>
						ClaimIsIncorrectType(name, typeof(T))
				},

			_ =>
				default(Maybe<T>)
		};
}
