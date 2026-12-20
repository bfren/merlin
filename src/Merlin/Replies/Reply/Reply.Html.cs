// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Plume;
using Wrap;

namespace Merlin.Replies;

public abstract partial record class Reply
{
	// Don't add Html(string): C# would pick it for Reply.Html($"…"), and the values would be written without encoding.
	// Reply.RawHtml takes a plain string (#64)

	/// <summary>
	/// Create an HTML reply from an interpolated string, encoding its values. The literal text is written as it is.
	/// </summary>
	/// <param name="html">Interpolated string.</param>
	/// <returns>An HTML reply.</returns>
	public static Result<Reply> Html(ref HtmlHandler html) =>
		RawHtml(html.ToHtml().Value);

	/// <summary>
	/// Create an HTML reply from HTML that is already encoded.
	/// </summary>
	/// <param name="html">HTML to write.</param>
	/// <returns>An HTML reply.</returns>
	public static Result<Reply> Html(Html html) =>
		RawHtml(html.Value);
}
