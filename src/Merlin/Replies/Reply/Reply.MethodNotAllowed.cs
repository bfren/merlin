// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Collections.Immutable;
using System.Linq;
using Merlin.Domain;
using Microsoft.AspNetCore.WebUtilities;
using Wrap;
using Wrap.Extensions;

namespace Merlin.Replies;

public abstract partial record class Reply
{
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
}
