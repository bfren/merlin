// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace Merlin.Domain;

/// <summary>
/// Format a value.
/// </summary>
/// <param name="value">The value to format.</param>
/// <returns>Formatted string.</returns>
public delegate string FormatValue(object? value);
