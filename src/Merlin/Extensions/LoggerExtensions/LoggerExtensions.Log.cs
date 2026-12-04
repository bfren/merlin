// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Microsoft.Extensions.Logging;
using Wrap;
using Wrap.Extensions;

namespace Merlin.Extensions;

public static partial class LoggerExtensions
{
	/// <summary>
	/// Log a failure at its own level, with its exception, message template and arguments,
	/// inside a scope named by its context (if it has one).
	/// </summary>
	/// <remarks>
	/// Anything the logger throws is not caught: use <see cref="TryLog"/> to ignore it.
	/// </remarks>
	/// <param name="this">Logger.</param>
	/// <param name="failure">Failure to log.</param>
	public static void Log(this ILogger @this, Failure failure)
	{
		var level = failure.Level.ToMsLevel();
		if (!@this.IsEnabled(level))
		{
			return;
		}

		using var _ = failure.Context is string ctx
			? @this.BeginScope(ctx)
			: null;

#pragma warning disable CA1848, CA2254 // template comes from the Failure, by design
		@this.Log(level, failure.Exception, failure.Message, failure.Args);
#pragma warning restore CA1848, CA2254
	}
}
