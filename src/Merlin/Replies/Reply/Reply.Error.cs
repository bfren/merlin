// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Collections.Generic;
using System.Collections.Immutable;
using Merlin.Domain;
using Microsoft.AspNetCore.WebUtilities;
using Wrap;

namespace Merlin.Replies;

public abstract partial record class Reply
{
	/// <summary>
	/// Create an RFC 9457 problem reply for a failure.
	/// </summary>
	/// <remarks>
	/// The status comes from the failure's <see cref="FailureKind"/>, as listed in <see cref="HttpKind"/> (500 for cancelled, unexpected, unspecified and an app's own kinds),
	/// and the title is its standard reason phrase. A 4xx reply has the failure's message, with its args filled in (formatted with Wrap's
	/// <c>F.DisplayCulture</c>), as <c>detail</c>;
	/// a 5xx reply has no <c>detail</c>, so internal details are not sent to the client.
	/// If an arg throws when it is formatted, the message is sent as written, with none of its placeholders filled in.
	/// </remarks>
	/// <param name="failure">Failure.</param>
	/// <returns>A problem reply.</returns>
	public static Result<Reply> Error(Failure failure)
	{
		var status = Statuses.GetValueOrDefault(failure.Kind, Status.InternalServerError);
		return Problem(new()
		{
			Title = ReasonPhrases.GetReasonPhrase(status.Value),
			Status = status.Value,
			Detail = status.Value < 500
				? failure.ToString()
				: null
		});
	}

	private static readonly Dictionary<FailureKind, Status> Statuses = new()
	{
		[HttpKind.BadRequest] = Status.BadRequest,
		[HttpKind.Unauthorised] = Status.Unauthorised,
		[HttpKind.PaymentRequired] = Status.PaymentRequired,
		[HttpKind.Forbidden] = Status.Forbidden,
		[HttpKind.NotFound] = Status.NotFound,
		[HttpKind.Conflict] = Status.Conflict,
		[HttpKind.Gone] = Status.Gone,
		[HttpKind.PreconditionFailed] = Status.PreconditionFailed,
		[HttpKind.PayloadTooLarge] = Status.PayloadTooLarge,
		[HttpKind.UnsupportedMediaType] = Status.UnsupportedMediaType,
		[HttpKind.UnprocessableEntity] = Status.UnprocessableEntity,
		[HttpKind.Locked] = Status.Locked,
		[HttpKind.PreconditionRequired] = Status.PreconditionRequired,
		[HttpKind.TooManyRequests] = Status.TooManyRequests,
		[HttpKind.UnavailableForLegalReasons] = Status.UnavailableForLegalReasons,
		[HttpKind.InternalServerError] = Status.InternalServerError,
		[HttpKind.NotImplemented] = Status.NotImplemented,
		[HttpKind.BadGateway] = Status.BadGateway,
		[HttpKind.ServiceUnavailable] = Status.ServiceUnavailable,
		[HttpKind.GatewayTimeout] = Status.GatewayTimeout,
		// Cancelled, Unspecified and an app's own kinds fall through to 500. Cancelled isn't 499: a client that has
		// gone gets no reply, so this one is still there (e.g. after a handler's own deadline) and the server didn't
		// finish. A handler that knows better returns Timeout or Unavailable (#91)
	};
}
