// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace Merlin.Routes.Matching;

/// <summary>
/// The result of matching a request against the routes: <see cref="Matched"/>,
/// <see cref="MethodNotAllowed"/> or <see cref="NotFound"/>.
/// </summary>
internal closed record class RouteMatch;
