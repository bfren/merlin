// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Merlin.Analyzers;

/// <summary>
/// Checks that the running app <c>App.StartAsync</c> returns is not thrown away.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class StartAnalyzer : DiagnosticAnalyzer
{
	// until 1.0.0-rc.1 StartAsync was the name of RunAsync, so a Program.cs from a beta still builds, but stops as soon
	// as it has started (#199)
	private static readonly DiagnosticDescriptor ThrownAway =
		new(
			"MERLIN004",
			"Running app is thrown away",
			"Keep what 'StartAsync' returns and dispose it, as in 'await using var running = await app.StartAsync();', " +
				"or use 'RunAsync' in Program.cs to keep the app running",
			"Merlin",
			DiagnosticSeverity.Warning,
			isEnabledByDefault: true
		);

	/// <inheritdoc/>
	public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
		[ThrownAway];

	/// <inheritdoc/>
	public override void Initialize(AnalysisContext context)
	{
		context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
		context.EnableConcurrentExecution();
		context.RegisterCompilationStartAction(static start =>
		{
			if (start.Compilation.GetTypeByMetadataName("Merlin.App") is not { } app)
			{
				return;
			}

			start.RegisterOperationAction(ctx =>
			{
				var call = (IInvocationOperation)ctx.Operation;
				if (call.TargetMethod.Name == "StartAsync" &&
					SymbolEqualityComparer.Default.Equals(call.TargetMethod.ContainingType, app) &&
					IsThrownAway(call))
				{
					ctx.ReportDiagnostic(Diagnostic.Create(ThrownAway, call.Syntax.GetLocation()));
				}
			}, OperationKind.Invocation);
		});
	}

	/// <summary>
	/// Whether nothing uses the result of a call: it is a statement, or is assigned to <c>_</c>.
	/// </summary>
	/// <param name="call">Call to <c>StartAsync</c>.</param>
	/// <returns>
	/// True if the result is thrown away - false if it is used, or if the call is all there is in a lambda.
	/// </returns>
	private static bool IsThrownAway(IInvocationOperation call)
	{
		var parent = call.Parent;
		while (parent is IAwaitOperation or
			IConversionOperation or
			IInvocationOperation
			{
				TargetMethod.Name: "ConfigureAwait" or "WaitAsync" or "Wait" or "GetAwaiter" or "GetResult"
			} or
			ISimpleAssignmentOperation { Target: IDiscardOperation })
		{
			parent = parent.Parent;
		}

		// a lambda such as () => app.StartAsync() is how a test checks that an app fails to start
		return parent is IExpressionStatementOperation { Syntax.Parent: not LambdaExpressionSyntax };
	}
}
