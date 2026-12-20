// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.IO.Pipelines;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Wrap;

namespace Merlin.Replies;

/// <summary>
/// A reply that writes an RFC 9457 problem as <c>application/problem+json</c> - create one with
/// <see cref="Reply.Problem(Problem, IReadOnlyDictionary{string, JsonElement})"/>, which checks the extension members.
/// </summary>
public sealed record class ProblemReply : Reply
{
	/// <summary>
	/// Gets the problem to write.
	/// </summary>
	public Problem Content { get; }

	/// <summary>
	/// Gets the extension members (RFC 9457 section 3.2), written after the standard members: each key as it is,
	/// whatever naming or dictionary key policy is used, and each value as the JSON it holds.
	/// </summary>
	public IReadOnlyDictionary<string, JsonElement> Additional { get; }

	/// <summary>
	/// Create a reply that writes <paramref name="content"/> and <paramref name="additional"/>, with the problem's
	/// status - internal, so every problem reply goes through the checks in <c>Reply.Problem</c>.
	/// </summary>
	/// <param name="content">Problem to write.</param>
	/// <param name="additional">Extension members, already checked.</param>
	internal ProblemReply(Problem content, IReadOnlyDictionary<string, JsonElement> additional) :
		base("application/problem+json")
	{
		Content = content;
		Additional = additional;
		Status = Domain.Status.Wrap(content.Status);
	}

	/// <summary>
	/// Create a reply that writes <paramref name="content"/> with no extension members.
	/// </summary>
	/// <param name="content">Problem to write.</param>
	internal ProblemReply(Problem content) :
		this(content, ImmutableDictionary<string, JsonElement>.Empty)
	{ }

	/// <inheritdoc/>
	/// <remarks>
	/// With no extension members the problem is written through the source-generated fast path, with a JSON writer its
	/// thread has used before, which allocates nothing. With some it is written as a <see cref="ProblemWithAdditional"/>,
	/// which allocates.
	/// </remarks>
	protected override Task WriteBodyAsync(HttpResponse response, JsonSerializerOptions json, CancellationToken cancellationToken) =>
		Additional switch
		{
			{ Count: > 0 } =>
				Write(response.BodyWriter, new ProblemWithAdditional(Content, Additional), json.GetTypeInfo<ProblemWithAdditional>(), cancellationToken),

			// none
			_ =>
				Write(response.BodyWriter, Content, json.GetTypeInfo<Problem>(), cancellationToken)
		};

	/// <summary>
	/// The JSON writer this thread used for its last problem, and the options it was made with - <c>None</c> before the
	/// first, and while it is in use.
	/// </summary>
	[ThreadStatic]
	private static Maybe<(JsonSerializerOptions Options, Utf8JsonWriter Writer)> spare;

	/// <summary>
	/// What a spare JSON writer writes to, so that it doesn't keep a finished response's body alive.
	/// </summary>
	private static readonly PipeWriter Nowhere =
		PipeWriter.Create(Stream.Null);

	/// <summary>
	/// Write a problem to the response body with this thread's JSON writer, and flush it.
	/// </summary>
	/// <remarks>
	/// The whole body is written before any of it is flushed, which <see cref="JsonSerializer"/>'s own <c>SerializeAsync</c>
	/// avoids for a large one. A problem is small, but an app's own type may not be, or may hold an
	/// <see cref="IAsyncEnumerable{T}"/>, which can't be written this way: so <see cref="JsonReply{T}"/> doesn't do this.
	/// </remarks>
	/// <typeparam name="T">Problem type.</typeparam>
	/// <param name="body">Response body.</param>
	/// <param name="problem">Problem to write.</param>
	/// <param name="info">JSON metadata for <typeparamref name="T"/>, from the application's JSON options.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>A task that completes when the body has been flushed.</returns>
	private static Task Write<T>(PipeWriter body, T problem, JsonTypeInfo<T> info, CancellationToken cancellationToken)
		where T : Problem
	{
		var writer = spare is Some<(JsonSerializerOptions Options, Utf8JsonWriter Writer)>(var (options, last)) && options == info.Options
			? last
			: NewWriter(info.Options);

		// taken until the problem is written: if writing throws, the writer is dropped with whatever state it was left in
		spare = M.None;
		writer.Reset(body);
		JsonSerializer.Serialize(writer, problem, info);
		writer.Flush();
		writer.Reset(Nowhere);
		spare = (info.Options, writer);

		return FlushAsync(body, cancellationToken);
	}

	/// <summary>
	/// Create a JSON writer that formats as the serialiser would with the same options.
	/// </summary>
	/// <param name="json">JSON options.</param>
	/// <returns>A JSON writer, which needs an output before it is used.</returns>
	private static Utf8JsonWriter NewWriter(JsonSerializerOptions json) =>
		new(Nowhere, new()
		{
			Encoder = json.Encoder,
			IndentCharacter = json.IndentCharacter,
			Indented = json.WriteIndented,
			IndentSize = json.IndentSize,
			MaxDepth = json.MaxDepth,
			NewLine = json.NewLine,
			// the serialiser only writes valid JSON, so it needs no checking
			SkipValidation = true
		});
}
