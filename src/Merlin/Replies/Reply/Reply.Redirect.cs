// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using Merlin.Domain;
using Wrap;

namespace Merlin.Replies;

public abstract partial record class Reply
{
	/// <summary>
	/// Create a <c>302 Found</c> redirect to <paramref name="location"/>, with no body.
	/// </summary>
	/// <remarks>
	/// The location is written as given, so check any value that comes from the request: this does not stop open redirects.
	/// </remarks>
	/// <param name="location">Relative or absolute URI for the Location header, in printable ASCII.</param>
	/// <returns>A reply with no body and a Location header, or an <see cref="HttpKind.InternalServerError"/> failure if
	/// <paramref name="location"/> is empty, whitespace, has a character that is not printable ASCII or is not a valid URI.</returns>
	public static Result<Reply> Redirect(string location) =>
		Redirect(location, Status.Found);

	/// <summary>
	/// Create a redirect to <paramref name="location"/>, with no body.
	/// </summary>
	/// <remarks>
	/// The location is written as given, so check any value that comes from the request: this does not stop open redirects.
	/// </remarks>
	/// <param name="location">Relative or absolute URI for the Location header, in printable ASCII.</param>
	/// <param name="status">Redirect status: <c>301</c>, <c>302</c>, <c>303</c>, <c>307</c> or <c>308</c>.</param>
	/// <returns>A reply with no body and a Location header, or an <see cref="HttpKind.InternalServerError"/> failure if
	/// <paramref name="status"/> is not one of those or <paramref name="location"/> is empty, whitespace, has a character that
	/// is not printable ASCII or is not a valid URI.</returns>
	public static Result<Reply> Redirect(string location, Status status)
	{
		if (status.Value is not (301 or 302 or 303 or 307 or 308))
		{
			return RedirectStatusIsNotValid(status.Value);
		}

		// Kestrel refuses anything but printable ASCII in a header value when the reply is written
		if (string.IsNullOrWhiteSpace(location)
			|| location.AsSpan().ContainsAnyExceptInRange((char)0x20, (char)0x7E)
			|| !Uri.TryCreate(location, UriKind.RelativeOrAbsolute, out _))
		{
			// the location is left out of the failure, so a line break in it can't forge log lines
			return RedirectLocationIsNotValid();
		}

		// not a type of its own, which would only add a typed Location property (#40)
		var reply = new EmptyReply();
		return reply with { Status = status, Headers = reply.Headers.SetItem("Location", location) };
	}

	[Failure("Status {Status} is not a redirect status.", Kind = HttpKind.InternalServerErrorName)]
	private static partial Failure RedirectStatusIsNotValid(int status);

	[Failure("Redirect location is not a valid URI.", Kind = HttpKind.InternalServerErrorName)]
	private static partial Failure RedirectLocationIsNotValid();
}
