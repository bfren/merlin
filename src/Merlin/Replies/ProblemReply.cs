// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;

namespace Merlin.Replies;

/// <summary>
/// A reply that writes an RFC 9457 problem as <c>application/problem+json</c> - create one with
/// <see cref="Reply.Problem(Problem, IReadOnlyDictionary{string, JsonElement}?)"/>, which checks the extension members and sets
/// the status.
/// </summary>
/// <param name="Content">Problem to write.</param>
/// <param name="Additional">Extension members (RFC 9457 section 3.2), written after the standard members: each key as it is,
/// whatever naming or dictionary key policy is used, and each value as the JSON it holds.</param>
public sealed record class ProblemReply(Problem Content, IReadOnlyDictionary<string, JsonElement> Additional) :
	Reply("application/problem+json")
{
	/// <summary>
	/// Create a reply that writes <paramref name="content"/> with no extension members.
	/// </summary>
	/// <param name="content">Problem to write.</param>
	public ProblemReply(Problem content) :
		this(content, ImmutableDictionary<string, JsonElement>.Empty)
	{ }

	/// <inheritdoc/>
	/// <remarks>
	/// With no extension members the problem is written through the source-generated fast path, which allocates nothing.
	/// With some it is written as a <see cref="ProblemWithAdditional"/>, which allocates.
	/// </remarks>
	protected override Task WriteBodyAsync(HttpResponse response, JsonSerializerOptions json, CancellationToken cancellationToken) =>
		Additional switch
		{
			{ Count: > 0 } =>
				JsonSerializer.SerializeAsync(response.BodyWriter, new(Content, Additional), json.GetTypeInfo<ProblemWithAdditional>(), cancellationToken),

			// none
			_ =>
				JsonSerializer.SerializeAsync(response.BodyWriter, Content, json.GetTypeInfo<Problem>(), cancellationToken)
		};
}
