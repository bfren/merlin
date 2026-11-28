// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Text.Json;
using Merlin.Domain;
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
		return new(http, null!, routeValues ?? RouteValuesDictionary.Empty, new JsonSerializerOptions());
	}

	/// <summary>
	/// Build a request with a body, its content type (null for none) and JSON options
	/// (by default the same as <c>App.Json</c>, resolving types from <see cref="BinderJson"/>).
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
			RouteValuesDictionary.Empty,
			options ?? new JsonSerializerOptions
			{
				NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString,
				PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
				PropertyNameCaseInsensitive = true,
				TypeInfoResolver = BinderJson.Default
			}
		);
	}

	/// <summary>
	/// The context a binder's failure should have.
	/// </summary>
	public static string? ContextOf(string function) =>
		R.Fail(string.Empty).WithContext(nameof(ReqExtensions), function).Context;
}
