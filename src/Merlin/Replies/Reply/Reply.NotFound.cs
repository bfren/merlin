// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Domain;
using Microsoft.AspNetCore.WebUtilities;
using Wrap;

namespace Merlin.Replies;

public abstract partial record class Reply
{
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
}
