// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Wrap;

namespace Merlin.Extensions;

public static partial class ResultExtensions
{
	/// <summary>
	/// Check whether a result is a failure of kind <see cref="FailureKind.Cancelled"/>.
	/// </summary>
	/// <typeparam name="T">Value type.</typeparam>
	/// <param name="this">Result.</param>
	/// <returns>
	/// <see langword="true"/> if <paramref name="this"/> is a <see cref="Failure"/> whose kind is
	/// <see cref="FailureKind.Cancelled"/>; <see langword="false"/> if it is an <see cref="Ok{T}"/> or a failure of
	/// any other kind.
	/// </returns>
	internal static bool IsCancelled<T>(this Result<T> @this) =>
		@this is Failure f && f.Kind == FailureKind.Cancelled;
}
