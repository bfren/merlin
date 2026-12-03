// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace Merlin.Domain;

/// <summary>
/// A matched route's handler: a synchronous <see cref="Handler"/> or an asynchronous <see cref="HandlerAsync"/>.
/// </summary>
public readonly union RequestHandler(Handler, HandlerAsync);
