// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.Collections.Frozen;
using System.Collections.Immutable;
using System.IO.Pipelines;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Merlin.Domain;
using Microsoft.AspNetCore.Http;
using Wrap;

namespace Merlin.Replies;

/// <summary>
/// Base for all replies: holds the status code and headers, and writes them before the body.
/// </summary>
public abstract partial record class Reply
{
	/// <summary>
	/// Gets the HTTP status code (default 200 OK).
	/// </summary>
	public Status Status { get; init; } =
		Status.Ok;

	/// <summary>
	/// Gets the response headers - each replaces any header with that name already on the response, except
	/// <c>Set-Cookie</c>, which is added to the cookies that middleware has set.
	/// </summary>
	public ImmutableDictionary<string, string> Headers { get; init; }

	/// <summary>
	/// Create a reply with the given content type and Merlin's default headers.
	/// </summary>
	/// <param name="contentType">Value of the Content-Type header.</param>
	protected Reply(string contentType) =>
		Headers = DefaultHeaders.TryGetValue(contentType, out var headers) ? headers : BuildHeaders(contentType);

	/// <summary>
	/// Create a reply with no body, which has Merlin's default headers but no Content-Type.
	/// </summary>
	protected Reply() =>
		Headers = NoBodyHeaders;

	/// <summary>
	/// Default headers for a reply with no body, built once and shared.
	/// </summary>
	private static readonly ImmutableDictionary<string, string> NoBodyHeaders =
		BuildHeaders(null);

	/// <summary>
	/// Default headers for Merlin's own content types, built once: the dictionaries are immutable, so every reply can share them.
	/// </summary>
	/// <remarks>
	/// A fixed set, so a subclass whose content type changes per reply (e.g. a multipart boundary) can't grow it.
	/// Add the content type of a new reply type here if it is always the same.
	/// </remarks>
	private static readonly FrozenDictionary<string, ImmutableDictionary<string, string>> DefaultHeaders =
		new[] { "application/json", "application/problem+json", "text/html; charset=utf-8", "text/plain; charset=utf-8" }
			.ToFrozenDictionary(static t => t, BuildHeaders, StringComparer.Ordinal);

	/// <summary>
	/// Build Merlin's default headers for a content type.
	/// </summary>
	/// <param name="contentType">Value of the Content-Type header, or <see langword="null"/> for a reply with no body.</param>
	/// <returns>Content-Type (unless <paramref name="contentType"/> is <see langword="null"/>), Server and X-Clacks-Overhead headers.</returns>
	private static ImmutableDictionary<string, string> BuildHeaders(string? contentType)
	{
		var headers = ImmutableDictionary.Create<string, string>(StringComparer.OrdinalIgnoreCase)
			.Add("Server", "Merlin")
			.Add("X-Clacks-Overhead", "GNU Terry Pratchett");

		return contentType is null ? headers : headers.Add("Content-Type", contentType);
	}

	/// <summary>
	/// Write the status code, headers and body to the response.
	/// </summary>
	/// <param name="response">HTTP response.</param>
	/// <param name="json">The application's JSON options, used by replies with a JSON body.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>
	/// True once the body has been written, or a failure if writing threw an exception
	/// (including a JSON body whose type is not registered with <paramref name="json"/>).
	/// </returns>
	// the JSON options are passed in here, not held by the reply: each App has its own, and a reply stays a plain value
	// that can be made anywhere. If replies need something else from the app, pass a record holding both
	public Task<Result<bool>> WriteAsync(HttpResponse response, JsonSerializerOptions json, CancellationToken cancellationToken)
	{
		try
		{
			SetHeaders(response);

			var write = WriteBodyAsync(response, json, cancellationToken);
			return write.IsCompletedSuccessfully ? Written : AwaitWrite(write);
		}
		catch (Exception ex)
		{
			return ErrorWritingResponse(ex).AsTask<bool>();
		}

		// the body is still being written (e.g. a large body or a slow client)
		static async Task<Result<bool>> AwaitWrite(Task write)
		{
			try
			{
				await write;
				return R.True;
			}
			catch (Exception ex)
			{
				return ErrorWritingResponse(ex);
			}
		}
	}

	[Failure("Error writing response body.")]
	private static partial Failure ErrorWritingResponse(Exception ex);

	/// <summary>
	/// The result of a write that has finished, shared because it never changes.
	/// </summary>
	private static readonly Task<Result<bool>> Written =
		R.True.AsTask();

	/// <summary>
	/// Copy the status code and headers onto the response.
	/// </summary>
	/// <param name="response">HTTP response.</param>
	protected virtual void SetHeaders(HttpResponse response)
	{
		response.StatusCode = Status.Value;
		foreach (var item in Headers)
		{
			// each Set-Cookie header sets a different cookie, so replacing it would lose middleware's (#185)
			if (string.Equals(item.Key, "Set-Cookie", StringComparison.OrdinalIgnoreCase))
			{
				response.Headers.Append(item.Key, item.Value);
			}
			else
			{
				response.Headers[item.Key] = item.Value;
			}
		}
	}

	/// <summary>
	/// Write the reply body to the response, after its status code and headers have been set.
	/// </summary>
	/// <param name="response">HTTP response - write the body through <see cref="HttpResponse.BodyWriter"/> and flush it.</param>
	/// <param name="json">The application's JSON options - replies without a JSON body ignore them.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>A task that completes when the body has been written.</returns>
	// given the whole response, not only its body writer, so that a reply can send a file (#4): the headers have
	// already been set, so don't change them here
	protected abstract Task WriteBodyAsync(HttpResponse response, JsonSerializerOptions json, CancellationToken cancellationToken);

	/// <summary>
	/// Write UTF-8 text to the response body and flush it, without allocating a byte array.
	/// </summary>
	/// <param name="response">HTTP response.</param>
	/// <param name="text">Text to write (null writes an empty body).</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>A task that completes when the body has been flushed: <see cref="Task.CompletedTask"/> if the flush finished at once.</returns>
	protected static Task WriteTextAsync(HttpResponse response, string? text, CancellationToken cancellationToken)
	{
		var writer = response.BodyWriter;
		_ = EncodingExtensions.GetBytes(Encoding.UTF8, text, writer);

		return FlushAsync(writer, cancellationToken);
	}

	/// <summary>
	/// Flush the response body, without allocating a task if the flush finishes at once.
	/// </summary>
	/// <param name="writer">Response body.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>A task that completes when the body has been flushed: <see cref="Task.CompletedTask"/> if the flush finished at once.</returns>
	private protected static Task FlushAsync(PipeWriter writer, CancellationToken cancellationToken)
	{
		var flush = writer.FlushAsync(cancellationToken);
		return flush.IsCompletedSuccessfully ? Task.CompletedTask : flush.AsTask();
	}
}
