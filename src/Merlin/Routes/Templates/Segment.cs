// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace Merlin.Routes.Templates;

/// <summary>
/// One part of a parsed route template: <see cref="Literal"/>, <see cref="Param"/> or <see cref="CatchAll"/>.
/// </summary>
internal closed record class Segment;
