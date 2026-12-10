// Merlin: Test Apps
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace AppBasic;

/// <summary>
/// A greeting, written as JSON (<c>{"hello":"Ben"}</c>) by <c>POST /test/hello/{name}</c>.
/// </summary>
/// <remarks>
/// Listed in <see cref="Json"/>, as every type read or written as JSON must be.
/// </remarks>
/// <param name="Hello">Name of the person greeted.</param>
internal readonly record struct Greeting(string Hello);
