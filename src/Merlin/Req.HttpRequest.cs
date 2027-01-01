// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.IO.Pipelines;
using System.Threading.Tasks;
using Merlin.Domain;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Merlin;

// binders get only the parts of the request they need, never the HttpRequest itself: its HttpContext property leads back
// to HttpContext.User, which would miss a user set by a hook (#104). This way the compiler stops anything in Merlin
// doing that, where an analyser that banned it would change files shared with Wrap
public sealed partial record class Req
{
	/// <inheritdoc cref="HttpRequest.BodyReader"/>
	internal PipeReader BodyReader =>
		http.Request.BodyReader;

	/// <inheritdoc cref="HttpRequest.Cookies"/>
	internal IRequestCookieCollection Cookies =>
		http.Request.Cookies;

	/// <inheritdoc cref="HttpRequest.HasFormContentType"/>
	internal bool HasFormContentType =>
		http.Request.HasFormContentType;

	/// <inheritdoc cref="HttpRequest.Headers"/>
	internal IHeaderDictionary Headers =>
		http.Request.Headers;

	/// <summary>
	/// Gets the HTTP method.
	/// </summary>
	public Method Method =>
		Method.Wrap(http.Request.Method);

	/// <summary>
	/// Gets the request path ("/" if empty), with one slash in place of any repeated ones.
	/// </summary>
	public string Path =>
		http.Request.Path.Value ?? "/";

	/// <inheritdoc cref="HttpRequest.Query"/>
	public IQueryCollection Query =>
		http.Request.Query;

	/// <inheritdoc cref="HttpRequestJsonExtensions.HasJsonContentType(HttpRequest)"/>
	internal bool HasJsonContentType() =>
		http.Request.HasJsonContentType();

	/// <summary>
	/// Ask ASP.NET Core's <see cref="ICsrfProtection"/> whether to allow the request.
	/// </summary>
	/// <returns><see langword="false"/> if another site made a browser send the request and it could change something.</returns>
	// here, not in the hook, because the check needs the whole HttpContext (#104)
	internal async ValueTask<bool> IsCsrfSafeAsync() =>
		(await http.RequestServices.GetRequiredService<ICsrfProtection>().ValidateAsync(http)).IsAllowed;

	/// <inheritdoc cref="HttpRequest.ReadFormAsync(System.Threading.CancellationToken)"/>
	internal Task<IFormCollection> ReadFormAsync() =>
		http.Request.ReadFormAsync(Cancellation);
}
