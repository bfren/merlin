// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;
using System.Threading.Tasks;
using Merlin.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;
using Wrap;
using Wrap.Extensions;

namespace Merlin.Extensions;

public static partial class ReqExtensions
{
	/// <summary>
	/// Read the request body as a form, mapping its fields onto <typeparamref name="T"/>'s properties
	/// through its JSON metadata, so naming policy, <c>[JsonPropertyName]</c>, init-only properties
	/// and constructors behave as they do for JSON. Dotted names (<c>address.street</c>) bind nested objects.
	/// </summary>
	/// <typeparam name="T">Value type.</typeparam>
	/// <param name="this">Request.</param>
	/// <returns>
	/// The bound value, or a failure if the type is not registered, the body is not a form or cannot be read
	/// (e.g. it breaks one of the server's form or body size limits), a required field is missing or empty,
	/// or a field cannot be converted.
	/// </returns>
	public static Task<Result<T>> Form<T>(this Req @this) =>
		@this.JsonOptions.TryGetTypeInfo<T>(out var info)
			? Form(@this, info)
			: UnableToGetFormTypeInfo(typeof(T)).AsTask<T>();

	[Failure("Type {Type} is not registered for JSON.", Kind = HttpKind.InternalServerErrorName)]
	private static partial Failure UnableToGetFormTypeInfo(Type type);

	/// <summary>
	/// Read the request body as a form: turn its fields into a JSON object shaped by <paramref name="info"/>,
	/// then deserialise that with the request's JSON options.
	/// </summary>
	/// <typeparam name="T">Value type.</typeparam>
	/// <param name="this">Request.</param>
	/// <param name="info">Source-generated type information for <typeparamref name="T"/>.</param>
	/// <returns>
	/// The bound value, or a failure if the body is not a form or cannot be read (e.g. it breaks one of the
	/// server's form or body size limits), a required field is missing or empty, or a field cannot be converted.
	/// </returns>
	private static async Task<Result<T>> Form<T>(this Req @this, JsonTypeInfo<T> info)
	{
		// check content type to support various valid options for Form content
		if (!@this.HasFormContentType)
		{
			return RequestIsNotAForm();
		}

		try
		{
			var form = await @this.ReadFormAsync();
			var json = ToJson(form, info, string.Empty, @this.JsonOptions);

			// the serialiser would report a missing required property at "$", so name the fields here
			var missing = FindMissingFields(json, info, string.Empty, @this.JsonOptions).ToList();
			if (missing.Count > 0)
			{
				return MissingFields(string.Join(", ", missing));
			}

			// the JSON options do the rest: names, numbers from strings, constructors, init-only properties
			return JsonSerializer.Deserialize(json, info) switch
			{
				T value =>
					value,

				_ =>
					FormBodyIsNotReadable()
			};
		}
		catch (JsonException ex)
		{
			// "$.views", "$.address.geo.lat" or "$.tags[1]" names the field
			var path = ex.Path ?? "$";
			return InvalidField(path.StartsWith("$.", StringComparison.Ordinal)
				? path[2..].Split('[')[0]
				: path
			);
		}
		catch (BadHttpRequestException ex) when (ex.StatusCode == StatusCodes.Status413PayloadTooLarge)
		{
			return FormBodyIsTooLarge();
		}
		catch (Exception ex) when (ex is InvalidDataException or BadHttpRequestException)
		{
			// a body that breaks one of ASP.NET's limits, or is malformed, is the client's fault
			return FormBodyIsNotReadable();
		}
		catch (Exception ex)
		{
			return R.DefaultExceptionHandler(ex);
		}
	}

	/// <summary>
	/// Turn the form fields whose names start with <paramref name="prefix"/> into a JSON object,
	/// with one property for each of <paramref name="info"/>'s properties that the form has a value for.
	/// </summary>
	/// <param name="form">Form fields.</param>
	/// <param name="info">Type information for the object.</param>
	/// <param name="prefix">Dotted name of the object (<c>address.</c>), empty at the top level.</param>
	/// <param name="options">JSON options, for name comparison and nested type information.</param>
	/// <returns>The JSON object (empty if the form has no fields for it).</returns>
	private static JsonObject ToJson(IFormCollection form, JsonTypeInfo info, string prefix, JsonSerializerOptions options)
	{
		var comparisonType = options.PropertyNameCaseInsensitive
			? StringComparison.OrdinalIgnoreCase
			: StringComparison.Ordinal;

		var json = new JsonObject();
		foreach (var property in info.Properties)
		{
			var name = prefix + property.Name;
			var type = options.GetTypeInfo(property.PropertyType);

			// shortcut: if two keys differ only by case, the first one wins
			var key = form.Keys.FirstOrNone(k => string.Equals(k, name, comparisonType));
			if (key is Some<string>(var k) && !StringValues.IsNullOrEmpty(form[k]))
			{
				// a value for this property (title=x)
				json[property.Name] = ToJson(form[k], type);
			}
			else if (type.Kind == JsonTypeInfoKind.Object && form.Keys.Any(k => k.StartsWith(name + ".", comparisonType)))
			{
				// fields for a nested object (address.street=x)
				json[property.Name] = ToJson(form, type, name + ".", options);
			}
		}

		return json;
	}

