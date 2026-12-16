// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Globalization;
using System.Reflection;
using Merlin.Plume.Extensions;
using Merlin.Replies;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using Wrap.Testing;

namespace Merlin.Plume.Generators.Emitter_Tests;

public sealed record class Post(string Title, DateOnly Date, bool Published = true, string? Note = null);

public partial class Emit_Tests
{
	private const string Path =
		"Views/Test.plume";

	private static readonly MetadataReference[] References =
		[.. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
			.Split(System.IO.Path.PathSeparator)
			.Select(x => MetadataReference.CreateFromFile(x))];

	private static readonly Post Hello =
		new("Hello <b>", new(2026, 12, 16));

	private static (string Body, Diagnostic[] Diagnostics) Emit(string template)
	{
		var (body, diagnostics) = Emitter.Emit(Path, SourceText.From(template));
		return (body, [.. diagnostics]);
	}

	/// <summary>
	/// Compile a template as the body of a method with parameters <c>post</c>, <c>posts</c> and <c>user</c>.
	/// </summary>
	private static CSharpCompilation Compile(string body) =>
		CSharpCompilation.Create(
			$"Template{Guid.NewGuid():N}",
			[CSharpSyntaxTree.ParseText(
				$$"""
				#nullable enable
				using System.Linq;
				using Wrap.Extensions;
				public static class View
				{
					public static Merlin.Plume.Html Render({{typeof(Post).FullName}} post, {{typeof(Post).FullName}}[] posts, string? user)
					{
				{{body}}
					}
				}
				""",
				path: "Generated.cs",
				cancellationToken: TestContext.Current.CancellationToken)],
			References,
			new(OutputKind.DynamicallyLinkedLibrary));

	private static string Render(string template, Post[]? posts = null, string? user = null, Post? post = null)
	{
		var (body, diagnostics) = Emit(template);
		Assert.Empty(diagnostics);

		using var stream = new MemoryStream();
		var built = Compile(body).Emit(stream, cancellationToken: TestContext.Current.CancellationToken);
		Assert.Empty(built.Diagnostics.Where(x => x.Severity >= DiagnosticSeverity.Warning));

		var html = Assembly.Load(stream.ToArray()).GetType("View")!.GetMethod("Render")!.Invoke(null, [post ?? Hello, posts ?? [], user]);
		return Assert.IsType<HtmlReply>(Reply.Html((Html)html!).AssertOk()).Content!;
	}

	/// <summary>
	/// Describe a diagnostic as its ID and the text it points to in the template.
	/// </summary>
	private static string Describe(Diagnostic diagnostic, string template)
	{
		var mapped = diagnostic.Location.GetMappedLineSpan();
		Assert.Equal(Path, mapped.Path);
		return $"{diagnostic.Id} {SourceText.From(template).ToString(SourceText.From(template).Lines.GetTextSpan(mapped.Span))}";
	}

	private static string[] Mistakes(string template) =>
		[.. Emit(template).Diagnostics.Select(x => Describe(x, template))];

	private static string[] CompilerErrors(string template)
	{
		var (body, diagnostics) = Emit(template);
		Assert.Empty(diagnostics);
		return
		[.. Compile(body)
			.GetDiagnostics(TestContext.Current.CancellationToken)
			.Where(x => x.Severity >= DiagnosticSeverity.Warning)
			.Select(x => Describe(x, template))];
	}

	private static string Message(string template) =>
		Assert.Single(Emit(template).Diagnostics).GetMessage(CultureInfo.InvariantCulture);
}
