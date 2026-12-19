// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Merlin.Analyzers;

/// <summary>
/// Checks that each handler reads only the route values its template has, as the types they are.
/// </summary>
/// <remarks>
/// It never reports a correct route, as that would stop a correct app from building: where it can't be sure, it
/// reports nothing.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class RouteAnalyzer : DiagnosticAnalyzer
{
	/// <inheritdoc/>
	public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
		[RouteDiagnostics.WrongType, RouteDiagnostics.MissingName, RouteDiagnostics.OptionalValue];

	/// <inheritdoc/>
	public override void Initialize(AnalysisContext context)
	{
		// generated code can map a handler too, but a mistake in it is not one the user can fix
		context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.Analyze);
		context.EnableConcurrentExecution();
		context.RegisterCompilationStartAction(static start =>
		{
			foreach (var types in MerlinTypes.Find(start.Compilation))
			{
				Register(start, types);
			}
		});
	}

	private static void Register(CompilationStartAnalysisContext context, MerlinTypes types)
	{
		// a method can be in another file from the route it's mapped to, so these are compared when both have been read
		var mapped = new ConcurrentBag<(ISymbol Method, Route Route)>();
		var reads = new ConcurrentBag<(ISymbol Method, RouteRead Read)>();

		// every call and reference to a method in the project, including the references that map it
		var uses = new ConcurrentBag<ISymbol>();

		context.RegisterOperationAction(ctx =>
			AddUse(uses, ((IMethodReferenceOperation)ctx.Operation).Method, ctx.Compilation),
			OperationKind.MethodReference);

		context.RegisterOperationAction(ctx =>
		{
			var call = (IInvocationOperation)ctx.Operation;
			AddUse(uses, call.TargetMethod, ctx.Compilation);

			foreach (var read in RouteRead.Find([call], types))
			{
				foreach (var method in GetMethod(read, ctx.ContainingSymbol))
				{
					reads.Add((method, read));
				}
			}

			foreach (var handler in GetHandlers(call, types))
			{
				var route = Route.Read(call.Instance, types);
				if (handler is IMethodReferenceOperation reference)
				{
					if (!CanBeOverridden(reference))
					{
						mapped.Add((Declaration(reference.Method), route));
					}
				}
				else if (handler is IAnonymousFunctionOperation lambda)
				{
					// a lambda has one route, so it can be checked now, which lets an editor show mistakes while typing
					foreach (var mistake in RouteRead.Find(lambda.Descendants(), types)
						.Where(x => SymbolEqualityComparer.Default.Equals(x.Request.ContainingSymbol, lambda.Symbol))
						.SelectMany(x => x.Check(route, types, ctx.Compilation)))
					{
						ctx.ReportDiagnostic(mistake);
					}
				}
			}
		}, OperationKind.Invocation);

		context.RegisterCompilationEndAction(ctx =>
		{
			var routes = mapped.ToLookup(x => x.Method, x => x.Route, SymbolEqualityComparer.Default);
			var useCounts = uses.ToLookup(x => x, SymbolEqualityComparer.Default);

			foreach (var (method, read) in reads)
			{
				var isUsedElsewhere = IsVisibleToOtherProjects(method, ctx.Compilation) ||
					useCounts[method].Count() > routes[method].Count();

				foreach (var mistake in Check(read, routes[method], isUsedElsewhere, types, ctx.Compilation))
				{
					ctx.ReportDiagnostic(mistake);
				}
			}
		});
	}

	private static void AddUse(ConcurrentBag<ISymbol> uses, IMethodSymbol method, Compilation compilation)
	{
		if (SymbolEqualityComparer.Default.Equals(method.ContainingAssembly, compilation.Assembly))
		{
			uses.Add(Declaration(method));
		}
	}

	// another project can map a library's public methods
	private static bool IsVisibleToOtherProjects(ISymbol method, Compilation compilation)
	{
		for (var symbol = method; symbol is not null and not INamespaceSymbol; symbol = symbol.ContainingSymbol)
		{
			if (symbol.DeclaredAccessibility is not (
				Accessibility.Public or Accessibility.Protected or Accessibility.ProtectedOrInternal))
			{
				return false;
			}
		}

		return compilation.Options.OutputKind == OutputKind.DynamicallyLinkedLibrary;
	}

	// the service may be a derived class, and then this method's body is not the one that runs
	private static bool CanBeOverridden(IMethodReferenceOperation reference) =>
		reference.IsVirtual && !reference.Method.IsSealed && reference.Instance?.Type is not { IsSealed: true };

	private static IEnumerable<Diagnostic> Check(
		RouteRead read,
		IEnumerable<Route> mapped,
		bool isUsedElsewhere,
		MerlinTypes types,
		Compilation compilation
	)
	{
		// the same handler can be mapped twice to one template, e.g. for GET and POST
		var routes = mapped
			.GroupBy(x => (x.Template, x.IsComplete))
			.Select(x => x.First())
			.ToImmutableArray();

		// RouteOrNone gives None for a name the route doesn't have, so one handler can serve /posts and
		// /posts/{id:int}: the name is only a mistake if none of the handler's routes has it, and all of them are
		// known. A use that doesn't map it, such as a call from a lambda, may be for another route.
		var mayHaveName = read.IsOrNone &&
			(isUsedElsewhere || routes.Any(x => !x.IsComplete || x.Named(read.Name).Any()));

		return routes
			.SelectMany(x => read.Check(x, types, compilation))
			.Where(x => !mayHaveName || x.Descriptor != RouteDiagnostics.MissingName);
	}

	/// <summary>
	/// Get the handlers passed to a method that adds one to a route, e.g. <c>Get</c>.
	/// </summary>
	/// <returns>
	/// Lambdas, and references to methods that are handlers or make them. Other operations, such as a handler in a
	/// variable, can't be traced, so the caller ignores them. Empty if <paramref name="call"/> doesn't add a handler.
	/// </returns>
	private static IEnumerable<IOperation> GetHandlers(IInvocationOperation call, MerlinTypes types)
	{
		if (!SymbolEqualityComparer.Default.Equals(call.TargetMethod.ContainingType, types.RouteBuilder) ||
			call.Arguments.Length != 1 ||
			call.TargetMethod.Parameters[0].Type is not INamedTypeSymbol type)
		{
			return [];
		}

		var value = call.Argument(0).Unwrap();
		return (types.IsHandler(type), type.DelegateInvokeMethod) switch
		{
			(true, _) =>
				[value],

			// a selector, e.g. p => p.GetPost: the handlers are what it returns
			(false, { } select) when types.IsHandler(select.ReturnType) =>
				value is IAnonymousFunctionOperation lambda
					? lambda.Descendants()
						.OfType<IReturnOperation>()
						.Where(x => SymbolEqualityComparer.Default.Equals(GetFunction(x, lambda.Symbol), lambda.Symbol))
						.SelectMany(x => x.ChildOperations)
						.Select(x => x.Unwrap())
					: [value],

			_ =>
				[]
		};
	}

	/// <summary>
	/// Get the method to look for in the app's routes: the one whose request is read, or the one that returns the
	/// lambda whose request is read, e.g. <c>HandlerAsync SayHello(ISpeak speak) => req => …</c>.
	/// </summary>
	/// <returns>The method - empty for any other lambda, such as one passed to <c>Get</c>.</returns>
	private static ImmutableArray<ISymbol> GetMethod(RouteRead read, ISymbol containing)
	{
		if (read.Request.ContainingSymbol is not IMethodSymbol { MethodKind: MethodKind.AnonymousFunction } lambda)
		{
			return [read.Request.ContainingSymbol];
		}

		// go out to the lambda, then through the conversions around it
		IOperation? operation = read.Call;
		while (operation is not null && !IsLambda(operation, lambda))
		{
			operation = operation.Parent;
		}

		do
		{
			operation = operation?.Parent;
		}
		while (operation is IConversionOperation or IDelegateCreationOperation or IParenthesizedOperation);

		return operation is IReturnOperation &&
			GetFunction(operation, containing) is IMethodSymbol { MethodKind: not MethodKind.AnonymousFunction } method
				? [method]
				: [];
	}

	private static bool IsLambda(IOperation operation, ISymbol symbol) =>
		operation is IAnonymousFunctionOperation x && SymbolEqualityComparer.Default.Equals(x.Symbol, symbol);

	/// <summary>
	/// Get the lambda or local function an operation is directly inside, or <paramref name="containing"/> if it is in
	/// neither.
	/// </summary>
	private static ISymbol GetFunction(IOperation operation, ISymbol containing)
	{
		for (var parent = operation.Parent; parent is not null; parent = parent.Parent)
		{
			if (parent is IAnonymousFunctionOperation lambda)
			{
				return lambda.Symbol;
			}

			if (parent is ILocalFunctionOperation local)
			{
				return local.Symbol;
			}
		}

		return containing;
	}

	/// <summary>
	/// Get a method as its body sees it: without type arguments, and as an extension or partial method is declared.
	/// </summary>
	private static IMethodSymbol Declaration(IMethodSymbol method)
	{
		var declared = (method.ReducedFrom ?? method).OriginalDefinition;
		return declared.PartialImplementationPart ?? declared;
	}
}
