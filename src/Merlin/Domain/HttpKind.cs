// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Wrap;

namespace Merlin.Domain;

/// <summary>
/// Failure kinds named after the HTTP status they give an error reply (see <see cref="Replies.Reply.Error"/>).
/// </summary>
/// <remarks>
/// Where <see cref="FailureKind"/> has a kind for the status, this is the same kind under its HTTP name, so the two can be
/// mixed: code that should not refer to HTTP can use <see cref="FailureKind"/>. The others are Merlin's own.
/// <para>
/// Each kind has a constant holding its name, for use in <see cref="FailureAttribute"/>, e.g.
/// <c>[Failure("Card ending {Digits} was declined", Kind = HttpKind.PaymentRequiredName)]</c>.
/// The failure's message is sent to the client for a 4xx kind, but not for a 5xx kind.
/// </para>
/// </remarks>
public static class HttpKind
{
	/// <summary>
	/// Name of the <see cref="BadRequest"/> kind.
	/// </summary>
	public const string BadRequestName =
		nameof(FailureKind.Invalid);

	/// <summary>
	/// Gets the kind for when the request is wrong: sending it again will not help (400). The same kind as <see cref="FailureKind.Invalid"/>.
	/// </summary>
	public static readonly FailureKind BadRequest =
		FailureKind.Invalid;

	/// <summary>
	/// Name of the <see cref="Unauthorised"/> kind.
	/// </summary>
	public const string UnauthorisedName =
		nameof(FailureKind.Unauthenticated);

	/// <summary>
	/// Gets the kind for when the caller is not identified (401). The same kind as <see cref="FailureKind.Unauthenticated"/>.
	/// </summary>
	public static readonly FailureKind Unauthorised =
		FailureKind.Unauthenticated;

	/// <summary>
	/// Name of the <see cref="PaymentRequired"/> kind.
	/// </summary>
	public const string PaymentRequiredName =
		$"{nameof(Merlin)}.{nameof(PaymentRequired)}";

	/// <summary>
	/// Gets the kind for when payment is needed before the request can go ahead (402).
	/// </summary>
	public static readonly FailureKind PaymentRequired =
		new(PaymentRequiredName);

	/// <summary>
	/// Name of the <see cref="Forbidden"/> kind.
	/// </summary>
	public const string ForbiddenName =
		nameof(FailureKind.Forbidden);

	/// <summary>
	/// Gets the kind for when the caller is known but not allowed (403). The same kind as <see cref="FailureKind.Forbidden"/>.
	/// </summary>
	public static readonly FailureKind Forbidden =
		FailureKind.Forbidden;

	/// <summary>
	/// Name of the <see cref="NotFound"/> kind.
	/// </summary>
	public const string NotFoundName =
		nameof(FailureKind.NotFound);

	/// <summary>
	/// Gets the kind for when the thing asked for does not exist (404). The same kind as <see cref="FailureKind.NotFound"/>.
	/// </summary>
	public static readonly FailureKind NotFound =
		FailureKind.NotFound;

	/// <summary>
	/// Name of the <see cref="Conflict"/> kind.
	/// </summary>
	public const string ConflictName =
		nameof(FailureKind.Conflict);

	/// <summary>
	/// Gets the kind for when the thing already exists, or its state has moved on (409). The same kind as <see cref="FailureKind.Conflict"/>.
	/// </summary>
	public static readonly FailureKind Conflict =
		FailureKind.Conflict;

	/// <summary>
	/// Name of the <see cref="Gone"/> kind.
	/// </summary>
	public const string GoneName =
		$"{nameof(Merlin)}.{nameof(Gone)}";

	/// <summary>
	/// Gets the kind for when the thing asked for used to exist and has been removed for good (410).
	/// </summary>
	public static readonly FailureKind Gone =
		new(GoneName);

	/// <summary>
	/// Name of the <see cref="PreconditionFailed"/> kind.
	/// </summary>
	public const string PreconditionFailedName =
		$"{nameof(Merlin)}.{nameof(PreconditionFailed)}";

	/// <summary>
	/// Gets the kind for when a condition in the request's headers (e.g. <c>If-Match</c>) does not hold (412).
	/// </summary>
	public static readonly FailureKind PreconditionFailed =
		new(PreconditionFailedName);

	/// <summary>
	/// Name of the <see cref="PayloadTooLarge"/> kind.
	/// </summary>
	public const string PayloadTooLargeName =
		$"{nameof(Merlin)}.{nameof(PayloadTooLarge)}";

	/// <summary>
	/// Gets the kind for when the request body is larger than the server accepts (413).
	/// </summary>
	public static readonly FailureKind PayloadTooLarge =
		new(PayloadTooLargeName);

