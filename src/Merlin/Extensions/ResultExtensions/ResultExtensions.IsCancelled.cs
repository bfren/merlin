// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Replies;
using Wrap;

namespace Merlin.Extensions;

public static partial class ResultExtensions
{
	/// <summary>
	/// Check whether a reply is a failure of kind <see cref="FailureKind.Cancelled"/>.
	/// </summary>
	/// <param name="this">Reply result.</param>
	/// <returns>
	/// <see langword="true"/> if <paramref name="this"/> is a <see cref="Failure"/> whose kind is
	/// <see cref="FailureKind.Cancelled"/>; <see langword="false"/> if it is an <see cref="Ok{T}"/> reply or a failure of
	/// any other kind.
	/// </returns>
	internal static bool IsCancelled(this Result<Reply> @this) =>
		@this is Failure f && f.Kind == FailureKind.Cancelled;
}
