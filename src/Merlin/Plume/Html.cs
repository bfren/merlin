// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.Collections.Generic;
using System.Linq;

namespace Merlin.Plume;

/// <summary>
/// HTML that is already encoded, so it is written as it is. Create it with <see cref="H.Of(ref HtmlHandler)"/>.
/// </summary>
public readonly record struct Html
{
	/// <summary>
	/// Gets HTML with no content, which is the same as <see langword="default"/>.
	/// </summary>
	public static Html Empty =>
		default;

	/// <summary>
	/// Gets the encoded HTML, or an empty string for <see langword="default"/>.
	/// </summary>
	internal string Value =>
		field ?? string.Empty;

	/// <summary>
	/// Create from HTML that is already encoded - internal, so apps can't skip the encoding.
	/// </summary>
	/// <param name="value">Encoded HTML.</param>
	internal Html(string value) =>
		Value = value;

	/// <summary>
	/// Render each item and join the results, with nothing between them.
	/// </summary>
	/// <typeparam name="T">Item type.</typeparam>
	/// <param name="items">Items to render.</param>
	/// <param name="render">Function that renders one item.</param>
	/// <returns>The HTML of every item in order, or empty HTML if there are no items.</returns>
	public static Html Each<T>(IEnumerable<T> items, Func<T, Html> render) =>
		new(string.Concat(items.Select(i => render(i).Value)));

	/// <summary>
	/// Compare the encoded HTML, so that HTML with no content equals <see cref="Empty"/> however it was made.
	/// </summary>
	/// <param name="other">HTML to compare with.</param>
	/// <returns>Whether the encoded HTML is the same.</returns>
	public bool Equals(Html other) =>
		Value == other.Value;

	/// <inheritdoc/>
	public override int GetHashCode() =>
		Value.GetHashCode();
}
