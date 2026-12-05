// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Merlin.Replies;

/// <summary>
/// Problem details for an HTTP error reply, as defined by RFC 9457 and written as <c>application/problem+json</c>.
/// </summary>
/// <remarks>
/// Member names and null handling are fixed by attributes, so the RFC 9457 format is the same whatever JSON options are used.
/// </remarks>
public sealed record class Problem
{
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

	[JsonExtensionData]
	public Dictionary<string, object> Additional { get; init; } =
		[];
}
