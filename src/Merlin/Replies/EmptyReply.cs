// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;

namespace Merlin.Replies;

/// <summary>
/// A reply with no body and no Content-Type header, such as a redirect or <c>204 No Content</c>:
/// set the status and any headers (e.g. Location) with <see langword="with"/>.
/// </summary>
public sealed record class EmptyReply : Reply
{
	/// <inheritdoc/>
	protected override Task WriteBodyAsync(HttpResponse response, JsonSerializerOptions json, CancellationToken cancellationToken) =>
		Task.CompletedTask;
}
