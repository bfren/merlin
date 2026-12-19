// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace System.Runtime.CompilerServices;

/// <summary>
/// The compiler needs this type for the <c>init</c> accessors of records, and netstandard2.0 doesn't have it.
/// </summary>
internal static class IsExternalInit;
