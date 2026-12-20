// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace Merlin.Routes.Templates;

/// <summary>
/// Matches the rest of the path, e.g. <c>{path:*}</c> - must be the last segment.
/// </summary>
/// <param name="Name">Parameter name.</param>
internal sealed record class CatchAll(string Name) : Segment;
