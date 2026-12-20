// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.ComponentModel;
using Wrap;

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

	/// <summary>
	/// Create an attribute with no value, such as <c>selected</c> or <c>checked</c>, only when it applies.
	/// </summary>
	/// <remarks>
	/// The HTML starts with a space, so write it straight after the tag's name or another attribute. Don't use this for
	/// an attribute that needs the text <c>true</c> or <c>false</c>, such as <c>aria-expanded</c>.
	/// </remarks>
	/// <param name="name">Attribute name, which is not encoded, so it must never come from a user.</param>
	/// <param name="on">Whether to write the attribute.</param>
	/// <returns>A space and the name, or empty HTML if <paramref name="on"/> is <see langword="false"/>.</returns>
	public static Html Attr(string name, bool on) =>
		on ? Raw($" {name}") : Html.Empty;

	/// <summary>
	/// Create an attribute with a value, such as <c>hx-get</c>, only when there is a value.
	/// </summary>
	/// <remarks>
	/// The HTML starts with a space, so write it straight after the tag's name or another attribute. The value is
	/// encoded and quoted, but an address is not checked: <c>href</c> still allows a <c>javascript:</c> link.
	/// </remarks>
	/// <param name="name">Attribute name, which is not encoded, so it must never come from a user.</param>
	/// <param name="value">Attribute value (an empty string still writes the attribute).</param>
	/// <returns>
	/// A space, the name and the quoted value, or empty HTML if <paramref name="value"/> is <see cref="None"/>.
	/// </returns>
	public static Html Attr(string name, Maybe<string> value) =>
		value is Some<string>(var x) ? Of($" {Raw(name)}=\"{x}\"") : Html.Empty;

	/// <summary>
	/// Get whether a value is <see cref="Some{T}"/>, and the value inside it.
	/// </summary>
	/// <remarks>
	/// Templates call this for <c>{~@ if x is Some y ~}</c>, so that the compiler works out the type. In C#, use
	/// <c>x is Some&lt;T&gt;(var y)</c>.
	/// </remarks>
	/// <typeparam name="T">Value type.</typeparam>
	/// <param name="value">Value that may be missing.</param>
	/// <returns>
	/// <see langword="true"/> and the value, or <see langword="false"/> and the default of <typeparamref name="T"/> for
	/// <see cref="None"/>.
	/// </returns>
	[EditorBrowsable(EditorBrowsableState.Never)]
	public static (bool IsSome, T? Value) Check<T>(Maybe<T> value) =>
		value is Some<T>(var x) ? (true, x) : (false, default);
}
