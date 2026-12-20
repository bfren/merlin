// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Domain;

namespace Merlin.Routes.Matching;

/// <summary>
/// The request matched a route.
/// </summary>
/// <param name="Handler">The route's handler, resolved when the router was locked: a <see cref="Domain.Handler"/> or a <see cref="HandlerAsync"/>.</param>
/// <param name="Values">Typed values captured from the path, keyed by parameter name.</param>
internal sealed record class Matched(RequestHandler Handler, RouteValuesDictionary Values) : RouteMatch;
