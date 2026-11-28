// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Globalization;

namespace Merlin;

internal static class TestCulture
{
	/// <summary>
	/// Set the current culture until the returned value is disposed, so a test can show that
	/// <c>F.DefaultCulture</c> is used rather than the server's culture.
	/// </summary>
	public static IDisposable SetCurrent(string name)
	{
		var previous = CultureInfo.CurrentCulture;
		CultureInfo.CurrentCulture = new(name);
		return new Restore(previous);
	}

	private sealed class Restore(CultureInfo previous) : IDisposable
	{
		public void Dispose() =>
			CultureInfo.CurrentCulture = previous;
	}
}
