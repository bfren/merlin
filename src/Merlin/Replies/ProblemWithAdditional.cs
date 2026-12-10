// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Merlin.Replies;

/// <summary>
/// A <see cref="Problem"/> with extension members (RFC 9457 section 3.2), e.g. a trace id - <see cref="Problem.Read(string)"/>
/// returns one for problem JSON that has extension members.
/// </summary>
/// <remarks>
/// <para>
/// To add extension members to a reply, pass them to
/// <see cref="Reply.Problem(Problem, IReadOnlyDictionary{string, JsonElement})"/>; a reply made from one of these keeps its
/// extension members, so a problem read from JSON writes back unchanged.
/// </para>
/// <para>
/// <see cref="JsonExtensionDataAttribute"/> leaves this type without a source-generated fast path, so writing one allocates.
/// That is why extension members are kept apart from <see cref="Problem"/>: a problem without them is written through the fast
/// path, without allocating.
/// </para>
/// </remarks>
public sealed record class ProblemWithAdditional : Problem
{
	/// <summary>
	/// Create an empty problem, for the JSON serialiser and object initialisers.
	/// </summary>
	public ProblemWithAdditional() { }

	/// <summary>
	/// Copy the standard members of <paramref name="problem"/> and add <paramref name="additional"/>.
	/// </summary>
	/// <param name="problem">Problem to copy.</param>
	/// <param name="additional">Extension members, already checked by
	/// <see cref="Reply.Problem(Problem, IReadOnlyDictionary{string, JsonElement})"/>.</param>
	[SetsRequiredMembers]
	internal ProblemWithAdditional(Problem problem, IReadOnlyDictionary<string, JsonElement> additional) :
		base(problem) =>
		Additional = additional;

	/// <summary>
	/// Gets the extension members, written after the standard members: each key as it is, whatever naming or dictionary key
	/// policy is used, and each value as the JSON it holds.
	/// </summary>
	/// <remarks>
	/// When problem JSON is read, members that aren't standard are added here. Empty by default, using one shared instance.
	/// </remarks>
	[JsonExtensionData]
	public IReadOnlyDictionary<string, JsonElement> Additional { get; init; } =
		ImmutableDictionary<string, JsonElement>.Empty;

	/// <summary>
	/// Compare this problem with another, by value: extension members are equal when they have the same keys and their values
	/// are the same JSON, in any order.
	/// </summary>
	/// <param name="other">Problem to compare with.</param>
	/// <returns><see langword="true"/> if every member is equal.</returns>
	public bool Equals(ProblemWithAdditional? other) =>
		other is not null
		&& base.Equals(other)
		&& Additional.Count == other.Additional.Count
		&& Additional.All(x => other.Additional.TryGetValue(x.Key, out var v) && JsonElement.DeepEquals(x.Value, v));

	/// <summary>
	/// Return a hash code from the standard members and the number of extension members, so it agrees with
	/// <see cref="Equals(ProblemWithAdditional?)"/>.
	/// </summary>
	/// <returns>A hash code.</returns>
	public override int GetHashCode() =>
		HashCode.Combine(base.GetHashCode(), Additional.Count);
}
