// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Text.Json;
using Merlin.Routes;
using Microsoft.Extensions.Logging;

namespace Merlin;

// one reference in place of three saves 16 B per request (#48)
/// <summary>
/// What is the same for every request an app handles, so each <see cref="Req"/> holds one reference to it and not three.
/// </summary>
/// <param name="Logger">Logger for the application.</param>
/// <param name="Router">The application's router, used to build URLs from route names.</param>
/// <param name="Json">JSON options used by binders.</param>
internal sealed record class ReqShared(ILogger Logger, Router Router, JsonSerializerOptions Json);
