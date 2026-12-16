// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Domain;
using Merlin.Replies;
using Wrap.Extensions;

namespace Merlin.Extensions;

public static partial class HookExtensions
{
	extension(Hook)
	{
		/// <summary>
		/// Make a hook that sets the reply's <c>Cache-Control</c> header, e.g. to <c>public, max-age=3600</c>.
		/// </summary>
		/// <remarks>
		/// It replaces any <c>Cache-Control</c> header the reply already has. An error reply (status 400 or above) is left as
		/// it is, so that a brief error isn't cached, and a failure or exception is passed on without the header. This only
		/// tells clients and proxies what they may cache: Merlin stores nothing itself.
		/// </remarks>
		/// <param name="value">Value of the header, sent as it is.</param>
		/// <returns>A hook that sets the header on the reply.</returns>
		public static Hook CacheControl(string value) =>
			next => req =>
				next(req).MapAsync(r => r.Status.Value < 400 ? SetCacheControl(r, value) : r);

		/// <summary>
		/// Make a hook that sets the reply's <c>Cache-Control</c> header to <c>no-store</c>, so clients and proxies don't keep it.
		/// </summary>
		/// <remarks>
		/// It replaces any <c>Cache-Control</c> header the reply already has. A failure or exception is passed on without the
		/// header.
		/// </remarks>
		/// <returns>A hook that sets the header on the reply.</returns>
		public static Hook NoStore() =>
			next => req =>
				next(req).MapAsync(r => SetCacheControl(r, "no-store"));

		/// <summary>
		/// Set a reply's <c>Cache-Control</c> header, replacing any it already has.
		/// </summary>
		/// <param name="reply">Reply.</param>
		/// <param name="value">Value of the header.</param>
		/// <returns>The reply with the header.</returns>
		private static Reply SetCacheControl(Reply reply, string value) =>
			reply with { Headers = reply.Headers.SetItem("Cache-Control", value) };
	}
}
