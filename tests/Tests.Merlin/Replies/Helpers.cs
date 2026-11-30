// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.IO.Pipelines;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Wrap;

namespace Merlin.Replies;

public sealed record class TestDto(int Id, string Name);

/// <summary>
/// Not registered with <see cref="TestJson"/>.
/// </summary>
public sealed record class UnregisteredDto(int Id);

[JsonSerializable(typeof(TestDto))]
public partial class TestJson : JsonSerializerContext;

internal static class Helpers
{
	/// <summary>
	/// The options a real app has when it is given <see cref="TestJson"/>.
	/// </summary>
	public static JsonSerializerOptions Json { get; } =
		new App([], TestJson.Default).Json;

	/// <summary>
	/// Write a reply to a fresh response with a memory body, using <see cref="Json"/>.
	/// </summary>
	public static async Task<(Result<bool> Result, HttpResponse Response, string Body)> WriteAsync(Reply reply)
	{
		var response = new DefaultHttpContext().Response;
		var body = new MemoryStream();
		response.Body = body;

		var result = await reply.WriteAsync(response, Json, TestContext.Current.CancellationToken);

		return (result, response, Encoding.UTF8.GetString(body.ToArray()));
	}

	/// <summary>
	/// Write a reply to a response whose body can only be written through <see cref="HttpResponse.BodyWriter"/>, using <see cref="Json"/>.
	/// </summary>
	public static async Task<(Result<bool> Result, string Body)> WriteToBodyWriterAsync(Reply reply)
	{
		var ctx = new DefaultHttpContext();
		var pipe = new Pipe();
		ctx.Features.Set<IHttpResponseBodyFeature>(new BodyWriterOnly(pipe.Writer));

		var result = await reply.WriteAsync(ctx.Response, Json, TestContext.Current.CancellationToken);
		await pipe.Writer.CompleteAsync();

		using var body = new MemoryStream();
		await pipe.Reader.CopyToAsync(body, TestContext.Current.CancellationToken);
		return (result, Encoding.UTF8.GetString(body.ToArray()));
	}

	/// <summary>
	/// A response body that throws if it is used as a stream.
	/// </summary>
	private sealed class BodyWriterOnly(PipeWriter writer) : IHttpResponseBodyFeature
	{
		public Stream Stream =>
			throw new InvalidOperationException("Write the body through BodyWriter.");

		public PipeWriter Writer =>
			writer;

		public void DisableBuffering() { }

		public Task StartAsync(CancellationToken cancellationToken = default) =>
			Task.CompletedTask;

		public Task SendFileAsync(string path, long offset, long? count, CancellationToken cancellationToken = default) =>
			throw new NotSupportedException();

		public Task CompleteAsync() =>
			Task.CompletedTask;
	}
}
