// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;

namespace Merlin.Domain;

/// <summary>
/// Typed values captured from a request path, keyed by parameter name (case-insensitive), in the order they were added.
/// </summary>
/// <remarks>
/// Each instance holds one value and the values it was added to, so adding a value allocates one object and copies nothing.
/// Finding a value checks each one in turn, which suits the few parameters a route has.
/// </remarks>
// adding a value costs 40 B, against 128 B for an ImmutableDictionary and at least 64 B for an array, which is copied
// each time (#48);
// a class and not a record, because a record's generated GetHashCode would never finish: Empty's previous values are itself
public sealed class RouteValuesDictionary : IReadOnlyDictionary<string, object>
{
	/// <summary>
	/// No values.
	/// </summary>
	public static readonly RouteValuesDictionary Empty =
		new();

	private readonly RouteValuesDictionary previous;

	private readonly string name;

	private readonly object value;

	/// <summary>
	/// Create <see cref="Empty"/>, which ends every chain of values.
	/// </summary>
	private RouteValuesDictionary() =>
		(previous, name, value) = (this, string.Empty, string.Empty);

	/// <summary>
	/// Create route values holding one value more than <paramref name="previous"/>.
	/// </summary>
	/// <param name="previous">The values added before this one.</param>
	/// <param name="name">Parameter name.</param>
	/// <param name="value">Typed value captured from the path.</param>
	private RouteValuesDictionary(RouteValuesDictionary previous, string name, object value) =>
		(this.previous, this.name, this.value) = (previous, name, value);

	/// <summary>
	/// Add a value, returning new route values.
	/// </summary>
	/// <param name="name">Parameter name.</param>
	/// <param name="value">Typed value captured from the path.</param>
	/// <returns>New route values holding the existing values and this one.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="name"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException">A value with this name (ignoring case) has already been added.</exception>
	public RouteValuesDictionary Add(string name, object value) =>
		ContainsKey(name)
			? throw new ArgumentException($"A route value named '{name}' has already been added.", nameof(name))
			: new(this, name, value);

	/// <inheritdoc/>
	public object this[string key] =>
		TryGetValue(key, out var found)
			? found
			: throw new KeyNotFoundException($"There is no route value named '{key}'.");

	/// <inheritdoc/>
	public IEnumerable<string> Keys =>
		this.Select(static v => v.Key);

	/// <inheritdoc/>
	public IEnumerable<object> Values =>
		this.Select(static v => v.Value);

	/// <inheritdoc/>
	public int Count
	{
		get
		{
			var count = 0;
			for (var v = this; v != Empty; v = v.previous)
			{
				count++;
			}

			return count;
		}
	}

	/// <inheritdoc/>
	public bool ContainsKey(string key) =>
		TryGetValue(key, out _);

	/// <inheritdoc/>
	public bool TryGetValue(string key, [MaybeNullWhen(false)] out object value)
	{
		ArgumentNullException.ThrowIfNull(key);

		for (var v = this; v != Empty; v = v.previous)
		{
			if (string.Equals(v.name, key, StringComparison.OrdinalIgnoreCase))
			{
				value = v.value;
				return true;
			}
		}

		value = default;
		return false;
	}

	/// <inheritdoc/>
	public IEnumerator<KeyValuePair<string, object>> GetEnumerator()
	{
		// the chain runs from the last value added to the first, and a stack turns it round
		var items = new Stack<KeyValuePair<string, object>>();
		for (var v = this; v != Empty; v = v.previous)
		{
			items.Push(new(v.name, v.value));
		}

		return items.GetEnumerator();
	}

	IEnumerator IEnumerable.GetEnumerator() =>
		GetEnumerator();
}
