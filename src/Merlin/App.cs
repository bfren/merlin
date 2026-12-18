// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Merlin.Routes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace Merlin;

/// <summary>
/// A Merlin application: builds a Kestrel host, holds the <see cref="Routes.Router"/> and JSON options,
/// and dispatches each request to the handler of the route it matches.
/// </summary>
public sealed partial class App
{
	/// <summary>
	/// Gets the underlying ASP.NET Core builder - use it to configure hosting (ports, logging, services)
	/// before calling <see cref="StartAsync"/>.
	/// </summary>
	/// <remarks>
	/// Merlin sets some of the builder up itself, so don't change these, or Merlin may not work as documented:
	/// <list type="bullet">
	/// <item><description>Kestrel's <c>AddServerHeader</c> is turned off (in the constructor), so replies carry only <c>Server: Merlin</c>.</description></item>
	/// <item><description><see cref="StartAsync"/> turns on <c>ValidateScopes</c> and <c>ValidateOnBuild</c>, which keep endpoint classes singletons.</description></item>
	/// <item><description><see cref="StartAsync"/> calls <c>Build()</c>, so don't call it yourself; add middleware with <see cref="Use(Action{IApplicationBuilder})"/>.</description></item>
	/// </list>
	/// </remarks>
	public WebApplicationBuilder Builder { get; }

	/// <summary>
	/// Gets the route table - map every route before calling <see cref="StartAsync"/>.
	/// </summary>
	public Router Router { get; }

	/// <summary>
	/// Gets the JSON options passed to every request, combining the application's source-generated resolvers with Merlin's own.
	/// </summary>
	internal JsonSerializerOptions Json { get; }

	/// <summary>
	/// Gets the version of Merlin, including any prerelease part but not the commit, e.g. <c>1.0.0-beta.1</c>,
	/// or 0.0.0.0 if it can't be read.
	/// </summary>
	/// <remarks>
	/// Showing this publicly also tells people which known bugs a site may have.
	/// </remarks>
	public static string Version { get; } =
		typeof(App).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>() switch
		{
			{ } v =>
				v.InformationalVersion.Split('+')[0],

			_ =>
				"0.0.0.0"
		};

	/// <summary>
	/// Create a Merlin application.
	/// </summary>
	/// <param name="args">Command-line arguments, passed to the ASP.NET Core builder.</param>
	/// <param name="json">Source-generated JSON type resolvers (e.g. <c>AppJson.Default</c>) for every type the application reads or writes as JSON.</param>
	public App(string[] args, params IJsonTypeInfoResolver[] json)
	{
		Builder = WebApplication.CreateSlimBuilder(args);
		// replies set Server: Merlin; this stops Kestrel's own rejections (e.g. 400 with no Host) sending Server: Kestrel
		_ = Builder.WebHost.ConfigureKestrel(o => o.AddServerHeader = false);

		Json = new()
		{
			NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString,
			PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
			PropertyNameCaseInsensitive = true,
			TypeInfoResolver = JsonTypeInfoResolver.Combine([.. json, Merlin.Json.Default])
		};

		Router = new();
	}
}
