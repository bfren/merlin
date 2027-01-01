// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace Merlin.Domain;

public static partial class HookExtensions
{
	extension(Hook)
	{
		/// <summary>
		/// Make a hook that sets the reply's <c>X-Content-Type-Options</c> header to <c>nosniff</c>, so browsers keep to its
		/// <c>Content-Type</c> and don't guess another from the content.
		/// </summary>
		/// <remarks>
		/// It replaces any <c>X-Content-Type-Options</c> header the reply already has, and applies to every reply whatever its
		/// status. A failure or exception is passed on without the header, so to cover errors too, use this before
		/// <c>ErrorPages</c>, which turns them into replies. Replies from ASP.NET Core middleware, such as static files, never
		/// reach a hook: for the header on every response, add middleware with
		/// <see cref="App.Use(System.Action{Microsoft.AspNetCore.Builder.IApplicationBuilder})"/>.
		/// </remarks>
		/// <returns>A hook that sets the header on the reply.</returns>
		public static Hook NoSniff() =>
			Hook.Header("X-Content-Type-Options", "nosniff");
	}
}
