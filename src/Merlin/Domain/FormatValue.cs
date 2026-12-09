// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace Merlin.Domain;

/// <summary>
/// Format a route value as URL text, before it is escaped: the text must be what the param type's
/// <see cref="TryParseValue"/> reads, or building the URL fails.
/// </summary>
/// <param name="value">The value to format.</param>
/// <returns>Formatted string.</returns>
public delegate string FormatValue(object? value);
