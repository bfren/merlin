// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Wrap;

namespace Merlin.Replies;

public abstract partial record class Reply
{
	/// <summary>
	/// Create an HTML reply. The content is written as it is, so it must already be encoded.
	/// </summary>
	/// <param name="content">HTML to write.</param>
	/// <returns>An HTML reply.</returns>
	public static Result<Reply> RawHtml(string content) =>
		new HtmlReply(content);
}
