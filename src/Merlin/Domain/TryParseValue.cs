// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.Diagnostics.CodeAnalysis;

namespace Merlin.Domain;

/// <summary>
/// Attempt to parse a value.
/// </summary>
/// <param name="input">Input text.</param>
/// <param name="value">The parsed value, if successful.</param>
/// <returns>True if the text was parsed.</returns>
public delegate bool TryParseValue(ReadOnlySpan<char> input, [NotNullWhen(true)] out object? value);
