// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Merlin.Analyzers.RouteAnalyzer_Tests;

public partial class Analyze_Tests
{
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

	/// <inheritdoc cref="AnalyzerRunner.Analyze"/>
	private static Task<string[]> AnalyzeFiles(params string[] files) =>
		AnalyzerRunner.Analyze(new RouteAnalyzer(), OutputKind.DynamicallyLinkedLibrary, files);

	private static Task<ImmutableArray<Diagnostic>> GetDiagnostics(params string[] files) =>
		AnalyzerRunner.GetDiagnostics(new RouteAnalyzer(), OutputKind.DynamicallyLinkedLibrary, files);

	private static CompilationWithAnalyzers Compile(params string[] files) =>
		AnalyzerRunner.Compile(new RouteAnalyzer(), OutputKind.DynamicallyLinkedLibrary, files);
}
