// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;
using Merlin.Domain;
using Wrap;

namespace Merlin.Replies;

/// <summary>
/// The standard members of an RFC 9457 problem, for an HTTP error reply written as <c>application/problem+json</c>.
/// </summary>
/// <remarks>
/// <para>
/// Member names and null handling are fixed by attributes, so the RFC 9457 format is the same whatever JSON options are used.
/// Extension members (RFC 9457 section 3.2), e.g. a trace id, are not part of a problem: pass them to
/// <see cref="Reply.Problem(Problem, IReadOnlyDictionary{string, JsonElement})"/>, or use a <see cref="ProblemWithAdditional"/>.
/// </para>
/// <para>
/// Not sealed only so <see cref="ProblemWithAdditional"/> can add extension members. To read problem JSON and keep its
/// extension members, use <see cref="Read(string)"/>.
/// </para>
/// </remarks>
public partial record class Problem
{
	/// <summary>
	/// Read problem JSON, keeping any extension members.
	/// </summary>
	/// <remarks>
	/// Standard member names are matched as written (<c>title</c>, not <c>Title</c>). The result is a
	/// <see cref="ProblemWithAdditional"/> when the JSON has extension members, so a reply made from it writes them back.
	/// </remarks>
	/// <param name="json">Problem JSON.</param>
	/// <returns>The problem: a <see cref="ProblemWithAdditional"/> if the JSON has extension members, otherwise a
	/// <see cref="Problem"/> - or an <c>Invalid</c> failure if <paramref name="json"/> is the JSON <c>null</c> or not valid
	/// problem JSON (e.g. <c>status</c> is missing).</returns>
	/// <exception cref="System.ArgumentNullException"><paramref name="json"/> is <see langword="null"/>.</exception>
	public static Result<Problem> Read(string json)
	{
		try
		{
			// a problem with extension members is returned as it is, so a reply made from it writes them back
			return JsonSerializer.Deserialize(json, Json.Default.ProblemWithAdditional) switch
			{
				{ Additional.Count: > 0 } problem =>
					problem,

				{ } problem =>
					new Problem(problem),

				_ =>
					ProblemJsonIsNull()
			};
		}
		catch (JsonException ex)
		{
			return ProblemJsonIsNotValid(ex.Path ?? "$");
		}
	}

	[Failure("Problem JSON cannot be null.", Kind = HttpKind.BadRequestName)]
	private static partial Failure ProblemJsonIsNull();

	[Failure("Problem JSON is not valid at {Path}.", Kind = HttpKind.BadRequestName)]
	private static partial Failure ProblemJsonIsNotValid(string path);

	/// <summary>
	/// Names of the standard members, which extension members may not use (compared ignoring case).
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
}
