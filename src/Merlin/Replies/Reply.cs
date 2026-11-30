// Merlin: .NET HTTP Server.
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.IO;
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
	/// HTTP status code (default 200 OK).
	/// </summary>
	public Status Status { get; init; } =
		Status.Ok;

	/// <summary>
	/// Response headers - each is set (not appended) on the response, so every name appears once.
	/// </summary>
	public ImmutableDictionary<string, string> Headers { get; init; }

	/// <summary>
	/// Create a reply with the given content type and Merlin's default headers.
	/// </summary>
	/// <param name="contentType">Value of the Content-Type header.</param>
	protected Reply(string contentType) =>
		Headers = DefaultHeaders.GetOrAdd(
			contentType,
			static t => ImmutableDictionary<string, string>.Empty
				.Add("Content-Type", t)
				.Add("Server", "Merlin")
				.Add("X-Clacks-Overhead", "GNU Terry Pratchett")
		);

	/// <summary>
	/// Default headers for each content type, built once: the dictionaries are immutable, so every reply can share them.
	/// </summary>
	private static readonly ConcurrentDictionary<string, ImmutableDictionary<string, string>> DefaultHeaders =
		new(StringComparer.Ordinal);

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
	public Task<Result<bool>> WriteAsync(HttpResponse response, JsonSerializerOptions json, CancellationToken cancellationToken)
	{
		try
		{
			SetHeaders(response);

			var write = WriteBodyAsync(response.Body, json, cancellationToken);
			return write.IsCompletedSuccessfully ? Written : AwaitWrite(write);
		}
		catch (Exception ex)
		{
			return R.Fail<bool>(ex).AsTask();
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
				return R.Fail(ex);
			}
		}
	}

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
			response.Headers[item.Key] = item.Value;
		}
	}

	/// <summary>
	/// Write the reply body to the response stream.
	/// </summary>
	/// <param name="stream">Response body stream.</param>
	/// <param name="json">The application's JSON options - replies without a JSON body ignore them.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>A task that completes when the body has been written.</returns>
	protected abstract Task WriteBodyAsync(Stream stream, JsonSerializerOptions json, CancellationToken cancellationToken);
}
