// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.Globalization;
using Merlin.Domain;
using Wrap.Extensions;

namespace Merlin.Extensions;

public static partial class HookExtensions
{
	extension(Hook)
	{
		/// <summary>
		/// Make a hook that times the rest of the request and adds the milliseconds to the reply as a <c>Server-Timing</c>
		/// header, e.g. <c>app;dur=1.23</c>, which browsers show in their developer tools.
		/// </summary>
		/// <remarks>
		/// The time covers the inner hooks and the handler, but not writing the reply. It replaces any <c>Server-Timing</c>
		/// header the reply already has. A failure or exception is passed on without the header, so to time errors too, use
		/// this before <c>ErrorPages</c>, which turns them into replies.
		/// </remarks>
		/// <returns>A hook that adds the time taken to the reply.</returns>
		public static Hook Timer() =>
			next => async req =>
			{
				var clock = TimeProvider.System;
				var start = clock.GetTimestamp();
				var result = await next(req);
				var ms = clock.GetElapsedTime(start).TotalMilliseconds;
				return result.Map(reply => reply with
				{
					Headers = reply.Headers.SetItem("Server-Timing", string.Create(CultureInfo.InvariantCulture, $"app;dur={ms:0.00}"))
				});
			};
	}
}
