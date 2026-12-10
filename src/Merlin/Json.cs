// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Text.Json.Serialization;
using Merlin.Replies;

namespace Merlin;

/// <summary>
/// Source-generated JSON metadata for Merlin's own types (AOT-safe) - added to every app's JSON options by <see cref="App"/>.
/// </summary>
/// <remarks>
/// Has no options of its own: Merlin's types fix their wire format with attributes, so they work with any options.
/// </remarks>
[JsonSerializable(typeof(Problem))]
[JsonSerializable(typeof(ProblemWithAdditional))]
internal partial class Json : JsonSerializerContext;
