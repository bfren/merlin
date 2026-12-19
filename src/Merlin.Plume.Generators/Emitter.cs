// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using static System.FormattableString;

namespace Merlin.Plume.Generators;

/// <summary>
/// Turns a template into the C# body of its method.
/// </summary>
internal sealed class Emitter
{
	private const string If =
		"if";

	private const string Each =
		"each";

	private const string EachStart =
		"foreach (var ";

	private const string Check =
		"global::Merlin.Plume.H.Check(";

	// preview, so that code using a preview feature is left for the compiler to allow or refuse
	private static readonly CSharpParseOptions ParseOptions =
		new(LanguageVersion.Preview);

	private readonly string path;

	private readonly SourceText template;

	private readonly StringBuilder body =
		new();

	private readonly ImmutableArray<Diagnostic>.Builder diagnostics =
		ImmutableArray.CreateBuilder<Diagnostic>();

	private readonly Stack<OpenBlock> blocks =
		new();

	private Emitter(string path, SourceText template) =>
		(this.path, this.template) = (path, template);

	/// <summary>
	/// Turn a template into the C# body of its method, which returns <c>Html</c>.
	/// </summary>
	/// <param name="path">Path to the template, which compiler errors in its code will show.</param>
	/// <param name="template">Template text.</param>
	/// <returns>
	/// The body and the mistakes found. If there are any, the body only returns <c>default</c>, so the compiler
	/// doesn't report them again.
	/// </returns>
	internal static (string Body, ImmutableArray<Diagnostic> Diagnostics) Emit(string path, SourceText template)
	{
		var tokens = Tokenizer.Tokenize(template.ToString());
		var emitter = new Emitter(path, template);

		foreach (var token in tokens)
		{
			emitter.Add(token);
		}

		// an unclosed tag hides the rest of the template, so the blocks may well be closed after it
		if (tokens.LastOrDefault() is not Token.Unclosed)
		{
			foreach (var block in emitter.blocks.Reverse())
			{
				emitter.Report(TemplateDiagnostics.UnclosedBlock, block.Tag, block.Keyword);
			}
		}

		if (emitter.diagnostics.Count > 0)
		{
			return ("return default;\n", emitter.diagnostics.ToImmutable());
		}

		var literals = tokens.OfType<Token.Literal>().Sum(x => x.Text.Length);
		var values = tokens.OfType<Token.Value>().Count();
		return (Invariant($"var __html = new global::Merlin.Plume.HtmlHandler({literals}, {values});\n{emitter.body}return __html.ToHtml();\n"), []);
	}

	private void Add(Token token)
	{
		switch (token)
		{
			case Token.Literal x:
				_ = body.Append("__html.AppendLiteral(").Append(Quote(x.Text)).Append(");\n");
				break;

			case Token.Value x:
				var format = x.Format is null ? string.Empty : $", {Quote(x.Format)}";
				AddCode("__html.AppendFormatted(", x.Code, x.CodeSpan, $"{format});\n", x.Span, "a value, such as 'post.Title'");
				break;

			case Token.Block x:
				AddBlock(x);
				break;

			case Token.Unclosed x:
				Report(TemplateDiagnostics.UnclosedTag, x.Span);
				break;
		}
	}

	private void AddBlock(Token.Block block)
	{
		switch (block.Keyword, HasCode: block.Code.Length > 0)
		{
			// C# keeps a variable from an 'if' condition in scope after it, so each 'if' gets a scope of its own
			case (If, _):
				_ = body.Append("{\n");
				AddCondition("if (", block);
				blocks.Push(new(If, block.Span, HasElse: false));
				break;

			case ("else if", _):
				if (Continue(block, hasElse: false))
				{
					_ = body.Append("}\n");
					AddCondition("else if (", block);
				}

				break;

			case ("else", false):
				if (Continue(block, hasElse: true))
				{
					_ = body.Append("}\nelse\n{\n");
				}

				break;

			case (Each, _):
				AddCode(EachStart, block.Code, block.CodeSpan, ")\n{\n", block.Span, "a list, such as 'post in posts'");
				blocks.Push(new(Each, block.Span, HasElse: false));
				break;

			case ("/if", false):
				Close(block, If, "}\n}\n");
				break;

			case ("/each", false):
				Close(block, Each, "}\n");
				break;

			// carry on as if the keyword were alone, so that the rest of its block isn't reported as well
			case ("else" or "/if" or "/each", true):
				Report(TemplateDiagnostics.ExtraCode, block.Span, block.Keyword);
				AddBlock(block with { Code = string.Empty });
				break;

			case ("foreach", _):
				Report(TemplateDiagnostics.UnknownStatement, block.Span, block.Keyword, "'each', such as 'each post in posts'");
				break;

			default:
				Report(TemplateDiagnostics.UnknownStatement, block.Span, $"{block.Keyword} {block.Code}".Trim(), "if, else if, else, /if, each or /each");
				break;
		}
	}

