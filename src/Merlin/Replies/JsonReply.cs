// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;

namespace Merlin.Replies;

/// <summary>
/// A reply that serialises a value as JSON, using the source-generated metadata registered with the application's JSON options (AOT-safe).
/// </summary>
/// <typeparam name="T">Value type.</typeparam>
/// <param name="Content">Value to serialise.</param>
public sealed record class JsonReply<T>(T Content) : Reply("application/json")
{
	/// <inheritdoc/>
	// not written with a writer each thread keeps, as a problem is: that holds the whole body in memory before sending
	// any of it (6.8 MB for a large list, against 15 KB at a time), and can't write an IAsyncEnumerable<T> (#48)
	protected override Task WriteBodyAsync(HttpResponse response, JsonSerializerOptions json, CancellationToken cancellationToken) =>
		JsonSerializer.SerializeAsync(response.BodyWriter, Content, json.GetTypeInfo<T>(), cancellationToken);
}
