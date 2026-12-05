// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Wrap;

namespace Merlin.Extensions;

public static partial class ReqExtensions
{
	/// <summary>
	/// Get an optional typed route value captured when the route matched, e.g. <c>{id:int?}</c>.
	/// </summary>
	/// <remarks>
	/// A path that leaves an optional parameter out (<c>/posts</c> for <c>/posts/{id:int?}</c>) captures no value for it.
	/// </remarks>
	/// <typeparam name="T">Value type - must match the parameter's type in the route template.</typeparam>
	/// <param name="this">Request.</param>
	/// <param name="name">Parameter name in the route template (case is ignored).</param>
	/// <returns>
	/// Some value; None if no value was captured for <paramref name="name"/>; or a failure if the value is not a
	/// <typeparamref name="T"/> (meaning the handler and its route template disagree).
	/// </returns>
	public static Result<Maybe<T>> RouteOrNone<T>(this Req @this, string name) =>
		@this.RouteValues.TryGetValue(name, out var x) switch
		{
			true when x is T y =>
				M.Wrap(y),

			false =>
				default(Maybe<T>),

			_ =>
				RouteValueIsIncorrectType(name, typeof(T))
		};
}