	private void AddCondition(string before, Token.Block block) =>
		AddCode(before, block.Code, block.CodeSpan, ")\n{\n", block.Span, "a condition, such as 'post.Published'", GetSomePatterns);

	// an 'else' or 'else if' needs an open 'if' that has had no 'else'
	private bool Continue(Token.Block block, bool hasElse)
	{
		if (blocks.Count > 0 && blocks.Peek() is { Keyword: If, HasElse: false } open)
		{
			_ = blocks.Pop();
			blocks.Push(open with { HasElse = hasElse });
			return true;
		}

		Report(TemplateDiagnostics.UnmatchedBlock, block.Span, block.Keyword, blocks.Count > 0 ? Describe(blocks.Peek()) : "an open 'if'");
		return false;
	}

	private void Close(Token.Block block, string keyword, string end)
	{
		if (blocks.Count > 0 && blocks.Peek().Keyword == keyword)
		{
			_ = blocks.Pop();
			_ = body.Append(end);
			return;
		}

		Report(TemplateDiagnostics.UnmatchedBlock, block.Span, block.Keyword, blocks.Count > 0 ? Describe(blocks.Peek()) : $"an open '{keyword}'");

		// carry on from the block this was meant to close, so that one mistake isn't reported at every tag after it
		if (blocks.Any(x => x.Keyword == keyword))
		{
			while (blocks.Pop().Keyword != keyword)
			{
			}
		}
	}

	// 'replace' finds the parts of the code to write differently, in order
	private void AddCode(string before, string code, TextSpan span, string after, TextSpan tag, string needs, Func<string, IEnumerable<Replacement>>? replace = null)
	{
		if (code.Length == 0)
		{
			Report(TemplateDiagnostics.MissingCode, tag, needs);
			return;
		}

		// the compiler would report some of these in the generated file, such as a missing bracket
		if (SyntaxError(before, code) is { } error)
		{
			Report(TemplateDiagnostics.InvalidCode, new(span.Start + error.Span.Start, error.Span.Length), error.Message);
			return;
		}

		// each piece of code between the replacements keeps its own place in the template
		var position = 0;
		foreach (var (start, end, text) in replace?.Invoke(code) ?? [])
		{
			if (start > position)
			{
				AddMapped(before, code.Substring(position, start - position), span.Start + position);
				before = string.Empty;
			}

			(before, position) = (before + text, end);
		}

		if (position < code.Length)
		{
			AddMapped(before, code.Substring(position), span.Start + position);
			before = string.Empty;
		}

		_ = body.Append(before).Append(after);
	}

	// The code goes on a line of its own after #line, so the compiler reports errors in it at its place in the template.
	// The text before it is on the same line, because the compiler reports a value of the wrong type at the method's name.
	private void AddMapped(string before, string code, int position)
	{
		var lines = template.Lines.GetLinePositionSpan(new(position, code.Length));
		var (start, end) = (lines.Start, lines.End);

		// the compiler refuses a column over 65,536, such as after an inline image, so then give it only the line
		var place = Math.Max(start.Character, end.Character) < 65_536
			? Invariant($"({start.Line + 1},{start.Character + 1})-({end.Line + 1},{end.Character + 1}) {before.Length}")
			: Invariant($"{start.Line + 1}");

		_ = body
			.Append($"#line {place} \"{path}\"\n")
			.Append(before).Append(code)
			.Append("\n#line hidden\n");
	}

