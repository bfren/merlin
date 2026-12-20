// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Wrap;

namespace Merlin.Domain;

public static partial class HookExtensions
{
	extension(Hook)
	{
		/// <summary>
		/// Make a hook that refuses a request another site made a browser send, unless it only reads (cross-site request
		/// forgery, or CSRF).
		/// </summary>
		/// <remarks>
		/// <para>
		/// Use it if the browser signs the user in by itself, with a cookie or through a proxy: without it, another site can
		/// make changes as that user. A refused request gets a <see cref="HttpKind.Forbidden"/> failure (403), and the inner
		/// hooks and the handler don't run. To show browsers a page instead, use this after <c>ErrorPages</c>.
		/// </para>
		/// <para>
		/// The check is ASP.NET Core's <see cref="Microsoft.AspNetCore.Antiforgery.ICsrfProtection"/>, which reads the
		/// <c>Sec-Fetch-Site</c> header, or <c>Origin</c> from older browsers, so pages and forms need no token. GET, HEAD,
		/// OPTIONS and TRACE are always allowed, so their handlers must not change anything. So is a request with neither
		/// header, such as one from <c>curl</c>, and one from an origin that the app's default CORS policy allows with
		/// credentials. A subdomain counts as another site.
		/// </para>
		/// </remarks>
		/// <returns>A hook that refuses requests from other sites.</returns>
		public static Hook Csrf() =>
			next => async req =>
				await req.IsCsrfSafeAsync() ? await next(req) : CrossSiteRequest();
	}

	[Failure("Requests from other sites are not allowed.", Kind = HttpKind.ForbiddenName)]
	private static partial Failure CrossSiteRequest();
}
