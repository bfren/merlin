// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using Wrap;

namespace Merlin.Domain;

/// <summary>
/// Reads a JSON string with <see cref="TextParser"/>, for types the JSON serialiser reads by other rules. Used only for
/// form fields, which are turned into JSON strings before they are bound.
/// </summary>
/// <typeparam name="T">Value type.</typeparam>
internal sealed class TextConverter<T> : JsonConverter<T>
	where T : struct, IParsable<T>
{
	/// <inheritdoc/>
	public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
		TextParser.Parse<T>(Text(ref reader)) is Some<T>(var value)
			? value
			: throw new JsonException();   // the serialiser adds the path, which names the field

	/// <summary>
	/// Get the text of a JSON string or boolean (a checkbox has already been turned into one).
	/// </summary>
	/// <param name="reader">Reader.</param>
	/// <returns>The text, or an empty string (which no type reads) for any other JSON value.</returns>
	private static string Text(ref Utf8JsonReader reader) =>
		reader.TokenType switch
		{
			JsonTokenType.String =>
				reader.GetString() ?? string.Empty,

			JsonTokenType.True =>
				"true",

			JsonTokenType.False =>
				"false",

			_ =>
				string.Empty
		};

	/// <inheritdoc/>
	/// <exception cref="NotSupportedException">Always: forms are only read.</exception>
	public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options) =>
		throw new NotSupportedException("Forms are only read.");
}