	// 'x is Some y' becomes 'H.Check(x) is (true, { } y)', because C# infers a type argument for a method but not for a
	// pattern. It stays a pattern so that, as in C#, using 'y' where there is no value is an error: an 'out' variable would
	// write a blank. 'x is Some' becomes 'H.Check(x).IsSome'; there is no 'is not Some', because that is 'is None'.
	// Looking the type up instead would make each template depend on the whole compilation. Only conditions have this,
	// because UnwrapOr does for a value. There is no 'is Ok y', because a failure belongs before the template (#141).
	private static IEnumerable<Replacement> GetSomePatterns(string code) =>
		SyntaxFactory.ParseExpression(code, options: ParseOptions)
			.DescendantNodesAndSelf()
			.SelectMany(node => node switch
			{
				IsPatternExpressionSyntax { Pattern: DeclarationPatternSyntax { Type: var type, Designation: var name } } x when IsSome(type) =>
					GetNamed(x, name, "is"),

				IsPatternExpressionSyntax { Pattern: UnaryPatternSyntax { Pattern: DeclarationPatternSyntax { Type: var type, Designation: var name } } } x when IsSome(type) =>
					GetNamed(x, name, "is not"),

				BinaryExpressionSyntax { RawKind: (int)SyntaxKind.IsExpression, Right: var type } x when IsSome(type) =>
					[new(x.SpanStart, x.SpanStart, Check), new(x.Left.Span.End, x.Span.End, ").IsSome")],

				_ =>
					Array.Empty<Replacement>()
			})
			.OrderBy(x => x.Start);

	private static bool IsSome(SyntaxNode type) =>
		type is IdentifierNameSyntax { Identifier.ValueText: "Some" };

	private static Replacement[] GetNamed(IsPatternExpressionSyntax x, VariableDesignationSyntax name, string test) =>
		[
			new(x.SpanStart, x.SpanStart, Check),
			new(x.Expression.Span.End, name.SpanStart, $") {test} (true, {{ }} "),
			new(name.Span.End, name.Span.End, ")")
		];

	// the first syntax error in the code, with its position in the code
	private static (TextSpan Span, string Message)? SyntaxError(string before, string code)
	{
		// a list is not an expression, so parse the statement it becomes
		var (offset, text) = before == EachStart ? (before.Length, $"{before}{code}\n);") : (0, code);
		SyntaxNode node = offset > 0
			? SyntaxFactory.ParseStatement(text, options: ParseOptions, consumeFullText: false)
			: SyntaxFactory.ParseExpression(text, options: ParseOptions, consumeFullText: false);

		if (node.GetDiagnostics().Where(x => x.Severity == DiagnosticSeverity.Error).OrderBy(x => x.Location.SourceSpan.Start).FirstOrDefault() is { } error)
		{
			// an error at the end can be just outside the code
			var found = error.Location.SourceSpan;
			var start = Math.Min(Math.Max(found.Start - offset, 0), code.Length);
			var end = Math.Min(Math.Max(found.End - offset, start), code.Length);
			return (TextSpan.FromBounds(start, end), error.GetMessage(CultureInfo.InvariantCulture));
		}

		if (offset == 0 && node.FullSpan.End < code.Length)
		{
			var extra = SyntaxFactory.ParseToken(code, node.FullSpan.End);
			var start = node.FullSpan.End + extra.LeadingTrivia.FullSpan.Length;
			return (new(start, extra.Span.Length), $"'{extra.Text}' is not expected here");
		}

		return null;
	}

	private void Report(DiagnosticDescriptor descriptor, TextSpan span, params object[] args) =>
		diagnostics.Add(Diagnostic.Create(descriptor, Location.Create(path, span, template.Lines.GetLinePositionSpan(span)), args));

	private string Describe(OpenBlock block) =>
		Invariant($"the '{(block.HasElse ? "else" : block.Keyword)}' on line {template.Lines.GetLinePosition(block.Tag.Start).Line + 1}");

	private static string Quote(string text) =>
		SymbolDisplay.FormatLiteral(text, quote: true);

	/// <summary>
	/// A block that has not been closed yet.
	/// </summary>
	/// <param name="Keyword">Keyword that opened it.</param>
	/// <param name="Tag">Where the tag that opened it is in the template.</param>
	/// <param name="HasElse">Whether it has had its <c>else</c>.</param>
	private readonly record struct OpenBlock(string Keyword, TextSpan Tag, bool HasElse);

	/// <summary>
	/// Part of a template's code to write differently.
	/// </summary>
	/// <param name="Start">Where the part starts in the code.</param>
	/// <param name="End">Where the part ends in the code - the same as <paramref name="Start"/> to only insert text.</param>
	/// <param name="Text">C# to write instead.</param>
	private readonly record struct Replacement(int Start, int End, string Text);
}
