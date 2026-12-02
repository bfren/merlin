// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace Merlin.Domain;

/// <summary>
/// A route's handler: a synchronous <see cref="Handler"/> or an asynchronous <see cref="HandlerAsync"/>.
/// Until the router is locked it can also be a <see cref="HandlerFactory"/>, which an endpoint class route uses
/// to resolve its class at startup; after that it is always one of the two handlers.
/// </summary>
public readonly union RequestHandler(Handler, HandlerAsync, HandlerFactory);
