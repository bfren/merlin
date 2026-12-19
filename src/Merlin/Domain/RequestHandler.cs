// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace Merlin.Domain;

/// <summary>
/// A matched route's handler: a synchronous <see cref="Handler"/> or an asynchronous <see cref="HandlerAsync"/>.
/// </summary>
// both are kept as they are, so that the adapter calls a synchronous handler without a Task or an await: wrapping its
// result in a completed task cost 128 B for every request
public readonly union RequestHandler(Handler, HandlerAsync);