	/// <summary>
	/// Name of the <see cref="UnsupportedMediaType"/> kind.
	/// </summary>
	public const string UnsupportedMediaTypeName =
		$"{nameof(Merlin)}.{nameof(UnsupportedMediaType)}";

	/// <summary>
	/// Gets the kind for when the request body is in a format the server does not accept (415).
	/// </summary>
	public static readonly FailureKind UnsupportedMediaType =
		new(UnsupportedMediaTypeName);

	/// <summary>
	/// Name of the <see cref="UnprocessableEntity"/> kind.
	/// </summary>
	public const string UnprocessableEntityName =
		$"{nameof(Merlin)}.{nameof(UnprocessableEntity)}";

	/// <summary>
	/// Gets the kind for when the request can be read but breaks a rule of the application (422).
	/// </summary>
	public static readonly FailureKind UnprocessableEntity =
		new(UnprocessableEntityName);

	/// <summary>
	/// Name of the <see cref="Locked"/> kind.
	/// </summary>
	public const string LockedName =
		$"{nameof(Merlin)}.{nameof(Locked)}";

	/// <summary>
	/// Gets the kind for when the thing asked for is locked (423).
	/// </summary>
	public static readonly FailureKind Locked =
		new(LockedName);

	/// <summary>
	/// Name of the <see cref="PreconditionRequired"/> kind.
	/// </summary>
	public const string PreconditionRequiredName =
		$"{nameof(Merlin)}.{nameof(PreconditionRequired)}";

	/// <summary>
	/// Gets the kind for when the request must be conditional (e.g. have an <c>If-Match</c> header) and is not (428).
	/// </summary>
	public static readonly FailureKind PreconditionRequired =
		new(PreconditionRequiredName);

	/// <summary>
	/// Name of the <see cref="TooManyRequests"/> kind.
	/// </summary>
	public const string TooManyRequestsName =
		$"{nameof(Merlin)}.{nameof(TooManyRequests)}";

	/// <summary>
	/// Gets the kind for when the caller has sent too many requests (429).
	/// </summary>
	public static readonly FailureKind TooManyRequests =
		new(TooManyRequestsName);

	/// <summary>
	/// Name of the <see cref="UnavailableForLegalReasons"/> kind.
	/// </summary>
	public const string UnavailableForLegalReasonsName =
		$"{nameof(Merlin)}.{nameof(UnavailableForLegalReasons)}";

	/// <summary>
	/// Gets the kind for when the thing asked for is withheld for legal reasons (451).
	/// </summary>
	public static readonly FailureKind UnavailableForLegalReasons =
		new(UnavailableForLegalReasonsName);

	/// <summary>
	/// Name of the <see cref="InternalServerError"/> kind.
	/// </summary>
	public const string InternalServerErrorName =
		nameof(FailureKind.Unexpected);

	/// <summary>
	/// Gets the kind for a bug, or anything else that is the server's fault (500). The same kind as <see cref="FailureKind.Unexpected"/>.
	/// </summary>
	public static readonly FailureKind InternalServerError =
		FailureKind.Unexpected;

	/// <summary>
	/// Name of the <see cref="NotImplemented"/> kind.
	/// </summary>
	public const string NotImplementedName =
		$"{nameof(Merlin)}.{nameof(NotImplemented)}";

	/// <summary>
	/// Gets the kind for when the server does not support what was asked for (501).
	/// </summary>
	public static readonly FailureKind NotImplemented =
		new(NotImplementedName);

	/// <summary>
	/// Name of the <see cref="BadGateway"/> kind.
	/// </summary>
	public const string BadGatewayName =
		$"{nameof(Merlin)}.{nameof(BadGateway)}";

	/// <summary>
	/// Gets the kind for when a server this one depends on sent an invalid response (502).
	/// </summary>
	public static readonly FailureKind BadGateway =
		new(BadGatewayName);

	/// <summary>
	/// Name of the <see cref="ServiceUnavailable"/> kind.
	/// </summary>
	public const string ServiceUnavailableName =
		nameof(FailureKind.Unavailable);

	/// <summary>
	/// Gets the kind for when something the server depends on is down: trying again later may work (503). The same kind as <see cref="FailureKind.Unavailable"/>.
	/// </summary>
	public static readonly FailureKind ServiceUnavailable =
		FailureKind.Unavailable;

	/// <summary>
	/// Name of the <see cref="GatewayTimeout"/> kind.
	/// </summary>
	public const string GatewayTimeoutName =
		nameof(FailureKind.Timeout);

	/// <summary>
	/// Gets the kind for when the operation took too long (504). The same kind as <see cref="FailureKind.Timeout"/>.
	/// </summary>
	public static readonly FailureKind GatewayTimeout =
		FailureKind.Timeout;
}
