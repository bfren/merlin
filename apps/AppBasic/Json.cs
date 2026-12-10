// Merlin: Test Apps
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Text.Json.Serialization;

namespace AppBasic;

/// <summary>
/// Lists the types the app reads or writes as JSON, so their serialisers are generated at compile time.
/// </summary>
/// <remarks>
/// Passed to <c>new App(args, Json.Default)</c>. It only lists types: the options (camelCase names and the rest) come from the
/// app, so every JSON body and reply uses the same ones. A type that isn't listed fails when it is read or written.
/// </remarks>
[JsonSerializable(typeof(Greeting))]
internal sealed partial class Json : JsonSerializerContext;
