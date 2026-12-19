// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Merlin.Analyzers.RouteAnalyzer_Tests;

public partial class Analyze_Tests
{
	private static readonly MetadataReference[] References =
		[.. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
			.Split(Path.PathSeparator)
			.Select(x => MetadataReference.CreateFromFile(x))];

	/// <summary>
	/// Analyze some routes, each a chain that starts with <c>router</c>, and the members their handlers are in.
	/// </summary>
	private static Task<string[]> Analyze(string routes, string members = "") =>
		AnalyzeFiles(
			$$"""
			namespace App;
			public static partial class Routes
			{
				public static void Map(Router router)
				{
					{{routes}}
				}
			}
			""",
			$$"""
			namespace App;
			public static partial class Routes
			{
				{{members}}
			}
			"""
		);

	/// <summary>
	/// Analyze some C# files, and return each mistake as its ID and the code it is on, in order.
	/// </summary>
	private static async Task<string[]> AnalyzeFiles(params string[] files) =>
		[.. (await GetDiagnostics(files)).Select(x => $"{x.Id} {GetCode(x.Location)}")];

	private static string GetCode(Location location) =>
		location.SourceTree!.GetText(TestContext.Current.CancellationToken).ToString(location.SourceSpan);

	private static SyntaxTree Parse(string code, string path) =>
		CSharpSyntaxTree.ParseText(code, path: path, cancellationToken: TestContext.Current.CancellationToken);

	private static async Task<ImmutableArray<Diagnostic>> GetDiagnostics(params string[] files)
	{
		// an exception in an analyzer is reported as a diagnostic (AD0001), so it fails the test too
		var diagnostics = await Compile(files).GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken);
		return
		[.. diagnostics
			.OrderBy(x => x.Location.SourceTree?.FilePath)
			.ThenBy(x => x.Location.SourceSpan.Start)
			.ThenBy(x => x.Id)
			.ThenBy(x => x.GetMessage())];
	}

	private static CompilationWithAnalyzers Compile(params string[] files)
	{
		const string usings = """
			global using System;
			global using System.Threading.Tasks;
			global using Merlin;
			global using Merlin.Domain;
			global using Merlin.Extensions;
			global using Merlin.Replies;
			global using Merlin.Routes;
			global using Merlin.Routes.Building;
			global using Wrap;
			global using Wrap.Extensions;
			global using Wrap.Linq;
			""";

		var compilation = CSharpCompilation.Create(
			"App",
			[.. files.Append(usings).Select((x, i) => Parse(x, $"{i}.cs"))],
			References,
			new(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

		// a test whose code doesn't build would pass for the wrong reason
		Assert.DoesNotContain(
			compilation.GetDiagnostics(TestContext.Current.CancellationToken),
			x => x.Severity == DiagnosticSeverity.Error);

		return compilation.WithAnalyzers([new RouteAnalyzer()]);
	}
}
