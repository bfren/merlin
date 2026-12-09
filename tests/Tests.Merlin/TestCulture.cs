// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Globalization;
using Wrap;

namespace Merlin;

internal static class TestCulture
{
	/// <summary>
	/// Set the current culture until the returned value is disposed, so a test can show that the server's culture is
	/// ignored.
	/// </summary>
	public static IDisposable SetCurrent(string name)
	{
		var previous = CultureInfo.CurrentCulture;
		CultureInfo.CurrentCulture = new(name);
		return new Restore(() => CultureInfo.CurrentCulture = previous);
	}

	/// <summary>
	/// Set <c>F.DefaultCulture</c> until the returned value is disposed, so a test can show that text shown to people follows
	/// it, and that URLs ignore it.
	/// It is shared by every test, so only call this from a class in the <see cref="DefaultCultureCollection"/>.
	/// </summary>
	public static IDisposable SetDefault(string name)
	{
		var previous = F.DefaultCulture;
		F.DefaultCulture = new(name);
		return new Restore(() => F.DefaultCulture = previous);
	}

	private sealed class Restore(Action restore) : IDisposable
	{
		public void Dispose() =>
			restore();
	}
}

/// <summary>
/// Tests that change <c>F.DefaultCulture</c>: xUnit runs them on their own, after the parallel tests, so no other test
/// sees the changed culture.
/// </summary>
[CollectionDefinition(nameof(DefaultCultureCollection), DisableParallelization = true)]
public sealed class DefaultCultureCollection;
