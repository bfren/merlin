// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.Collections.Generic;
using Merlin.Domain;
using Wrap;

namespace Merlin.Routes.Building;

/// <summary>
/// The hooks used on one level - the router, a group or a route - with a link to the level above, so a route's hooks
/// can be found by walking out from the route to the router.
/// </summary>
/// <remarks>
/// Each builder holds one and adds to it in <c>Use</c>; routes hold a reference rather than a copy, so a hook used after a
/// route is mapped still wraps it.
/// </remarks>
internal sealed class Hooks
{
	/// <summary>
	/// Gets the hooks of the level above: the outer group's, or the router's - <c>None</c> for the router's own.
	/// </summary>
	internal Maybe<Hooks> Parent { get; }

	private readonly List<Func<Container, Hook>> hooks =
		[];

	/// <summary>
	/// Create an empty level of hooks.
	/// </summary>
	/// <param name="parent">Hooks of the level above - <c>None</c> for the router's own.</param>
	public Hooks(Maybe<Hooks> parent) =>
		Parent = parent;

	/// <summary>
	/// Add a hook after any already added to this level, so it runs inside them.
	/// </summary>
	/// <param name="hook">Hook to add.</param>
	internal void Add(Hook hook) =>
		// stored as a factory too, so plain hooks and hook factories keep the order they were added in
		hooks.Add(_ => hook);

	/// <summary>
	/// Add a hook made from a service after any already added to this level, so it runs inside them.
	/// </summary>
	/// <remarks>
	/// <paramref name="hook"/> isn't called here: it is called with the resolved service once for each route, when the router is locked.
	/// </remarks>
	/// <typeparam name="T">Service the hook needs, registered as a singleton.</typeparam>
	/// <param name="hook">Makes the hook from the service.</param>
	internal void Add<T>(Func<T, Hook> hook)
		where T : notnull =>
		hooks.Add(c => hook(c.Get<T>()));

	/// <summary>
	/// Wrap a route's handler with the hooks of this level and every level above it, the router's outermost.
	/// </summary>
	/// <param name="handler">The route's resolved handler.</param>
	/// <param name="container">Singleton-only services, passed to hook factories.</param>
	/// <returns><paramref name="handler"/> itself if no level has any hooks, otherwise an asynchronous handler that runs the hooks around it.</returns>
	internal RequestHandler Compose(RequestHandler handler, Container container) =>
		Any() switch
		{
			false =>
				handler,

			true =>
				Wrap(
					handler switch
					{
						Handler h =>
							req => h(req).AsTask(),

						HandlerAsync h =>
							h
					},
					container
				)
		};

	/// <summary>
	/// Whether this level or any level above it has a hook.
	/// </summary>
	/// <returns><see langword="true"/> if there is at least one hook to wrap a handler with.</returns>
	private bool Any() =>
		hooks.Count > 0 || (Parent is Some<Hooks>(var p) && p.Any());

	/// <summary>
	/// Wrap a handler with this level's hooks, the last added innermost, then with the hooks of the levels above.
	/// </summary>
	/// <param name="next">The handler, or the handler already wrapped by the levels below.</param>
	/// <param name="container">Singleton-only services, passed to hook factories.</param>
	/// <returns><paramref name="next"/> with this level's hooks and every level above's around it.</returns>
	private HandlerAsync Wrap(HandlerAsync next, Container container)
	{
		// the last hook added wraps the handler first, so the first one added runs first on a request
		for (var i = hooks.Count - 1; i >= 0; i--)
		{
			var factory = hooks[i];
			var hook = factory(container);
			next = hook(next);
		}

		return Parent switch
		{
			Some<Hooks>(var p) =>
				p.Wrap(next, container),

			_ =>
				next
		};
	}
}
