// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Text.Json;
using Merlin.Domain;
using Merlin.Routes;
using Microsoft.AspNetCore.Http;
using Wrap;

namespace Merlin.Extensions.ReqExtensions_Tests;

internal static class Helpers
{
	/// <summary>
	/// Build a request with the given route values and query string (e.g. <c>?a=1</c>).
	/// </summary>
	public static Req NewReq(RouteValuesDictionary? routeValues = null, string query = "")
	{
		var http = new DefaultHttpContext();
		http.Request.QueryString = new(query);
		return new(http, null!, new Router(), routeValues ?? RouteValuesDictionary.Empty, new JsonSerializerOptions());
	}

	/// <summary>
	/// The options a real app has when it is given <see cref="BinderJson"/>.
	/// </summary>
	public static JsonSerializerOptions AppJson { get; } =
		new App([], BinderJson.Default).Json;

	/// <summary>
	/// Build a request with a body, its content type (null for none) and JSON options
	/// (by default <see cref="AppJson"/>).
	/// </summary>
	public static Req NewReq(string? contentType, string body, JsonSerializerOptions? options = null, bool cancelled = false)
	{
		var http = new DefaultHttpContext { RequestAborted = new CancellationToken(cancelled) };
		http.Request.ContentType = contentType;
		var bytes = System.Text.Encoding.UTF8.GetBytes(body);
		http.Request.Body = new MemoryStream(bytes);
		http.Request.ContentLength = bytes.Length;
		return new(
			http,
			null!,
			new Router(),
			RouteValuesDictionary.Empty,
			options ?? AppJson
		);
	}

	/// <summary>
	/// The context a binder's failure should have.
	/// </summary>
	public static string? ContextOf(string function) =>
		R.Fail(string.Empty).WithContext(nameof(ReqExtensions), function).Context;
}
