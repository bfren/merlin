// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Text.RegularExpressions;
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
	/// A placeholder whose arg throws when it is formatted is left as written, so this never throws.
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
				? Fill(failure.Message, failure.Args)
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
		// Cancelled, Unexpected, Unspecified and an app's own kinds fall through to 500. Cancelled isn't 499: a client
		// that has gone gets no reply, so this one is still there (e.g. after a handler's own deadline) and the server
		// didn't finish. A handler that knows better returns Timeout or Unavailable (#91)
	};

	/// <summary>
	/// Fill a failure message's placeholders from its args, in order. Wrap messages are logging templates
	/// (<c>"Value {Name} is not {Number}."</c>), so <see cref="string.Format(string, object?[])"/> can't fill them.
	/// </summary>
	/// <remarks>
	/// Args are formatted with Wrap's <c>F.DisplayCulture</c>. A placeholder with no arg left is kept as written, and so
	/// is one whose arg throws when it is formatted, so this never throws.
	/// </remarks>
	/// <param name="message">Failure message (<see langword="null"/> or empty gives an empty string).</param>
	/// <param name="args">Failure args (<see langword="null"/> is treated as none).</param>
	/// <returns>The message with its placeholders filled.</returns>
	private static string Fill(string message, object?[] args)
	{
		if (string.IsNullOrEmpty(message))
		{
			return string.Empty;
		}

		if (args is not { Length: > 0 })
		{
			return message;
		}

		var i = 0;
		return Placeholder().Replace(message, m =>
		{
			if (i >= args.Length)
			{
				return m.Value;
			}

			try
			{
				return Convert.ToString(args[i++], F.DisplayCulture) ?? string.Empty;
			}
			catch (Exception)
			{
				return m.Value;
			}
		});
	}

	[GeneratedRegex(@"\{[^{}]+\}")] // source-generated, so AOT-safe
	private static partial Regex Placeholder();
}
