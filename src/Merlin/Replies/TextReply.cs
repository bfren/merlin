// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;

namespace Merlin.Replies;

/// <summary>
/// A reply that writes UTF-8 plain text.
/// </summary>
/// <param name="Content">Text to write (null writes an empty body).</param>
public sealed record class TextReply(string? Content) : Reply("text/plain; charset=utf-8")
{
	/// <inheritdoc/>
	protected override Task WriteBodyAsync(HttpResponse response, JsonSerializerOptions json, CancellationToken cancellationToken) =>
		WriteTextAsync(response, Content, cancellationToken);
}
