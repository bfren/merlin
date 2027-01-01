// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using Merlin.Domain;
using Wrap;

namespace Merlin;

public static partial class ReqExtensions
{
	/// <summary>
	/// Build the URL of a named route in the app, e.g. <c>/posts/42</c> from the name <c>post</c> and <c>("id", 42)</c>.
	/// </summary>
	/// <remarks>
	/// See <see cref="Routes.Router.Url(string, ReadOnlySpan{ValueTuple{string, object}})"/> for how values are formatted and checked,
	/// and which are added to the query string.
	/// </remarks>
	/// <param name="this">Request.</param>
	/// <param name="name">Route name given when the route was mapped - case-sensitive, ignoring whitespace around it.</param>
	/// <param name="values">Values for the route's parameters (names are matched ignoring case), and for the query string.</param>
	/// <returns>
	/// The URL, starting with <c>/</c>; or a failure if <paramref name="name"/> is <see langword="null"/>, empty or not mapped,
	/// a required parameter or catch-all has no value, or a value is empty, contains <c>/</c> (except for a catch-all),
	/// is <c>.</c> or <c>..</c> (or a catch-all has one as a segment) or does not parse as its parameter's type.
	/// </returns>
	public static Result<string> Url(this Req @this, string name, params ReadOnlySpan<(string key, object? val)> values) =>
		@this.Router.Url(name, values);

	/// <summary>
	/// Build the URL of a named route in the app from route values, e.g. <see cref="Req.RouteValues"/> to link to the current route.
	/// </summary>
	/// <remarks>
	/// Values that don't fill a parameter are added to the query string, in the order they were captured or added.
	/// </remarks>
	/// <param name="this">Request.</param>
	/// <param name="name">Route name given when the route was mapped - case-sensitive, ignoring whitespace around it.</param>
	/// <param name="values">Values for the route's parameters, and for the query string.</param>
	/// <returns>
	/// The URL, starting with <c>/</c>; or a failure if <paramref name="name"/> is <see langword="null"/>, empty or not mapped,
	/// a required parameter or catch-all has no value, or a value is empty, contains <c>/</c> (except for a catch-all),
	/// is <c>.</c> or <c>..</c> (or a catch-all has one as a segment) or does not parse as its parameter's type.
	/// </returns>
	public static Result<string> Url(this Req @this, string name, RouteValuesDictionary values) =>
		@this.Router.Url(name, values);
}
