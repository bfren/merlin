// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace Merlin.Routes.Templates;

/// <summary>
/// Matches fixed text, e.g. <c>posts</c> (case-insensitive).
/// </summary>
/// <param name="Value">Text to match.</param>
internal sealed record class Literal(string Value) : Segment;
