// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace Merlin.Domain;

public sealed partial record class Method
{
	/// <summary>
	/// Get the named <see cref="Method"/> for a standard method, so a request doesn't wrap a new one.
	/// </summary>
	/// <param name="method">Request method, as Kestrel gives it.</param>
	/// <returns>The matching named method, or a new one for any other method.</returns>
	internal static Method StandardOrWrap(string method) =>
		method switch
		{
			"CONNECT" =>
				Connect,

			"DELETE" =>
				Delete,

			"GET" =>
				Get,

			"HEAD" =>
				Head,

			"OPTIONS" =>
				Options,

			"PATCH" =>
				Patch,

			"POST" =>
				Post,

			"PUT" =>
				Put,

			"TRACE" =>
				Trace,

			_ =>
				Wrap(method)
		};
}
