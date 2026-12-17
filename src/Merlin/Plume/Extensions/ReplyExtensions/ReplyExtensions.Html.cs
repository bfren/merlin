// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Replies;
using Wrap;

namespace Merlin.Plume.Extensions;

public static partial class ReplyExtensions
{
	extension(Reply)
	{
		/// <summary>
		/// Create an HTML reply from an interpolated string, encoding its values. The literal text is written as it is.
		/// </summary>
		/// <param name="html">Interpolated string.</param>
		/// <returns>An HTML reply.</returns>
		public static Result<Reply> Html(ref HtmlHandler html) =>
			Reply.RawHtml(html.ToHtml().Value);

		/// <summary>
		/// Create an HTML reply from HTML that is already encoded.
		/// </summary>
		/// <param name="html">HTML to write.</param>
		/// <returns>An HTML reply.</returns>
		public static Result<Reply> Html(Html html) =>
			Reply.RawHtml(html.Value);
	}
}
