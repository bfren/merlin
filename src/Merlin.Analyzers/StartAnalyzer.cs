// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Merlin.Analyzers;

/// <summary>
/// Checks that the running app <c>App.StartAsync</c> returns is kept, so that it can be disposed.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class StartAnalyzer : DiagnosticAnalyzer
{
	// with nothing to dispose, an app in Program.cs stops as soon as it has started, and one in a test is never stopped
	// (#199)
	private static readonly DiagnosticDescriptor Lost =
		new(
			"MERLIN004",
			"Running app is lost",
			"Keep what 'StartAsync' returns and dispose it, as in 'await using var running = await app.StartAsync();', " +
				"or use 'RunAsync' in Program.cs to keep the app running",
			"Merlin",
			DiagnosticSeverity.Warning,
			isEnabledByDefault: true
		);

	/// <inheritdoc/>
	public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
		[Lost];

	/// <inheritdoc/>
	public override void Initialize(AnalysisContext context)
	{
		context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
		context.EnableConcurrentExecution();
		context.RegisterCompilationStartAction(static start =>
		{
			if (start.Compilation.GetTypeByMetadataName("Merlin.App") is not { } app ||
				start.Compilation.GetTypeByMetadataName("Merlin.App+Running") is not { } running ||
				start.Compilation.GetTypeByMetadataName("System.Threading.Tasks.Task") is not { } task)
			{
				return;
			}

			start.RegisterOperationAction(ctx =>
			{
				var call = (IInvocationOperation)ctx.Operation;
				if (call.TargetMethod.Name == "StartAsync" &&
					SymbolEqualityComparer.Default.Equals(call.TargetMethod.ContainingType, app) &&
					IsLost(call, running, task))
				{
					ctx.ReportDiagnostic(Diagnostic.Create(Lost, call.Syntax.GetLocation()));
				}
			}, OperationKind.Invocation);
		});
	}

	/// <summary>
	/// Check whether a call leaves nothing to dispose: its result is thrown away, handed on as a <c>Task</c> with no
	/// result, or read only for its address.
	/// </summary>
	/// <param name="call">Call to <c>StartAsync</c>.</param>
	/// <param name="running"><c>Merlin.App.Running</c>.</param>
	/// <param name="task"><c>System.Threading.Tasks.Task</c>.</param>
	/// <returns>
	/// True if the running app is lost - false if it is kept, or if the call is all there is in a lambda that doesn't
	/// return it.
	/// </returns>
	private static bool IsLost(IInvocationOperation call, INamedTypeSymbol running, INamedTypeSymbol task)
	{
		// go out through whatever waits for the app
		IOperation result = call;
		while (result.Parent is { } parent && (
			parent is IAwaitOperation or
				IInvocationOperation
			{
				TargetMethod.Name: "ConfigureAwait" or "WaitAsync" or "GetAwaiter" or "GetResult"
			} or
				IPropertyReferenceOperation { Property.Name: "Result" } or
				ISimpleAssignmentOperation { Target: IDiscardOperation } ||
			// app?.StartAsync(), but not a use of the result, such as (await app.StartAsync())?.DisposeAsync()
			(parent is IConditionalAccessOperation x && x.WhenNotNull == result)))
		{
			result = parent;
		}

		return result.Parent switch
		{
			IExpressionStatementOperation x =>
				!IsLambdaBody(x),

			// Wait returns nothing, or whether the app started in time
			IInvocationOperation { TargetMethod.Name: "Wait" } x =>
				!IsLambdaBody(x.Parent),

			IConversionOperation x when SymbolEqualityComparer.Default.Equals(x.Type, task) =>
				!IsLambdaBody(x.Parent),

			IPropertyReferenceOperation x =>
				IsAddress(x),

			IConditionalAccessOperation { WhenNotNull: IPropertyReferenceOperation x } =>
				IsAddress(x),

			_ =>
				false
		};

		bool IsAddress(IPropertyReferenceOperation x) =>
			SymbolEqualityComparer.Default.Equals(x.Property.ContainingType, running);
	}

	// a lambda such as () => app.StartAsync() is how a test checks that an app fails to start
	private static bool IsLambdaBody(IOperation? operation) =>
		operation switch
		{
			IConversionOperation or IConditionalAccessOperation =>
				IsLambdaBody(operation.Parent),

			IExpressionStatementOperation or IReturnOperation =>
				operation.Syntax.Parent is LambdaExpressionSyntax,

			_ =>
				false
		};
}
