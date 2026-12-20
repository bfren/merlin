// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace Merlin.Routes.Matching;

/// <summary>
/// No route matches the path.
/// </summary>
internal sealed record class NotFound : RouteMatch;
