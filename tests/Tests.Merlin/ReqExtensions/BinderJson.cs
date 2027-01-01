// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Merlin.ReqExtensions_Tests;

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
/// Holds itself, so the form decides how deep it goes.
/// </summary>
public sealed record class TreeDto(int V, TreeDto? A, TreeDto? B, string[]? Tags);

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
/// One value, for reading the same text as each type.
/// </summary>
public sealed record class ValueDto<T>(T V);

/// <summary>
/// Dates that are optional, repeated and nested.
/// </summary>
public sealed record class DatesDto(
	DateTimeOffset? Nullable,
	Wrap.Maybe<DateTimeOffset> Maybe,
	DateTimeOffset[]? All,
	ValueDto<DateTimeOffset>? Nested
);

/// <summary>
/// A checkbox with a converter of its own, and a number with its own number handling.
/// </summary>
public sealed record class AttributesDto(
	[property: JsonConverter(typeof(YesNoConverter))] bool Agree,
	[property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)] double Price
);

/// <summary>
/// Reads <c>"yes"</c> and <c>"no"</c>, as well as JSON booleans.
/// </summary>
public sealed class YesNoConverter : JsonConverter<bool>
{
	public override bool Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
		reader.TokenType switch
		{
			JsonTokenType.True => true,
			JsonTokenType.False => false,
			JsonTokenType.String when reader.ValueTextEquals("yes") => true,
			JsonTokenType.String when reader.ValueTextEquals("no") => false,
			_ => throw new JsonException()
		};

	public override void Write(Utf8JsonWriter writer, bool value, JsonSerializerOptions options) =>
		writer.WriteBooleanValue(value);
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
[JsonSerializable(typeof(TreeDto))]
[JsonSerializable(typeof(SearchDto))]
[JsonSerializable(typeof(RequiredDto))]
[JsonSerializable(typeof(RequiredOrderDto))]
[JsonSerializable(typeof(NullDto))]
[JsonSerializable(typeof(ValueDto<int>), TypeInfoPropertyName = "IntValueDto")]
[JsonSerializable(typeof(ValueDto<long>), TypeInfoPropertyName = "LongValueDto")]
[JsonSerializable(typeof(ValueDto<short>), TypeInfoPropertyName = "ShortValueDto")]
[JsonSerializable(typeof(ValueDto<decimal>), TypeInfoPropertyName = "DecimalValueDto")]
[JsonSerializable(typeof(ValueDto<double>), TypeInfoPropertyName = "DoubleValueDto")]
[JsonSerializable(typeof(ValueDto<float>), TypeInfoPropertyName = "FloatValueDto")]
[JsonSerializable(typeof(ValueDto<Guid>), TypeInfoPropertyName = "GuidValueDto")]
[JsonSerializable(typeof(ValueDto<bool>), TypeInfoPropertyName = "BoolValueDto")]
[JsonSerializable(typeof(ValueDto<DateOnly>), TypeInfoPropertyName = "DateOnlyValueDto")]
[JsonSerializable(typeof(ValueDto<TimeOnly>), TypeInfoPropertyName = "TimeOnlyValueDto")]
[JsonSerializable(typeof(ValueDto<DateTimeOffset>), TypeInfoPropertyName = "DateTimeOffsetValueDto")]
[JsonSerializable(typeof(ValueDto<DateTime>), TypeInfoPropertyName = "DateTimeValueDto")]
[JsonSerializable(typeof(ValueDto<string>), TypeInfoPropertyName = "StringValueDto")]
[JsonSerializable(typeof(DatesDto))]
[JsonSerializable(typeof(AttributesDto))]
[JsonSerializable(typeof(Dictionary<string, string>))]
[JsonSerializable(typeof(Dictionary<string, string[]>))]
[JsonSerializable(typeof(JsonObject))]
[JsonSerializable(typeof(JsonElement))]
[JsonSerializable(typeof(List<string>))]
[JsonSerializable(typeof(int))]
[JsonSerializable(typeof(ValueDto<uint>), TypeInfoPropertyName = "UintValueDto")]
public partial class BinderJson : JsonSerializerContext;
