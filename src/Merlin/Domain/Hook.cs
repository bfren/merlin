// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace Merlin.Domain;

/// <summary>
///
/// </summary>
/// <param name="next"></param>
/// <returns></returns>
public delegate HandlerAsync Hook(HandlerAsync next);
