// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Security.Claims;
using Merlin.Domain;
using Wrap;
using Wrap.Extensions;

namespace Merlin.Extensions;

public static partial class ReqExtensions
{
	/// <summary>
	/// Get a required claim from the request's user, parsed as <typeparamref name="T"/>.
	/// </summary>
	/// <remarks>
	/// Reads <see cref="Req.User"/>, so a user set by a hook is the one seen. Values parse as they do for
	/// <see cref="Query{T}(Req, string)"/>. Like <see cref="ClaimsPrincipal.FindFirst(string)"/>, claim types ignore
	/// case, every identity is searched (also one that isn't authenticated), and a repeated claim uses its first value
	/// (use <see cref="ClaimAll{T}(Req, string)"/> for every value).
	/// </remarks>
	/// <typeparam name="T">Value type.</typeparam>
	/// <param name="this">Request.</param>
	/// <param name="name">Claim type (case is ignored).</param>
	/// <returns>The parsed value; if the claim is missing, an <see cref="HttpKind.Unauthorised"/> failure when the
	/// user is not authenticated, or an <see cref="HttpKind.InternalServerError"/> failure when they are; or an
	/// <see cref="HttpKind.InternalServerError"/> failure if its value cannot be parsed.</returns>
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

	[Failure("Claim {Name} is not a valid {Type}.", Kind = HttpKind.InternalServerErrorName)]
	private static partial Failure ClaimIsIncorrectType(string name, Type type);

	[Failure("Claim {Name} is missing.", Kind = HttpKind.InternalServerErrorName)]
	private static partial Failure ClaimIsMissingUnexpected(string name);

	[Failure("Claim {Name} is missing because the user is not authenticated.", Kind = HttpKind.UnauthorisedName)]
	private static partial Failure ClaimIsMissingUnauthenticated(string name);

	/// <summary>
	/// Get an optional claim from the request's user, parsed as <typeparamref name="T"/>.
	/// </summary>
	/// <remarks>
	/// Reads <see cref="Req.User"/>, so a user set by a hook is the one seen. Values parse as they do for
	/// <see cref="Query{T}(Req, string)"/>. Like <see cref="ClaimsPrincipal.FindFirst(string)"/>, claim types ignore
	/// case, every identity is searched (also one that isn't authenticated), and a repeated claim uses its first value
	/// (use <see cref="ClaimAll{T}(Req, string)"/> for every value).
	/// </remarks>
	/// <typeparam name="T">Value type.</typeparam>
	/// <param name="this">Request.</param>
	/// <param name="name">Claim type (case is ignored).</param>
	/// <returns>
	/// Some value; None if the claim is missing, whether or not the user is authenticated; or an
	/// <see cref="HttpKind.InternalServerError"/> failure if its value cannot be parsed.
	/// </returns>
	public static Result<Maybe<T>> ClaimOrNone<T>(this Req @this, string name)
		where T : IParsable<T> =>
		@this.User.FindFirst(name) switch
		{
			Claim c =>
				TextParser.Parse<T>(c.Value) switch
				{
					None =>
						ClaimIsIncorrectType(name, typeof(T)),

					{ } v =>
						v
				},

			_ =>
				default(Maybe<T>)
		};

	/// <summary>
	/// Get every value of a claim from the request's user, parsed as <typeparamref name="T"/>.
	/// </summary>
	/// <remarks>
	/// Reads <see cref="Req.User"/>, so a user set by a hook is the one seen. Values parse as they do for
	/// <see cref="Query{T}(Req, string)"/>, and keep their order, duplicates included. Like
	/// <see cref="ClaimsPrincipal.FindAll(string)"/>, claim types ignore case and every identity is searched (also one
	/// that isn't authenticated). Unlike <see cref="QueryAll{T}(Req, string)"/>, a value that cannot be parsed is a
	/// failure, not skipped: claims are the app's own data, so a bad one is a bug.
	/// </remarks>
	/// <typeparam name="T">Value type.</typeparam>
	/// <param name="this">Request.</param>
	/// <param name="name">Claim type (case is ignored).</param>
	/// <returns>
	/// Every value, in order; an empty list if the claim is missing, whether or not the user is authenticated; or an
	/// <see cref="HttpKind.InternalServerError"/> failure if any value cannot be parsed.
	/// </returns>
	public static Result<ImmutableArray<T>> ClaimAll<T>(this Req @this, string name)
		where T : IParsable<T> =>
		@this.User.FindAll(name)
			.Select(c => TextParser.Parse<T>(c.Value)
				.ToResult(() => ClaimIsIncorrectType(name, typeof(T)))
			)
			.Collect()
			.Map(x => x.ToImmutableArray());
}
