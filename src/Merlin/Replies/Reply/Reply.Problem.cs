// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text.Json;
using Merlin.Domain;
using Wrap;

namespace Merlin.Replies;

public abstract partial record class Reply
{
	/// <summary>
	/// Create an RFC 9457 problem details reply, with the problem's status code and an <c>application/problem+json</c> content type.
	/// </summary>
	/// <remarks>
	/// If <paramref name="problem"/> is a <see cref="ProblemWithAdditional"/>, e.g. from <see cref="Problem.Read(string)"/>,
	/// its extension members are checked and written too. A reply with no extension members is written without allocating.
	/// </remarks>
	/// <param name="problem">Problem details.</param>
	/// <returns>A <see cref="ProblemReply"/>, or a failure if <paramref name="problem"/> is a <see cref="ProblemWithAdditional"/>
	/// with an extension member named after a standard member (ignoring case) or holding <see langword="default"/>.</returns>
	public static Result<Reply> Problem(Problem problem) =>
		Problem(problem, ImmutableDictionary<string, JsonElement>.Empty);

	/// <summary>
	/// Create an RFC 9457 problem details reply with extension members, with the problem's status code and an
	/// <c>application/problem+json</c> content type.
	/// </summary>
	/// <remarks>
	/// If <paramref name="problem"/> is a <see cref="ProblemWithAdditional"/>, its extension members come first, and those in
	/// <paramref name="additional"/> are added after them, replacing any with the same name. Extension members are copied when
	/// the reply is created, so later changes to the dictionary that was passed in don't reach the reply. A reply with no
	/// extension members is written without allocating; one with some allocates.
	/// </remarks>
	/// <param name="problem">Problem details.</param>
	/// <param name="additional">Extension members (RFC 9457 section 3.2), e.g. a trace id, written after the standard members:
	/// each key as it is, whatever naming or dictionary key policy is used, and each value as the JSON it holds.</param>
	/// <returns>A <see cref="ProblemReply"/>, or a failure if an extension member is named after a standard member (ignoring
	/// case) or holds <see langword="default"/>.</returns>
	public static Result<Reply> Problem(Problem problem, IReadOnlyDictionary<string, JsonElement> additional)
	{
		// a problem read by Problem.Read brings its own extension members; those passed in are added after them, and replace
		// any with the same name
		if (problem is ProblemWithAdditional { Additional.Count: > 0 } read)
		{
			var merged = read.Additional.ToDictionary();
			foreach (var (key, value) in additional)
			{
				merged[key] = value;
			}

			additional = merged;
		}

		if (additional.Count == 0)
		{
			return new ProblemReply(problem) { Status = Status.Wrap(problem.Status) };
		}

		// create a read-only copy so callers can't change the extension members after they have been checked
		additional = additional.ToDictionary().AsReadOnly();

		// a key with a standard member's name would be written as a second member with that name, and readers disagree on
		// which one wins; compared ignoring case because App.Json reads names ignoring case, so "Title" would be read as title
		var keys = additional.Keys;
		var standard = Replies.Problem.StandardMembers;
		if (keys.Any(k => standard.Contains(k, StringComparer.OrdinalIgnoreCase)))
		{
			var intersecting = keys.Intersect(standard, StringComparer.OrdinalIgnoreCase);
			return ProblemHasIntersectingKeys(string.Join(", ", intersecting));
		}

		// 'Undefined' JsonElements cause a throw when serialising to JSON
		var undefined = additional.Where(v => v.Value.ValueKind == JsonValueKind.Undefined).Select(v => v.Key);
		if (undefined.Any())
		{
			return ProblemHasUndefinedValues(string.Join(", ", undefined));
		}

		return new ProblemReply(problem, additional) { Status = Status.Wrap(problem.Status) };
	}

	[Failure("A problem's extension members cannot use the following names: {Keys}.", Kind = HttpKind.InternalServerErrorName)]
	private static partial Failure ProblemHasIntersectingKeys(string keys);

	[Failure("A problem's extension members cannot have undefined values: {Keys}.", Kind = HttpKind.InternalServerErrorName)]
	private static partial Failure ProblemHasUndefinedValues(string keys);
}
