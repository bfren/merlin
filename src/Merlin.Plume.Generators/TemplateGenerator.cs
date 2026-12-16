// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Merlin.Plume.Generators;

/// <summary>
/// Generates the body of each method marked with <c>[Template]</c> from its <c>.plume</c> file.
/// </summary>
[Generator]
public sealed partial class TemplateGenerator : IIncrementalGenerator
{
	/// <inheritdoc/>
	public void Initialize(IncrementalGeneratorInitializationContext context)
	{
		var declarations = context.SyntaxProvider
			.ForAttributeWithMetadataName(
				"Merlin.Plume.TemplateAttribute",
				predicate: static (node, _) => node is MethodDeclarationSyntax,
				transform: static (ctx, _) => GetDeclaration(ctx));

		var methods = declarations
			.Select(static (x, _) => x.Method)
			.Where(static x => x is not null)
			.Select(static (x, _) => x!)
			.Collect();

		// a project can list a file twice, so keep one of each
		var files = context.AdditionalTextsProvider
			.Where(static x => x.Path.EndsWith(TemplatePath.Extension, System.StringComparison.OrdinalIgnoreCase))
			.Collect()
			.SelectMany(static (x, _) => x
				.GroupBy(file => TemplatePath.Normalise(file.Path), TemplatePath.Comparer)
				.Select(group => group.First())
				.ToImmutableArray());

		// each file is on its own here, so saving one template generates only its own views again
		var views = files
			.Combine(methods)
			.SelectMany(static (x, _) => x.Right
				.Where(method => TemplatePath.Comparer.Equals(method.TemplatePath, TemplatePath.Normalise(x.Left.Path)))
				.Select(method => (File: x.Left, Method: method))
				.ToImmutableArray())
			.WithTrackingName("Views");

		context.RegisterSourceOutput(views, static (ctx, view) =>
			AddView(ctx, view.File, view.Method));

		// the paths alone, so that editing a template doesn't check every method again
		var paths = files
			.Select(static (x, _) => TemplatePath.Normalise(x.Path))
			.Collect();

		context.RegisterSourceOutput(declarations.Combine(paths), static (ctx, x) =>
			Check(ctx, x.Left, x.Right));
	}

	private static void AddView(SourceProductionContext context, AdditionalText file, TemplateMethod method)
	{
		// null if the file can't be read, which the compiler reports
		if (file.GetText(context.CancellationToken) is not { } template)
		{
			return;
		}

		var (body, diagnostics) = Emitter.Emit(file.Path, template);
		foreach (var diagnostic in diagnostics)
		{
			context.ReportDiagnostic(diagnostic);
		}

		context.AddSource(method.HintName, method.Before + body + method.After);
	}

	private static void Check(SourceProductionContext context, TemplateDeclaration declaration, ImmutableArray<string> paths)
	{
		if (declaration.Method is not { } method)
		{
			context.ReportDiagnostic(Diagnostic.Create(TemplateDiagnostics.InvalidMethod, declaration.Location, declaration.Name));
			return;
		}

		if (!paths.Contains(method.TemplatePath, TemplatePath.Comparer))
		{
			context.ReportDiagnostic(Diagnostic.Create(TemplateDiagnostics.MissingTemplate, declaration.Location, method.TemplatePath));

			// without a body the compiler would report the method as well
			context.AddSource(method.HintName, $"{method.Before}return default;\n{method.After}");
		}
	}
}
