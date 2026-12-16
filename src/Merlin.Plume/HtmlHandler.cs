// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.Runtime.CompilerServices;
using System.Text.Encodings.Web;
using Wrap;

namespace Merlin.Plume;

/// <summary>
/// Builds <see cref="Html"/> from an interpolated string: the literal text is written as it is, and values are encoded.
/// </summary>
/// <remarks>
/// The compiler creates and calls this for an interpolated string passed to <see cref="H.Of(ref HtmlHandler)"/>.
/// Encoding makes a value safe as text or in a quoted attribute, but does not check URLs: <c>href="{url}"</c> still
/// allows a <c>javascript:</c> link.
/// </remarks>
/// <param name="literalLength">Number of characters of literal text.</param>
/// <param name="formattedCount">Number of values.</param>
[InterpolatedStringHandler]
public ref struct HtmlHandler(int literalLength, int formattedCount)
{
	private DefaultInterpolatedStringHandler inner =
		new(literalLength, formattedCount);

	/// <summary>
	/// Append literal text as it is, without encoding it.
	/// </summary>
	/// <param name="s">Literal text.</param>
	public void AppendLiteral(string s) =>
		inner.AppendLiteral(s);

	/// <summary>
	/// Append text, encoded.
	/// </summary>
	/// <param name="s">Text to encode (<see langword="null"/> writes nothing).</param>
	public void AppendFormatted(string? s) =>
		inner.AppendLiteral(HtmlEncoder.Default.Encode(s ?? string.Empty));

	/// <summary>
	/// Append HTML as it is, because it is already encoded.
	/// </summary>
	/// <param name="html">HTML to append.</param>
	public void AppendFormatted(Html html) =>
		inner.AppendLiteral(html.Value);

	/// <summary>
	/// Append a value, formatted with Wrap's <c>F.DisplayCulture</c> and then encoded.
	/// </summary>
	/// <typeparam name="T">Value type.</typeparam>
	/// <param name="value">Value to format.</param>
	/// <param name="format">Format string (<see langword="null"/> uses the type's default format).</param>
	public void AppendFormatted<T>(T value, string? format = null)
		where T : ISpanFormattable =>
		AppendFormatted(value.ToString(format, F.DisplayCulture));

	/// <summary>
	/// Refuse a value that may be missing, so that the template has to say what to write for <see cref="None"/>.
	/// </summary>
	/// <typeparam name="T">Value type.</typeparam>
	/// <param name="value">Value that may be missing.</param>
	/// <param name="format">Format string.</param>
	/// <exception cref="NotSupportedException">Always, though calling this is a build error.</exception>
	[Obsolete("This value may be None: use UnwrapOr to say what to write instead, or an 'if' to leave it out.", error: true)]
	public readonly void AppendFormatted<T>(Maybe<T> value, string? format = null) =>
		throw new NotSupportedException();

	/// <summary>
	/// Refuse a result, so that a failure is dealt with before the template.
	/// </summary>
	/// <typeparam name="T">Value type.</typeparam>
	/// <param name="value">Result.</param>
	/// <param name="format">Format string.</param>
	/// <exception cref="NotSupportedException">Always, though calling this is a build error.</exception>
	[Obsolete("This value may be a Failure: deal with that before the template, and give the template the value.", error: true)]
	public readonly void AppendFormatted<T>(Result<T> value, string? format = null) =>
		throw new NotSupportedException();

	/// <summary>
	/// Return the finished HTML and clear the handler, so call it only once.
	/// </summary>
	/// <returns>The encoded HTML.</returns>
	public Html ToHtml() =>
		new(inner.ToStringAndClear());
}
