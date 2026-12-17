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
