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
}
