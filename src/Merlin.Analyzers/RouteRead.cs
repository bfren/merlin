// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Operations;

namespace Merlin.Analyzers;

/// <summary>
/// A call to <c>Route&lt;T&gt;</c> or <c>RouteOrNone&lt;T&gt;</c>.
/// </summary>
/// <param name="Request">The request it reads from: a parameter of the handler.</param>
/// <param name="Name">Name of the route value.</param>
/// <param name="Type">Type the value is read as.</param>
/// <param name="IsOrNone">Whether it is <c>RouteOrNone&lt;T&gt;</c>.</param>
/// <param name="Call">The call.</param>
internal sealed record class RouteRead(
	IParameterSymbol Request,
	string Name,
	ITypeSymbol Type,
	bool IsOrNone,
	IInvocationOperation Call
)
{
	/// <summary>
	/// Find the calls to <c>Route&lt;T&gt;</c> and <c>RouteOrNone&lt;T&gt;</c> in some code.
	/// </summary>
	/// <remarks>
	/// Leaves out a call whose name isn't a constant, and one on a request that isn't a parameter, such as a variable:
	/// it may not be the request the handler was given.
	/// </remarks>
	/// <param name="operations">Operations to look in.</param>
	/// <param name="types">Merlin's types.</param>
	/// <returns>The calls.</returns>
	internal static IEnumerable<RouteRead> Find(IEnumerable<IOperation> operations, MerlinTypes types) =>
		from call in operations.OfType<IInvocationOperation>()
		let method = call.TargetMethod
		where method.Name is "Route" or "RouteOrNone"
			&& method.TypeArguments.Length == 1
			&& SymbolEqualityComparer.Default.Equals(method.ContainingType, types.ReqExtensions)
		let request = call.Argument(0).Unwrap() as IParameterReferenceOperation
		let name = call.Argument(1).ConstantValue.Value as string
		where request is not null && name is not null
		select new RouteRead(request.Parameter, name, method.TypeArguments[0], method.Name == "RouteOrNone", call);

	/// <summary>
	/// Compare this with a route.
	/// </summary>
	/// <param name="route">Route the handler is mapped to.</param>
	/// <param name="types">Merlin's types.</param>
	/// <param name="compilation">The project being built.</param>
	/// <returns>The mistakes - empty if there are none, or the route isn't known well enough to be sure.</returns>
	internal IEnumerable<Diagnostic> Check(Route route, MerlinTypes types, Compilation compilation)
	{
		var isFound = false;
		foreach (var param in route.Named(Name))
		{
			isFound = true;

			// an app's own param types aren't in the list
			if (types.ParamTypes.TryGetValue(param.Type, out var actual) && !CanRead(actual, compilation))
			{
				yield return Report(
					RouteDiagnostics.WrongType,
					Name,
					route.Template,
					actual.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
					Type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)
				);
			}

			if (param.IsOptional && !IsOrNone)
			{
				yield return Report(RouteDiagnostics.OptionalValue, Name, route.Template);
			}
		}

		if (!isFound && route.IsComplete)
		{
			yield return Report(RouteDiagnostics.MissingName, Name, route.Template);
		}
	}

	/// <summary>
	/// Whether a value that is an <paramref name="actual"/> matches the pattern <c>T v</c>, which is how Merlin tests
	/// it: true for the type itself, its nullable form, its base types and its interfaces.
	/// </summary>
	private bool CanRead(ITypeSymbol actual, Compilation compilation)
	{
		// it depends on a generic handler's own T, or is dynamic, or doesn't exist, which the compiler reports
		if (HasTypeParameter(Type) || Type.TypeKind is TypeKind.Dynamic or TypeKind.Error)
		{
			return true;
		}

		var conversion = compilation.ClassifyConversion(actual, Type);
		return conversion.IsIdentity
			|| conversion.IsBoxing
			|| (conversion.IsImplicit && conversion.IsReference)
			|| (Type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable
				&& SymbolEqualityComparer.Default.Equals(nullable.TypeArguments[0], actual));
	}

	private static bool HasTypeParameter(ITypeSymbol type) =>
		type switch
		{
			ITypeParameterSymbol =>
				true,

			IArrayTypeSymbol x =>
				HasTypeParameter(x.ElementType),

			INamedTypeSymbol x =>
				x.TypeArguments.Any(HasTypeParameter) || (x.ContainingType is { } outer && HasTypeParameter(outer)),

			_ =>
				false
		};

	private Diagnostic Report(DiagnosticDescriptor descriptor, params object[] args) =>
		Diagnostic.Create(descriptor, Call.Syntax.GetLocation(), args);
}
