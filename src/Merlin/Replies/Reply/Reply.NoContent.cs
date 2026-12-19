// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Domain;
using Wrap;

namespace Merlin.Replies;

public abstract partial record class Reply
{
	/// <summary>
	/// Create a <c>204 No Content</c> reply, with no body and no Content-Type header.
	/// </summary>
	/// <returns>A 204 reply.</returns>
	public static Result<Reply> NoContent() =>
		new EmptyReply() with { Status = Status.NoContent };
}
