// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Merlin.Replies;

/// <summary>
/// Problem details for an HTTP error reply, as defined by RFC 9457 and written as <c>application/problem+json</c>.
/// </summary>
/// <remarks>
/// Member names and null handling are fixed by attributes, and extension members are already JSON, so the RFC 9457 format
/// is the same whatever JSON options are used.
/// </remarks>
public sealed record class Problem
{
	/// <summary>
	/// Names of the standard members, which <see cref="Additional"/> may not use as keys (compared ignoring case).
	/// </summary>
	internal static readonly string[] StandardMembers =
		[
			nameof(Title),
			nameof(Status),
			nameof(Type),
			nameof(Detail),
			nameof(Instance)
		];

	/// <summary>
	/// Gets a short, human-readable summary of the problem type, e.g. <c>Not Found</c>.
	/// </summary>
	[JsonPropertyName("title")]
	public required string Title { get; init; }

	/// <summary>
	/// Gets the HTTP status code for this occurrence of the problem.
	/// </summary>
	[JsonPropertyName("status")]
	public required int Status { get; init; }

	/// <summary>
	/// Gets the optional URI reference identifying the problem type - when left out, the type is <c>about:blank</c>.
	/// </summary>
	[JsonPropertyName("type")]
	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	public string? Type { get; init; } =
		null;

	/// <summary>
	/// Gets an optional human-readable explanation of this occurrence of the problem - never include internal details.
	/// </summary>
	[JsonPropertyName("detail")]
	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	public string? Detail { get; init; } =
		null;

	/// <summary>
	/// Gets an optional URI reference identifying this occurrence of the problem.
	/// </summary>
	[JsonPropertyName("instance")]
	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	public string? Instance { get; init; } =
		null;

	/// <summary>
	/// Gets extension members (RFC 9457 section 3.2), e.g. a trace id, written after the standard members.
	/// </summary>
	/// <remarks>
	/// Each key is written as the member name as it is, whatever naming or dictionary key policy is used, and each value as
	/// the JSON it holds. A key may not be the name of a standard member, ignoring case, and a value may not be
	/// <see langword="default"/>: <see cref="Reply.Problem(Problem)"/> returns a failure for either, and treats
	/// <see langword="null"/> as empty. When problem JSON is read, members that aren't standard are added here. Empty by
	/// default, using one shared instance, so a problem with no extension members allocates nothing for them.
	/// </remarks>
	[JsonExtensionData]
	public IReadOnlyDictionary<string, JsonElement> Additional { get; init; } =
		ImmutableDictionary<string, JsonElement>.Empty;

	/// <summary>
	/// Compare this problem with another, by value: extension members are equal when they have the same keys and their
	/// values are the same JSON, in any order.
	/// </summary>
	/// <param name="other">Problem to compare with.</param>
	/// <returns><see langword="true"/> if every member is equal.</returns>
	public bool Equals(Problem? other) =>
		other is not null
		&& Title == other.Title
		&& Status == other.Status
		&& Type == other.Type
		&& Detail == other.Detail
		&& Instance == other.Instance
		&& Additional.Count == other.Additional.Count
		&& Additional.All(x => other.Additional.TryGetValue(x.Key, out var v) && JsonElement.DeepEquals(x.Value, v));

	/// <summary>
	/// Return a hash code from the standard members and the number of extension members, so it agrees with
	/// <see cref="Equals(Problem?)"/>.
	/// </summary>
	/// <returns>A hash code.</returns>
	public override int GetHashCode() =>
		HashCode.Combine(Title, Status, Type, Detail, Instance, Additional.Count);
}
