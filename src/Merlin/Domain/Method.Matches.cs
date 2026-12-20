// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace Merlin.Domain;

public sealed partial record class Method
{
	/// <summary>
	/// Check whether a route mapped for this method answers a request with <paramref name="method"/>: the same method,
	/// or <see cref="Get"/> answering <see cref="Head"/>.
	/// </summary>
	/// <remarks>
	/// Not symmetric: <c>Method.Get.Matches(Method.Head)</c> is <see langword="true"/>, but
	/// <c>Method.Head.Matches(Method.Get)</c> is <see langword="false"/>. Methods are compared case-sensitively.
	/// </remarks>
	/// <param name="method">The request's method.</param>
	/// <returns><see langword="true"/> if this method answers <paramref name="method"/>, otherwise <see langword="false"/>.</returns>
	internal bool Matches(Method method) =>
		this == method || (method == Head && this == Get);
}
