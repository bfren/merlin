// Merlin: Test Apps
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace AppBasic;

/// <summary>
/// Gives the time to <see cref="Hooks.Timing"/>, to show a hook made from a service.
/// </summary>
/// <remarks>
/// Registered as a singleton with <c>app.Register&lt;Clock&gt;()</c>: a hook factory can only resolve singletons, because the
/// hook it makes keeps the service for as long as the app runs.
/// </remarks>
internal sealed class Clock
{
	/// <summary>
	/// Gets the system's time provider.
	/// </summary>
	public TimeProvider Time { get; } =
		TimeProvider.System;
}
