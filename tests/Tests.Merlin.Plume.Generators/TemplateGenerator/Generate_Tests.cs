// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace Merlin.Plume.Generators.TemplateGenerator_Tests;

public partial class Generate_Tests
{
	private const string ViewsPath =
		"/app/Views/Views.cs";

	private static readonly MetadataReference[] References =
		[.. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
			.Split(Path.PathSeparator)
			.Select(x => MetadataReference.CreateFromFile(x))];

	private sealed class Template(string path, string text) : AdditionalText
	{
		public override string Path { get; } =
			path;

		public override SourceText GetText(CancellationToken cancellationToken = default) =>
			SourceText.From(text);
	}

	private static Template Index(string text = "<p></p>") =>
		new("/app/Views/index.plume", text);

	/// <summary>
	/// A C# file with a <c>Views</c> class that holds <paramref name="methods"/>.
	/// </summary>
	private static string Views(string methods) =>
		$$"""
		using Merlin.Plume;
		namespace App;
		public static partial class Views
		{
			{{methods}}
		}
		""";

	private static CSharpCompilation Compile(string code, NullableContextOptions nullable = NullableContextOptions.Enable) =>
		CSharpCompilation.Create(
			"App",
			[CSharpSyntaxTree.ParseText(code, path: ViewsPath, cancellationToken: TestContext.Current.CancellationToken)],
			References,
			new(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: nullable));

	private static CSharpGeneratorDriver Driver(params AdditionalText[] templates) =>
		CSharpGeneratorDriver.Create(
			[new TemplateGenerator().AsSourceGenerator()],
			templates,
			driverOptions: new(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true));

	/// <summary>
	/// Run the generator, and return every warning and error from it and the compiler, as its ID and file.
	/// </summary>
	private static string[] Run(string code, params AdditionalText[] templates)
	{
		_ = Driver(templates).RunGeneratorsAndUpdateCompilation(Compile(code), out var output, out var diagnostics, TestContext.Current.CancellationToken);
		return
		[.. diagnostics
			.Concat(output.GetDiagnostics(TestContext.Current.CancellationToken))
			.Where(x => x.Severity >= DiagnosticSeverity.Warning)
			.Select(x => $"{x.Id} {Path.GetFileName(x.Location.GetMappedLineSpan().Path)}")
			.Distinct()];
	}
}
