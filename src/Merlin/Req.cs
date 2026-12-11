// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Security.Claims;
using System.Text.Json;
using System.Threading;
using Merlin.Domain;
using Merlin.Routes;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Merlin;

/// <summary>
/// What a handler can see of the current request: the route values captured by the router,
/// the query string, the user, and the JSON options binders use.
/// </summary>
public sealed record class Req
{
	/// <summary>
	/// Gets a token that is cancelled when the client disconnects.
	/// </summary>
	public CancellationToken Cancellation =>
		Http.RequestAborted;

	internal HttpContext Http =>
		field;

	/// <summary>
	/// Gets the JSON options used by the JSON and form binders.
	/// </summary>
	public JsonSerializerOptions JsonOptions { get; }

	/// <summary>
	/// Gets the logger for the application.
	/// </summary>
	public ILogger Logger { get; }

	/// <summary>
	/// Gets the HTTP method.
	/// </summary>
	public Method Method =>
		Method.Wrap(Http.Request.Method);

	/// <summary>
	/// Gets the request path ("/" if empty).
	/// </summary>
	public string Path =>
		Http.Request.Path.Value ?? "/";

	/// <summary>
	/// Gets the query string values.
	/// </summary>
	public IQueryCollection Query =>
		Http.Request.Query;

	/// <summary>
	/// Gets the application's router, used to build URLs from route names.
	/// </summary>
	internal Router Router =>
		field;

	/// <summary>
	/// Gets the typed values captured from the path when the route matched, keyed by parameter name.
	/// </summary>
	public RouteValuesDictionary RouteValues { get; }

	/// <summary>
	/// Gets the user making the request: <see cref="HttpContext.User"/> unless a hook has passed on
	/// <c>req with { User = … }</c>.
	/// </summary>
	/// <remarks>
	/// A user set with <see langword="with"/> is held by the new <see cref="Req"/> only, not written to the
	/// <see cref="HttpContext"/>, so read the user from here.
	/// </remarks>
	public ClaimsPrincipal User
	{
		get => field ?? Http.User;
		init;
	}

	/// <summary>
	/// Create a request from the HTTP context, a logger, the router, the captured route values and the JSON options.
	/// </summary>
	/// <param name="http">HTTP context for the current request.</param>
	/// <param name="logger">Logger for the application.</param>
	/// <param name="router">The application's router, used to build URLs from route names.</param>
	/// <param name="values">Route values captured by the router.</param>
	/// <param name="json">JSON options used by binders.</param>
	public Req(HttpContext http, ILogger logger, Router router, RouteValuesDictionary values, JsonSerializerOptions json) =>
		(Http, JsonOptions, Logger, Router, RouteValues) = (http, json, logger, router, values);
}
