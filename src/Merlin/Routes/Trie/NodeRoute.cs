// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using Merlin.Domain;

namespace Merlin.Routes.Trie;

/// <summary>
/// A route that ends at a <see cref="Node"/>: its handler and the template it came from.
/// </summary>
/// <param name="Source">Route template, for error messages.</param>
/// <param name="Handler">Handler as mapped; a <see cref="HandlerFactory"/> is replaced by the handler it returns when the router is locked.</param>
internal readonly record struct NodeRoute(string Source, MappedHandler Handler)
{
	/// <summary>
	/// Resolve this route's handler to the <see cref="Domain.Handler"/> or <see cref="HandlerAsync"/> used for requests.
	/// </summary>
	/// <param name="method">HTTP method, for error messages.</param>
	/// <param name="container">Singleton-only services, passed to a handler factory.</param>
	/// <returns>This route with its resolved handler.</returns>
	/// <exception cref="InvalidOperationException">The handler factory threw or did not return a handler; the original exception is the inner exception.</exception>
	public NodeRoute Resolve(Method method, Container container) =>
		this with { Handler = GetHandler(method, container) };

	/// <summary>
	/// Get the handler used for requests: keep a synchronous or asynchronous handler as it is, or call a factory.
	/// </summary>
	/// <param name="method">HTTP method, for error messages.</param>
	/// <param name="container">Singleton-only services, passed to a handler factory.</param>
	/// <returns>The synchronous or asynchronous handler.</returns>
	/// <exception cref="InvalidOperationException">The handler factory threw or did not return a handler; the original exception is the inner exception.</exception>
	private MappedHandler GetHandler(Method method, Container container)
	{
		try
		{
			return Handler switch
			{
				Domain.Handler or HandlerAsync =>
					Handler,

				HandlerFactory f =>
					f(container) switch
					{
						Handler h =>
							h,

						HandlerAsync h =>
							h,

						_ =>
							throw new InvalidOperationException("The handler factory did not return a handler.")
					}
			};
		}
		catch (Exception ex)
		{
			throw new InvalidOperationException($"{method.Value} {Source}: the handler factory failed.", ex);
		}
	}
}

