// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace Merlin.Plume.Generators;

/// <summary>
/// Splits a template into tokens.
/// </summary>
internal static class Tokenizer
{
	private const string Open =
		"{~";

	private const string Close =
		"~}";

	/// <summary>
	/// Split a template into tokens, in order. Comments have no token, and a block or comment tag that is alone on
	/// its line takes the whole line with it.
	/// </summary>
	/// <param name="template">Template text.</param>
	/// <returns>The tokens.</returns>
	internal static ImmutableArray<Token> Tokenize(string template)
	{
		var tokens = ImmutableArray.CreateBuilder<Token>();
		var position = 0;

		while (template.IndexOf(Open, position, StringComparison.Ordinal) is var open and >= 0)
		{
			var inside = open + Open.Length;
			var close = template.IndexOf(Close, inside, StringComparison.Ordinal);
			if (close < 0)
			{
				AddLiteral(tokens, template, position, open);
				tokens.Add(new Token.Unclosed(new(open, Open.Length)));
				return tokens.ToImmutable();
			}

			var tag = TextSpan.FromBounds(open, close + Close.Length);
			var sigil = template[inside];
			var line = sigil is '@' or '#' ? WholeLine(template, tag) : tag;

			AddLiteral(tokens, template, position, Math.Max(position, line.Start));
			position = line.End;

			if (sigil is '@')
			{
				tokens.Add(Block(template, Trim(template, inside + 1, close), tag));
			}
			else if (sigil is not '#')
			{
				tokens.Add(Value(template, Trim(template, inside, close), tag));
			}
		}

		AddLiteral(tokens, template, position, template.Length);
		return tokens.ToImmutable();
	}

	private static void AddLiteral(ImmutableArray<Token>.Builder tokens, string template, int start, int end)
	{
		if (end > start)
		{
			var span = TextSpan.FromBounds(start, end);
			tokens.Add(new Token.Literal(template.Substring(span.Start, span.Length), span));
		}
	}

	private static Token.Value Value(string template, TextSpan inside, TextSpan tag)
	{
		var code = template.Substring(inside.Start, inside.Length);

		// Roslyn reads one whole expression, so a colon inside it (a ternary, a named argument) is not taken for a format
		var end = SyntaxFactory.ParseExpression(code, consumeFullText: false).FullSpan.End;
		if (end >= code.Length || code[end] != ':')
		{
			return new(code, inside, null, tag);
		}

		var expression = Trim(template, inside.Start, inside.Start + end);
		return new(template.Substring(expression.Start, expression.Length), expression, code.Substring(end + 1).TrimStart(), tag);
	}

	private static Token.Block Block(string template, TextSpan inside, TextSpan tag)
	{
		var end = Word(template, inside.Start, inside.End);
		var keyword = template.Substring(inside.Start, end - inside.Start);
		var code = Trim(template, end, inside.End);

		if (keyword == "else" && Word(template, code.Start, code.End) is var next && template.Substring(code.Start, next - code.Start) == "if")
		{
			keyword = "else if";
			code = Trim(template, next, inside.End);
		}

		return new(keyword, template.Substring(code.Start, code.Length), code, tag);
	}

	// the end of the word at start, with any / before it
	private static int Word(string template, int start, int end)
	{
		var position = start < end && template[start] == '/' ? start + 1 : start;
		while (position < end && char.IsLetter(template[position]))
		{
			position++;
		}

		return position;
	}

	private static TextSpan Trim(string template, int start, int end)
	{
		while (start < end && char.IsWhiteSpace(template[start]))
		{
			start++;
		}

		while (end > start && char.IsWhiteSpace(template[end - 1]))
		{
			end--;
		}

		return TextSpan.FromBounds(start, end);
	}

	// the tag's whole line, line ending included, if nothing else is on it, otherwise just the tag
	private static TextSpan WholeLine(string template, TextSpan tag)
	{
		var start = tag.Start;
		while (start > 0 && template[start - 1] is ' ' or '\t')
		{
			start--;
		}

		var end = tag.End;
		while (end < template.Length && template[end] is ' ' or '\t')
		{
			end++;
		}

		if (start > 0 && template[start - 1] != '\n')
		{
			return tag;
		}

		if (end == template.Length)
		{
			return TextSpan.FromBounds(start, end);
		}

		if (template[end] == '\r' && end + 1 < template.Length && template[end + 1] == '\n')
		{
			end++;
		}

		return template[end] == '\n' ? TextSpan.FromBounds(start, end + 1) : tag;
	}
}
