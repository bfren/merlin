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
public sealed partial record class Req
{
	private readonly HttpContext http;

	private readonly ReqShared shared;

	/// <summary>
	/// Gets a token that is cancelled when the client disconnects.
	/// </summary>
	public CancellationToken Cancellation =>
		http.RequestAborted;

	/// <summary>
	/// Gets the JSON options used by the JSON and form binders.
	/// </summary>
	/// <remarks>
	/// Every request to an <see cref="App"/> shares the same options, which are read-only: changing one throws an
	/// <see cref="System.InvalidOperationException"/>. To use different options, change a copy.
	/// </remarks>
	public JsonSerializerOptions JsonOptions =>
		shared.Json;

	/// <summary>
	/// Gets the logger for the application.
	/// </summary>
	public ILogger Logger =>
		shared.Logger;

	/// <summary>
	/// Gets the application's router, used to build URLs from route names.
	/// </summary>
	internal Router Router =>
		shared.Router;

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
	// a hook passes on a copy of the Req, because writing to HttpContext.User would change it under the hooks around
	// this one, and a public HttpContext would give handlers everything Req and the binders keep from them. It isn't an
	// IPrincipal, because the claim binders need claims (#104)
	public ClaimsPrincipal User
	{
		// read only when asked: with no user set, HttpContext.User creates and stores an empty one, which would cost
		// every request an allocation if the constructor read it
		get => field ?? http.User;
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
	public Req(HttpContext http, ILogger logger, Router router, RouteValuesDictionary values, JsonSerializerOptions json) :
		this(http, new(logger, router, json), values)
	{ }

	/// <summary>
	/// Create a request from the HTTP context, what every request in the app shares, and the captured route values.
	/// </summary>
	/// <param name="http">HTTP context for the current request.</param>
	/// <param name="shared">The application's logger, router and JSON options.</param>
	/// <param name="values">Route values captured by the router.</param>
	internal Req(HttpContext http, ReqShared shared, RouteValuesDictionary values) =>
		(this.http, this.shared, RouteValues) = (http, shared, values);
}
