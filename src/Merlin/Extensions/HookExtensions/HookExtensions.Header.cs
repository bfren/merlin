// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Domain;
using Wrap.Extensions;

namespace Merlin.Extensions;

public static partial class HookExtensions
{
	extension(Hook)
	{
		/// <summary>
		/// Make a hook that sets a header on the reply, e.g. <c>X-Frame-Options</c> to <c>SAMEORIGIN</c>.
		/// </summary>
		/// <remarks>
		/// It replaces any header with that name the reply already has, and applies to every reply whatever its status. A failure
		/// or exception is passed on without the header, so to cover errors too, use this before <c>ErrorPages</c>, which turns
		/// them into replies. Replies from ASP.NET Core middleware, such as static files, never reach a hook: for a header on
		/// every response, add middleware with <see cref="App.Use(System.Action{Microsoft.AspNetCore.Builder.IApplicationBuilder})"/>.
		/// </remarks>
		/// <param name="name">Name of the header.</param>
		/// <param name="value">Value of the header, sent as it is.</param>
		/// <returns>A hook that sets the header on the reply.</returns>
		public static Hook Header(string name, string value) =>
			next => req =>
				next(req).MapAsync(r => r with { Headers = r.Headers.SetItem(name, value) });
	}
}