	/// <summary>
	/// Find every required property (<c>required</c> or <c>[JsonRequired]</c>) with no value in
	/// <paramref name="json"/>, looking inside nested objects too.
	/// </summary>
	/// <param name="json">JSON object built from the form.</param>
	/// <param name="info">Type information for the object.</param>
	/// <param name="prefix">Dotted name of the object (<c>address.</c>), empty at the top level.</param>
	/// <param name="options">JSON options, for nested type information.</param>
	/// <returns>The missing fields' dotted names, in property order (empty if every required property has a value).</returns>
	private static IEnumerable<string> FindMissingFields(JsonObject json, JsonTypeInfo info, string prefix, JsonSerializerOptions options)
	{
		foreach (var property in info.Properties)
		{
			var name = prefix + property.Name;
			switch (json[property.Name])
			{
				case null when property.IsRequired:
					yield return name;
					break;

				case JsonObject nested:
					foreach (var field in FindMissingFields(nested, options.GetTypeInfo(property.PropertyType), name + ".", options))
					{
						yield return field;
					}

					break;
			}
		}
	}

	/// <summary>
	/// Turn one form field into a JSON value: a collection as an array of its non-empty strings, a checkbox as a boolean,
	/// and anything else as a string (the JSON options read numbers from strings).
	/// </summary>
	/// <param name="values">The field's values (more than one when the key is repeated).</param>
	/// <param name="type">Type information for the property.</param>
	/// <returns>The JSON value.</returns>
	private static JsonNode? ToJson(StringValues values, JsonTypeInfo type) =>
		type switch
		{
			// an empty value is left out (#109), as QueryAll<T> skips it
			{ Kind: JsonTypeInfoKind.Enumerable } =>
				new JsonArray([.. values.Where(v => !string.IsNullOrEmpty(v)).Select(v => JsonValue.Create(v))]),

			_ when type.Type == typeof(bool) || type.Type == typeof(bool?) =>
				Checkbox(values.ToString()),

			// always a JSON string, so a value can never add JSON of its own
			_ =>
				JsonValue.Create(values.ToString())
		};

	/// <summary>
	/// Turn a checkbox value into a JSON boolean.
	/// </summary>
	/// <param name="value">Form value.</param>
	/// <returns>
	/// True or false; any other value is left as a string, so reading it fails and names the field.
	/// </returns>
	private static JsonValue? Checkbox(string value) =>
		Checked.Contains(value, StringComparer.OrdinalIgnoreCase) switch
		{
			true =>
				JsonValue.Create(true),

			false when Unchecked.Contains(value, StringComparer.OrdinalIgnoreCase) =>
				JsonValue.Create(false),

			false =>
				JsonValue.Create(value)
		};

	/// <summary>
	/// Checkbox values that mean checked.
	/// </summary>
	private static readonly string[] Checked =
		["on", "true", "1"];

	/// <summary>
	/// Checkbox values that mean unchecked.
	/// </summary>
	private static readonly string[] Unchecked =
		["off", "false", "0"];

	[Failure("Request body is not a form.", Kind = HttpKind.UnsupportedMediaTypeName)]
	private static partial Failure RequestIsNotAForm();

	[Failure("Form field {Name} is not valid.", Kind = HttpKind.BadRequestName)]
	private static partial Failure InvalidField(string name);

	[Failure("Form fields {Names} are missing.", Kind = HttpKind.BadRequestName)]
	private static partial Failure MissingFields(string names);

	[Failure("Request body could not be read.", Kind = HttpKind.BadRequestName)]
	private static partial Failure FormBodyIsNotReadable();

	[Failure("Request body is too large.", Kind = HttpKind.PayloadTooLargeName)]
	private static partial Failure FormBodyIsTooLarge();
}
