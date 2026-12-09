// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Wrap;

namespace Merlin.Replies;

public abstract partial record class Reply
{
	/// <summary>
	/// Create a plain-text reply.
	/// </summary>
	/// <param name="content">Text to write.</param>
	/// <returns>A plain-text reply.</returns>
	public static Result<Reply> Text(string content) =>
		new TextReply(content);
}
