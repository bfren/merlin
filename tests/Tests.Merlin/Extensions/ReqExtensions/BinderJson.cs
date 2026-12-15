// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Text.Json;
using System.Text.Json.Serialization;

namespace Merlin.Extensions.ReqExtensions_Tests;

/// <summary>
/// Bound through its constructor; <see cref="AuthorName"/> has an explicit JSON name.
/// </summary>
public sealed record class PostDto(
	string? Title,
	int Views,
	bool Draft,
	string[]? Tags,
	[property: JsonPropertyName("author_name")] string? AuthorName
);

/// <summary>
/// Bound through init-only properties.
/// </summary>
public sealed class PostInitDto
{
	public string? Title { get; init; }

	public int Views { get; init; }
}

/// <summary>
/// Nested two deep inside <see cref="OrderDto"/>, with numbers.
/// </summary>
public sealed record class GeoDto(double Lat, double Lng);

/// <summary>
/// Nested inside <see cref="OrderDto"/>; <see cref="Postcode"/> has an explicit JSON name.
/// </summary>
public sealed record class AddressDto(
	string? Street,
	[property: JsonPropertyName("post_code")] string? Postcode,
	bool Verified,
	string[]? Lines,
	GeoDto? Geo
);

/// <summary>
/// Bound from dotted form names (<c>address.street</c>).
/// </summary>
public sealed record class OrderDto(string? Name, AddressDto? Address);

/// <summary>
/// Optional fields as <see cref="Wrap.Maybe{T}"/>.
/// </summary>
public sealed record class SearchDto(Wrap.Maybe<int> Page, Wrap.Maybe<string> Q, int[]? Ids);

/// <summary>
/// Required through the <c>required</c> keyword and <see cref="JsonRequiredAttribute"/>.
/// </summary>
public sealed class RequiredDto
{
	public required int Views { get; init; }

	[JsonRequired]
	public string? Title { get; init; }

	public Wrap.Maybe<int> Page { get; init; }
}

/// <summary>
/// Nested inside <see cref="RequiredOrderDto"/>.
/// </summary>
public sealed class RequiredGeoDto
{
	public required double Lat { get; init; }
}

/// <summary>
/// A required nested object with a required property.
/// </summary>
public sealed class RequiredOrderDto
{
	public required RequiredGeoDto Geo { get; init; }
}

/// <summary>
/// Always deserialises to null.
/// </summary>
[JsonConverter(typeof(NullDtoConverter))]
public sealed class NullDto;

/// <summary>
/// Reads any JSON value as null, as a converter may for a value it can't use.
/// </summary>
public sealed class NullDtoConverter : JsonConverter<NullDto>
{
	public override NullDto? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
	{
		reader.Skip();
		return null;
	}

	public override void Write(Utf8JsonWriter writer, NullDto value, JsonSerializerOptions options) =>
		writer.WriteNullValue();
}

/// <summary>
/// Not registered with <see cref="BinderJson"/>.
/// </summary>
public sealed record class Unregistered(string Value);

/// <summary>
/// Lists types only: options come from the request, which by default has <c>App.Json</c> (see <c>Helpers.AppJson</c>).
/// </summary>
[JsonSerializable(typeof(PostDto))]
[JsonSerializable(typeof(PostInitDto))]
[JsonSerializable(typeof(OrderDto))]
[JsonSerializable(typeof(SearchDto))]
[JsonSerializable(typeof(RequiredDto))]
[JsonSerializable(typeof(RequiredOrderDto))]
[JsonSerializable(typeof(NullDto))]
public partial class BinderJson : JsonSerializerContext;
