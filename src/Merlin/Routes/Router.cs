// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.Collections.Generic;
using Merlin.Domain;
using Merlin.Routes.Templates;
using Merlin.Routes.Trie;
using Microsoft.Extensions.DependencyInjection;

namespace Merlin.Routes;

/// <summary>
/// The route table: one trie per HTTP method, built from route templates at startup
/// and walked for each request.
/// </summary>
public sealed partial class Router
{
	private bool locked;

	/// <summary>
	/// The character between path segments, used to split templates and request paths and to join prefixes.
	/// </summary>
	internal const char Sep =
		'/';

	private readonly Dictionary<Method, Node> tries =
		[];

	private readonly Dictionary<string, Template> names =
		[with(StringComparer.Ordinal)];

	/// <summary>
	/// Gets the param types available to route templates - add custom types before mapping routes that use them.
	/// </summary>
	public ParamTypes Types { get; } =
		new();

	/// <summary>
	/// Throw if routes have been locked.
	/// </summary>
	/// <exception cref="InvalidOperationException">The router is locked.</exception>
	private void EnsureUnlocked()
	{
		if (locked)
		{
			throw new InvalidOperationException("Routes are locked - add all routes before the app starts.");
		}
	}

	/// <summary>
	/// Split part of a path into its segments, dropping empty ones and the whitespace around each.
	/// </summary>
	/// <param name="part">Path, prefix or template.</param>
	/// <returns>The segments, in order - empty if <paramref name="part"/> is only whitespace and separators.</returns>
	/// <exception cref="InvalidOperationException"><paramref name="part"/> is <see langword="null"/>.</exception>
	internal static string[] Split(string part) =>
		part?.Split(Sep, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
			?? throw new InvalidOperationException("A route template part cannot be null.");

	/// <summary>
	/// Join the segments of part of a path with one separator, without a leading or trailing one.
	/// </summary>
	/// <param name="part">Path, prefix or template.</param>
	/// <returns>The segments joined with <c>/</c> - empty if <paramref name="part"/> is only whitespace and separators.</returns>
	/// <exception cref="InvalidOperationException"><paramref name="part"/> is <see langword="null"/>.</exception>
	private static string Trim(string part) =>
		string.Join(Sep, Split(part));

	/// <summary>
	/// Trim a base path or group prefix, and throw if nothing is left.
	/// </summary>
	/// <param name="path">Base path or group prefix.</param>
	/// <param name="from">Name of the calling method, for the error message.</param>
	/// <returns>The segments of <paramref name="path"/> joined with <c>/</c>, without a leading or trailing one.</returns>
	/// <exception cref="InvalidOperationException"><paramref name="path"/> is <see langword="null"/>, empty or only whitespace and slashes.</exception>
	private string DisallowEmpty(string path, string from)
	{
		var trimmed = Trim(path);
		if (string.IsNullOrEmpty(trimmed))
		{
			throw new InvalidOperationException($"{from} path cannot be empty.");
		}

		return trimmed;
	}

	/// <summary>
	/// Resolve every route's handler to a <see cref="Handler"/> or a <see cref="HandlerAsync"/> (calling each <see cref="HandlerFactory"/> once),
	/// then prevent any more routes being added.
	/// </summary>
	/// <param name="provider">The application's root service provider.</param>
	/// <param name="services">The application's service registrations, used to check that handler factories only resolve singletons.</param>
	/// <exception cref="InvalidOperationException">The router is already locked, or a handler factory failed (including resolving a service that is not a singleton).</exception>
	internal void Lock(IServiceProvider provider, IServiceCollection services)
	{
		EnsureUnlocked();

		var container = new Container(provider, services);
		foreach (var (method, root) in tries)
		{
			Resolve(method, root, container);
		}

		locked = true;
	}
}
