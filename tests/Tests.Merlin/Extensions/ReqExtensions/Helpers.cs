// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Security.Claims;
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
	/// Build a request with the given headers, in order; a repeated name adds another value, as a repeated header
	/// line does. Cookies are sent as a <c>Cookie</c> header (e.g. <c>("Cookie", "a=1; b=2")</c>).
	/// </summary>
	public static Req NewReqWithHeaders(params (string Name, string Value)[] headers)
	{
		var http = new DefaultHttpContext();
		foreach (var (name, value) in headers)
		{
			// Append drops an empty value, but Kestrel keeps an empty header line as ""
			http.Request.Headers[name] = new([.. http.Request.Headers[name], value]);
		}

		return new(http, null!, new Router(), RouteValuesDictionary.Empty, new JsonSerializerOptions());
	}

	/// <summary>
	/// Build a request whose context's user has one authenticated identity holding <paramref name="claims"/>, in order.
	/// </summary>
	public static Req NewReqWithClaims(params Claim[] claims)
	{
		var http = new DefaultHttpContext { User = new(new ClaimsIdentity(claims, "Test")) };
		return new(http, null!, new Router(), RouteValuesDictionary.Empty, new JsonSerializerOptions());
	}

	/// <summary>
	/// The options a real app has when it is given <see cref="BinderJson"/>.
	/// </summary>
	public static JsonSerializerOptions AppJson { get; } =
		new App([], BinderJson.Default).Json;

	/// <summary>
	/// Build a request with a body, its content type (null for none) and JSON options
	/// (by default <see cref="AppJson"/>). A chunked request has no <c>Content-Length</c>.
	/// </summary>
	public static Req NewReq(string? contentType, string body, JsonSerializerOptions? options = null, bool cancelled = false, bool chunked = false)
	{
		var http = new DefaultHttpContext { RequestAborted = new CancellationToken(cancelled) };
		http.Request.ContentType = contentType;
		var bytes = System.Text.Encoding.UTF8.GetBytes(body);
		http.Request.Body = new MemoryStream(bytes);
		http.Request.ContentLength = chunked ? null : bytes.Length;
		return new(
			http,
			null!,
			new Router(),
			RouteValuesDictionary.Empty,
			options ?? AppJson
		);
	}

	/// <summary>
	/// Build a request whose body throws <paramref name="exception"/> when it is read, as Kestrel's body does
	/// past <c>MaxRequestBodySize</c> or for a malformed chunked body.
	/// </summary>
	public static Req NewReq(string contentType, Exception exception)
	{
		var http = new DefaultHttpContext();
		http.Request.ContentType = contentType;
		http.Request.Body = new ThrowingStream(exception);
		return new(http, null!, new Router(), RouteValuesDictionary.Empty, AppJson);
	}

	/// <summary>
	/// A request body that throws on every read.
	/// </summary>
	private sealed class ThrowingStream(Exception exception) : Stream
	{
		public override bool CanRead => true;
		public override bool CanSeek => false;
		public override bool CanWrite => false;
		public override long Length => throw new NotSupportedException();
		public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

		public override void Flush() { }
		public override int Read(byte[] buffer, int offset, int count) => throw exception;
		public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) => throw exception;
		public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) => throw exception;
		public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
		public override void SetLength(long value) => throw new NotSupportedException();
		public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
	}

	/// <summary>
	/// The context a binder's failure should have.
	/// </summary>
	public static string? ContextOf(string function) =>
		R.Fail(string.Empty).WithContext(nameof(ReqExtensions), function).Context;
}
