// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace Merlin.Routes.Templates;

/// <summary>
/// Matches an optional path segment that can be parsed as its type, e.g. <c>{id:int?}</c>.
/// </summary>
/// <param name="Name">Parameter name.</param>
/// <param name="Type">Parameter type.</param>
internal sealed record class OptionalParam(string Name, ParamType Type) : Segment;
