// Merlin: Test Apps
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace AppBasic;

/// <summary>
/// Makes greetings: a service for <see cref="Handlers.SayHello"/>, to show a handler made from a service.
/// </summary>
internal interface ISpeak
{
	/// <summary>
	/// Greet someone by name.
	/// </summary>
	/// <param name="name">Name to greet.</param>
	/// <returns>The greeting.</returns>
	public Task<string> SayHello(string name);
}

/// <summary>
/// Makes greetings in the form <c>Hello, {name}!</c>.
/// </summary>
/// <remarks>
/// Registered as a singleton with <c>app.Register&lt;ISpeak, Speak&gt;()</c>, so it can be resolved as either type.
/// </remarks>
internal sealed class Speak : ISpeak
{
	/// <inheritdoc/>
	public Task<string> SayHello(string name) =>
		Task.FromResult($"Hello, {name}!");
}
