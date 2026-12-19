// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Merlin.Analyzers;

/// <summary>
/// Extension methods for operations: the compiler's view of what code does.
/// </summary>
internal static class OperationExtensions
{
	/// <summary>
	/// Get the argument passed for a parameter, whatever order the call writes them in.
	/// </summary>
	/// <param name="this">Method call.</param>
	/// <param name="ordinal">Position of the parameter - in an extension method, <c>0</c> is <c>this</c>.</param>
	/// <returns>The argument's value.</returns>
	internal static IOperation Argument(this IInvocationOperation @this, int ordinal) =>
		@this.Arguments.First(x => x.Parameter?.Ordinal == ordinal).Value;

	/// <summary>
	/// Remove the conversions around a value, such as the one from a lambda to a delegate.
	/// </summary>
	/// <param name="this">Value.</param>
	/// <returns>The value that is converted, or <paramref name="this"/> if it isn't.</returns>
	internal static IOperation Unwrap(this IOperation @this) =>
		@this switch
		{
			IConversionOperation x =>
				x.Operand.Unwrap(),

			IDelegateCreationOperation x =>
				x.Target.Unwrap(),

			IParenthesizedOperation x =>
				x.Operand.Unwrap(),

			_ =>
				@this
		};
}
