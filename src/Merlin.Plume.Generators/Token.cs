// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Microsoft.CodeAnalysis.Text;

namespace Merlin.Plume.Generators;

/// <summary>
/// Part of a template.
/// </summary>
/// <param name="Span">Where the whole token is in the template, including a tag's <c>{~</c> and <c>~}</c>.</param>
internal closed record class Token(TextSpan Span)
{
	/// <summary>
	/// HTML between tags.
	/// </summary>
	/// <param name="Text">HTML, written as it is.</param>
	/// <param name="Span">Where the HTML is in the template.</param>
	internal sealed record class Literal(string Text, TextSpan Span) : Token(Span);

	/// <summary>
	/// A value to write, such as <c>{~ post.Title ~}</c> or <c>{~ post.Date:yyyy-MM-dd ~}</c>.
	/// </summary>
	/// <param name="Code">C# expression (empty if the tag is empty).</param>
	/// <param name="CodeSpan">Where the expression is in the template.</param>
	/// <param name="Format">Format string, or null if there is none.</param>
	/// <param name="Span">Where the whole tag is in the template.</param>
	internal sealed record class Value(string Code, TextSpan CodeSpan, string? Format, TextSpan Span) : Token(Span);

	/// <summary>
	/// A statement, such as <c>{~@ if post.Published ~}</c> or <c>{~@ /if ~}</c>.
	/// </summary>
	/// <param name="Keyword">Keyword, with a <c>/</c> first if it closes a block - it may not be one that exists.</param>
	/// <param name="Code">C# after the keyword (empty if there is none).</param>
	/// <param name="CodeSpan">Where the code is in the template.</param>
	/// <param name="Span">Where the whole tag is in the template.</param>
	internal sealed record class Block(string Keyword, string Code, TextSpan CodeSpan, TextSpan Span) : Token(Span);

	/// <summary>
	/// A tag with no closing <c>~}</c>, which is always the last token.
	/// </summary>
	/// <param name="Span">Where the tag's <c>{~</c> is in the template.</param>
	internal sealed record class Unclosed(TextSpan Span) : Token(Span);
}
