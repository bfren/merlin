// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace Merlin;


/// <summary>
/// Temporary: an unannotated reflection call, to prove the native AOT smoke test fails on it (#119).
/// </summary>
public static class AotProbe
{
	/// <summary>
	/// Create an instance of <paramref name="type"/>.
	/// </summary>
	/// <param name="type">Type to create.</param>
	/// <returns>The instance.</returns>
	public static object? Create(System.Type type) =>
		System.Activator.CreateInstance(type);
}
