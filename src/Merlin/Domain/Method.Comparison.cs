// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace Merlin.Domain;

public sealed partial record class Method
{
	/// <summary>
	/// Compare method names ordinally, e.g. to sort the methods in an <c>Allow</c> header.
	/// </summary>
	/// <param name="other">Method to compare with.</param>
	/// <returns>Less than zero if this sorts before <paramref name="other"/>, zero if they are the same, greater than zero if it sorts after.</returns>
	public int CompareTo(Method? other) =>
		string.CompareOrdinal(Value, other?.Value);

	/// <summary>
	/// Check whether <paramref name="left"/> sorts before <paramref name="right"/>.
	/// </summary>
	/// <param name="left">Left method.</param>
	/// <param name="right">Right method.</param>
	/// <returns>True if <paramref name="left"/> sorts before <paramref name="right"/>.</returns>
	public static bool operator <(Method left, Method right) =>
		left is null ? right is not null : left.CompareTo(right) < 0;

	/// <summary>
	/// Check whether <paramref name="left"/> sorts before or the same as <paramref name="right"/>.
	/// </summary>
	/// <param name="left">Left method.</param>
	/// <param name="right">Right method.</param>
	/// <returns>True if <paramref name="left"/> sorts before or the same as <paramref name="right"/>.</returns>
	public static bool operator <=(Method left, Method right) =>
		left is null || left.CompareTo(right) <= 0;

	/// <summary>
	/// Check whether <paramref name="left"/> sorts after <paramref name="right"/>.
	/// </summary>
	/// <param name="left">Left method.</param>
	/// <param name="right">Right method.</param>
	/// <returns>True if <paramref name="left"/> sorts after <paramref name="right"/>.</returns>
	public static bool operator >(Method left, Method right) =>
		left is not null && left.CompareTo(right) > 0;

	/// <summary>
	/// Check whether <paramref name="left"/> sorts after or the same as <paramref name="right"/>.
	/// </summary>
	/// <param name="left">Left method.</param>
	/// <param name="right">Right method.</param>
	/// <returns>True if <paramref name="left"/> sorts after or the same as <paramref name="right"/>.</returns>
	public static bool operator >=(Method left, Method right) =>
		left is null ? right is null : left.CompareTo(right) >= 0;
}
