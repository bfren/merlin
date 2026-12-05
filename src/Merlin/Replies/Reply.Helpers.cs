// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Merlin.Domain;
using Microsoft.AspNetCore.WebUtilities;
using Wrap;
using Wrap.Extensions;

namespace Merlin.Replies;

public abstract partial record class Reply
{
	/// <summary>
	/// Create an RFC 9457 problem reply for a failure.
	/// </summary>
	/// <remarks>
	/// The status comes from the failure's <see cref="FailureKind"/> (500 for unexpected, unspecified and custom kinds),
	/// and the title is its standard reason phrase. A 4xx reply has the failure's message, with its args filled in (formatted with Wrap's
	/// <c>F.DefaultCulture</c>), as <c>detail</c>;
	/// a 5xx or cancelled reply has no <c>detail</c>, so internal details are not sent to the client.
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
			Detail = status.Value < 500 && failure.Kind != FailureKind.Cancelled
				? Fill(failure.Message, failure.Args)
				: null
		});
	}

	/// <summary>
	/// Create an HTML reply. The content is written as it is, so it must already be encoded.
	/// </summary>
	/// <param name="content">HTML to write.</param>
	/// <returns>An HTML reply.</returns>
	public static Result<Reply> Html(string content) =>
		new HtmlReply(content);

	/// <summary>
	/// Create a 405 Method Not Allowed reply, with an Allow header listing the methods the path does support.
	/// </summary>
	/// <param name="allowed">Methods allowed for the path.</param>
	/// <returns>A 405 reply.</returns>
	public static Result<Reply> MethodNotAllowed(ImmutableArray<Method> allowed)
	{
		var methods = string.Join(", ", allowed.Select(m => m.Value));
		return Problem(
			new()
			{
				Title = ReasonPhrases.GetReasonPhrase(Status.MethodNotAllowed.Value),
				Status = Status.MethodNotAllowed.Value,
				Detail = $"Allowed methods: {methods}"
			}
		).Map(
			r => r with { Headers = r.Headers.SetItem("Allow", methods) }
		);
	}

	/// <summary>
	/// Create a JSON reply, serialised when it is written using the application's JSON options.
	/// </summary>
	/// <typeparam name="T">Value type - must be registered with one of the application's JSON resolvers.</typeparam>
	/// <param name="content">Value to serialise.</param>
	/// <returns>A JSON reply.</returns>
	public static Result<Reply> Json<T>(T content) =>
		new JsonReply<T>(content);

	/// <summary>
	/// Create a 404 Not Found reply.
	/// </summary>
	/// <returns>A 404 reply.</returns>
	public static Result<Reply> NotFound() =>
		Problem(
			new()
			{
				Title = ReasonPhrases.GetReasonPhrase(Status.NotFound.Value),
				Status = Status.NotFound.Value
			}
		);

	/// <summary>
	/// Create an RFC 9457 problem details reply, with the problem's status code and an <c>application/problem+json</c> content type.
	/// </summary>
	/// <remarks>
	/// Extension members are copied when the reply is created, so later changes to the dictionary that was passed in don't
	/// reach the reply.
	/// </remarks>
	/// <param name="problem">Problem details.</param>
	/// <returns>A problem details reply, or a failure if a key in <see cref="Problem.Additional"/> is the name of a
	/// standard member (ignoring case) or a value there is <see langword="default"/>.</returns>
	public static Result<Reply> Problem(Problem problem)
	{
		if (problem.Additional?.Count > 0)
		{
			// create a read-only copy so callers can't change the extension members after they have been checked
			problem = problem with { Additional = problem.Additional.ToDictionary().AsReadOnly() };

			// a key with a standard member's name would be written as a second member with that name, and readers disagree on
			// which one wins; compared ignoring case because App.Json reads names ignoring case, so "Title" would be read as title
			var keys = problem.Additional.Keys;
			var standard = Replies.Problem.StandardMembers;
			if (keys.Any(k => standard.Contains(k, StringComparer.OrdinalIgnoreCase)))
			{
				var intersecting = keys.Intersect(standard, StringComparer.OrdinalIgnoreCase);
				return ProblemHasIntersectingKeys(string.Join(", ", intersecting));
			}

			// 'Undefined' JsonElements cause a throw when serialising to JSON
			var undefined = problem.Additional.Where(v => v.Value.ValueKind == JsonValueKind.Undefined).Select(v => v.Key);
			if (undefined.Any())
			{
				return ProblemHasUndefinedValues(string.Join(", ", undefined));
			}
		}

		var reply = new JsonReply<Problem>(problem);
		return reply with
		{
			Headers = reply.Headers.SetItem("Content-Type", "application/problem+json"),
			Status = Status.Wrap(problem.Status)
		};
	}

	[Failure("A Problem's Additional dictionary cannot contain the following as a key: {Keys}.", Kind = nameof(FailureKind.Unexpected))]
	private static partial Failure ProblemHasIntersectingKeys(string keys);

	[Failure("A Problem's Additional dictionary cannot contain undefined values: {Keys}.", Kind = nameof(FailureKind.Unexpected))]
	private static partial Failure ProblemHasUndefinedValues(string keys);

	/// <summary>
	/// Create a plain-text reply.
	/// </summary>
	/// <param name="content">Text to write.</param>
	/// <returns>A plain-text reply.</returns>
	public static Result<Reply> Text(string content) =>
		new TextReply(content);

	private static readonly Dictionary<FailureKind, Status> Statuses = new()
	{
		[FailureKind.Invalid] = Status.BadRequest,
		[FailureKind.Unauthenticated] = Status.Unauthorised,
		[FailureKind.Forbidden] = Status.Forbidden,
		[FailureKind.NotFound] = Status.NotFound,
		[FailureKind.Conflict] = Status.Conflict,
		[FailureKind.Cancelled] = Status.ClientClosedRequest,
		[FailureKind.Unavailable] = Status.ServiceUnavailable,
		[FailureKind.Timeout] = Status.GatewayTimeout,
		// Unexpected, Unspecified and custom kinds fall through to 500
	};

	/// <summary>
	/// Fill a failure message's placeholders from its args, in order. Wrap messages are logging templates
	/// (<c>"Value {Name} is not {Number}."</c>), so <see cref="string.Format(string, object?[])"/> can't fill them.
	/// </summary>
	/// <remarks>
	/// Args are formatted with Wrap's <c>F.DefaultCulture</c>. A placeholder with no arg left is kept as written, and so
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
				return Convert.ToString(args[i++], F.DefaultCulture) ?? string.Empty;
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
