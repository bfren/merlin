// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;

namespace Merlin.Replies;

/// <summary>
/// A reply that sends a file from disk. Create one with <c>Reply.File(root, path)</c>, which checks the path is under the root.
/// </summary>
public sealed record class FileReply : Reply
{
	/// <summary>
	/// Gets the full path of the file to send.
	/// </summary>
	public string Path { get; }

	/// <summary>
	/// Create a reply that sends a file - internal, so every file reply goes through the checks in <c>Reply.File</c>.
	/// </summary>
	/// <param name="path">Full path of a file that exists.</param>
	/// <param name="contentType">Value of the Content-Type header.</param>
	internal FileReply(string path, string contentType) : base(contentType) =>
		Path = path;

	/// <inheritdoc/>
	protected override Task WriteBodyAsync(HttpResponse response, JsonSerializerOptions json, CancellationToken cancellationToken) =>
		response.SendFileAsync(Path, cancellationToken);
}
