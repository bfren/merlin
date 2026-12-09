// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.IO;
using System.IO.Pipelines;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;

namespace Merlin.Replies;

/// <summary>
/// A reply that writes a stream, for content that isn't a file on disk. The reply owns the stream and disposes it once it
/// has been written.
/// </summary>
/// <remarks>
/// A reply that is never written (e.g. the client has gone) leaves the stream open, and a copy made with
/// <see langword="with"/> shares it, so write only one of them.
/// </remarks>
public sealed record class StreamReply : Reply
{
	/// <summary>
	/// Gets the stream to write.
	/// </summary>
	public Stream Content { get; }

	/// <summary>
	/// Create a reply that writes a stream.
	/// </summary>
	/// <param name="content">Stream to write, from its current position.</param>
	/// <param name="contentType">Value of the Content-Type header.</param>
	public StreamReply(Stream content, string contentType) : base(contentType) =>
		Content = content;

	/// <inheritdoc/>
	protected override async Task WriteBodyAsync(HttpResponse response, JsonSerializerOptions json, CancellationToken cancellationToken)
	{
		await using (Content)
		{
			await Content.CopyToAsync(response.BodyWriter, cancellationToken);
			_ = await response.BodyWriter.FlushAsync(cancellationToken);
		}
	}
}
