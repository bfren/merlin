// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace Merlin.Plume;

/// <summary>
/// Creates <see cref="Html"/> from interpolated strings.
/// </summary>
public static class H
{
	/// <summary>
	/// Create HTML from an interpolated string, encoding its values. The literal text is written as it is.
	/// </summary>
	/// <param name="html">Interpolated string.</param>
	/// <returns>The encoded HTML.</returns>
	public static Html Of(ref HtmlHandler html) =>
		html.ToHtml();

	/// <summary>
	/// Create HTML from text that is already encoded or trusted, without encoding it.
	/// </summary>
	/// <param name="html">HTML to use as it is.</param>
	/// <returns>The HTML.</returns>
	public static Html Raw(string html) =>
		new(html);
}
