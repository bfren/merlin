// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

// The compiler needs these types for records and closed hierarchies, and netstandard2.0 doesn't have them.
namespace System.Runtime.CompilerServices;

/// <summary>
/// Needed for the <c>init</c> accessors of records.
/// </summary>
internal static class IsExternalInit;

/// <summary>
/// Needed for <c>closed</c> types.
/// </summary>
[AttributeUsage(AttributeTargets.Class)]
internal sealed class IsClosedTypeAttribute : Attribute;

/// <summary>
/// Needed for <c>closed</c> types.
/// </summary>
/// <param name="featureName">Compiler feature.</param>
[AttributeUsage(AttributeTargets.All, AllowMultiple = true)]
internal sealed class CompilerFeatureRequiredAttribute(string featureName) : Attribute
{
	/// <summary>
	/// Gets the compiler feature.
	/// </summary>
	public string FeatureName { get; } =
		featureName;
}
