// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using System.Threading.Tasks;
using Merlin.Domain;
using Microsoft.AspNetCore.Http;
using Wrap;

namespace Merlin.Extensions;

public static partial class ReqExtensions
{
	/// <summary>
	/// Read the request body as JSON, resolving <typeparamref name="T"/>'s type information
	/// from <see cref="Req.JsonOptions"/>.
	/// </summary>
	/// <typeparam name="T">Value type - must be registered with one of the JSON options' resolvers.</typeparam>
	/// <param name="this">Request.</param>
	/// <returns>
	/// The deserialised value, or a failure if the type is not registered, the body is not JSON,
	/// is empty, cannot be read (e.g. it is larger than the server allows) or cannot be deserialised.
	/// </returns>
	public static Task<Result<T>> Json<T>(this Req @this) =>
		@this.JsonOptions.TryGetTypeInfo<T>(out var info)
			? Json(@this, info)
			: UnableToGetJsonTypeInfo(typeof(T)).AsTask<T>();

	[Failure("Type {Type} is not registered for JSON.", Kind = HttpKind.InternalServerErrorName)]
	private static partial Failure UnableToGetJsonTypeInfo(Type type);

	/// <summary>
	/// Read the request body as JSON, using source-generated type information (AOT-safe).
	/// </summary>
	/// <typeparam name="T">Value type.</typeparam>
	/// <param name="this">Request.</param>
	/// <param name="info">Source-generated type information for <typeparamref name="T"/>.</param>
	/// <returns>
	/// The deserialised value, or a failure if the body is not JSON, is empty, cannot be read (e.g. it is larger
	/// than the server allows) or cannot be deserialised.
	/// </returns>
	private static async Task<Result<T>> Json<T>(this Req @this, JsonTypeInfo<T> info)
	{
		// check content type using extension method to support various valid options for JSON content
		if (!@this.HasJsonContentType())
		{
			return RequestIsNotJson();
		}

		try
		{
			// works with or without Content-Length (chunked requests have none)
			var reader = @this.BodyReader;
			var peek = await reader.ReadAsync(@this.Cancellation);
			var isEmpty = peek.IsCompleted && peek.Buffer.IsEmpty;
			reader.AdvanceTo(peek.Buffer.Start);
			if (isEmpty)
			{
				return RequestIsEmpty();
			}

			// should be valid JSON by now so we can deserialise
			return await JsonSerializer.DeserializeAsync(reader, info, @this.Cancellation) switch
			{
				T value =>
					value,

				_ =>
					RequestIsEmpty()
			};
		}
		catch (JsonException ex)
		{
			return InvalidJson(ex.Path ?? "$");
		}
		catch (BadHttpRequestException ex) when (ex.StatusCode == StatusCodes.Status413PayloadTooLarge)
		{
			return JsonBodyIsTooLarge();
		}
		catch (Exception ex) when (ex is InvalidDataException or BadHttpRequestException)
		{
			// a body that breaks one of ASP.NET's limits, or is malformed, is the client's fault
			return JsonBodyIsNotReadable();
		}
		catch (Exception ex)
		{
			return R.DefaultExceptionHandler(ex);
		}
	}

	[Failure("Request body is not JSON.", Kind = HttpKind.UnsupportedMediaTypeName)]
	private static partial Failure RequestIsNotJson();

	[Failure("Request body is empty.", Kind = HttpKind.BadRequestName)]
	private static partial Failure RequestIsEmpty();

	[Failure("Request body is not valid JSON at {Path}.", Kind = HttpKind.BadRequestName)]
	private static partial Failure InvalidJson(string path);

	[Failure("Request body could not be read.", Kind = HttpKind.BadRequestName)]
	private static partial Failure JsonBodyIsNotReadable();

	[Failure("Request body is too large.", Kind = HttpKind.PayloadTooLargeName)]
	private static partial Failure JsonBodyIsTooLarge();
}
