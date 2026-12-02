// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;

namespace Merlin.Replies;

/// <summary>
/// A reply that writes UTF-8 HTML.
/// </summary>
/// <param name="Content">HTML to write (null writes an empty body).</param>
public sealed record class HtmlReply(string? Content) : Reply("text/html; charset=utf-8")
{
	/// <inheritdoc/>
	protected override Task WriteBodyAsync(HttpResponse response, JsonSerializerOptions json, CancellationToken cancellationToken) =>
		WriteTextAsync(response, Content, cancellationToken);
}
