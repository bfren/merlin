// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;
using System.Threading.Tasks;
using Merlin.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;
using Wrap;
using Wrap.Extensions;

namespace Merlin;

public static partial class ReqExtensions
{
	/// <summary>
	/// Read the request body as a form, mapping its fields onto <typeparamref name="T"/>'s properties
	/// through its JSON metadata, so naming policy, <c>[JsonPropertyName]</c>, init-only properties
	/// and constructors behave as they do for JSON. Dotted names (<c>address.street</c>) bind nested objects.
	/// </summary>
	/// <remarks>
	/// Values parse as they do for <see cref="Form{T}(Req, string)"/>, not as they do in a JSON body. A collection takes
	/// every value of a repeated field, and an empty value is left out. A type with no JSON properties to map fields
	/// onto is refused, such as a dictionary, a list or a type with its own converter. Dotted names do not fill a
	/// property that is a dictionary. Use <see cref="Form(Req)"/> to read fields whose names are not known in advance.
	/// A form can be 64 levels deep: the form is one level, and so is each nested object and a list. An app can't change
	/// this, but a test that makes its own <see cref="Req"/> can, with <see cref="JsonSerializerOptions.MaxDepth"/>.
	/// </remarks>
	/// <typeparam name="T">Value type, which must be a JSON object with properties of its own.</typeparam>
	/// <param name="this">Request.</param>
	/// <returns>
	/// The bound value, or a failure if the type is not registered or has no JSON properties, the body is not a form or
	/// cannot be read (e.g. it breaks one of the server's form or body size limits), a required field is missing or
	/// empty, or a field cannot be converted or is nested too deep.
	/// </returns>
	public static Task<Result<T>> Form<T>(this Req @this) =>
		FormOptions.GetValue(@this.JsonOptions, CreateFormOptions).TryGetTypeInfo<T>(out var info)
			? info.Kind is not JsonTypeInfoKind.Object
				? FormTypeHasNoProperties(typeof(T)).AsTask<T>()
				: Form(@this, info)
			: UnableToGetFormTypeInfo(typeof(T)).AsTask<T>();

	/// <summary>
	/// The options forms are read with, for each app's JSON options: built once, because options cache type information.
	/// </summary>
	private static readonly ConditionalWeakTable<JsonSerializerOptions, JsonSerializerOptions> FormOptions =
		[];

	/// <summary>
	/// Copy JSON options, adding a converter for every type with a rule in <see cref="TextParser"/>, because the JSON
	/// serialiser reads some text differently (e.g. <c>9:30</c> as a <see cref="TimeOnly"/>).
	/// </summary>
	/// <param name="options">The request's JSON options.</param>
	/// <returns>The options to read forms with.</returns>
	private static JsonSerializerOptions CreateFormOptions(JsonSerializerOptions options) =>
		new(options)
		{
			Converters =
			{
				new TextConverter<sbyte>(),
				new TextConverter<byte>(),
				new TextConverter<short>(),
				new TextConverter<ushort>(),
				new TextConverter<int>(),
				new TextConverter<uint>(),
				new TextConverter<long>(),
				new TextConverter<ulong>(),
				new TextConverter<float>(),
				new TextConverter<double>(),
				new TextConverter<decimal>(),
				new TextConverter<bool>(),
				new TextConverter<Guid>(),
				new TextConverter<DateOnly>(),
				new TextConverter<TimeOnly>(),
				new TextConverter<DateTimeOffset>(),
				new TextConverter<DateTime>()
			}
		};

	[Failure("Type {Type} is not registered for JSON.", Kind = HttpKind.InternalServerErrorName)]
	private static partial Failure UnableToGetFormTypeInfo(Type type);

	/// <summary>
	/// Read the request body as a form: turn its fields into a JSON object shaped by <paramref name="info"/>,
	/// then deserialise that with the options <paramref name="info"/> came from.
	/// </summary>
	/// <typeparam name="T">Value type.</typeparam>
	/// <param name="this">Request.</param>
	/// <param name="info">Source-generated type information for <typeparamref name="T"/>.</param>
	/// <returns>
	/// The bound value, or a failure if the body is not a form or cannot be read (e.g. it breaks one of the
	/// server's form or body size limits), a required field is missing or empty, or a field cannot be converted.
	/// </returns>
	private static Task<Result<T>> Form<T>(this Req @this, JsonTypeInfo<T> info) =>
		Form(@this).BindAsync(form => FromForm(form, info, info.Options));

	/// <summary>
	/// Turn the form's fields into a JSON object shaped by <paramref name="info"/>, then deserialise that.
	/// </summary>
	/// <typeparam name="T">Value type.</typeparam>
	/// <param name="form">Form fields.</param>
	/// <param name="info">Source-generated type information for <typeparamref name="T"/>.</param>
	/// <param name="options">JSON options, for name comparison and nested type information.</param>
	/// <returns>
	/// The bound value, or a failure if a required field is missing or empty, or a field cannot be converted.
	/// </returns>
	private static Result<T> FromForm<T>(IFormCollection form, JsonTypeInfo<T> info, JsonSerializerOptions options)
	{
		try
		{
			var json = ToJson(form, form.Keys, info, string.Empty, 1, options);

			// the serialiser would report a missing required property at "$", so name the fields here, all at once
			// (an invalid value still fails alone, because the serialiser stops at the first)
			var missing = FindMissingFields(json, info, string.Empty, options).ToList();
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
	/// <param name="keys">Names of the form fields that start with <paramref name="prefix"/>.</param>
	/// <param name="info">Type information for the object.</param>
	/// <param name="prefix">Dotted name of the object (<c>address.</c>), empty at the top level.</param>
	/// <param name="depth">How deep the object is, from 1 at the top level.</param>
	/// <param name="options">JSON options, for name comparison and nested type information.</param>
	/// <returns>The JSON object (empty if the form has no fields for it).</returns>
	/// <exception cref="JsonException">A field is nested deeper than the serialiser can read.</exception>
	private static JsonObject ToJson(
		IFormCollection form,
		ICollection<string> keys,
		JsonTypeInfo info,
		string prefix,
		int depth,
		JsonSerializerOptions options
	)
	{
		var comparisonType = options.PropertyNameCaseInsensitive
			? StringComparison.OrdinalIgnoreCase
			: StringComparison.Ordinal;

		// the serialiser throws past its limit (0 means 64), with no path to name the field, so refuse another level
		// here (#253)
		var isDeepest = depth == (options.MaxDepth == 0 ? 64 : options.MaxDepth);

		var json = new JsonObject();
		foreach (var property in info.Properties)
		{
			var name = prefix + property.Name;
			var type = options.GetTypeInfo(property.PropertyType);

			// shortcut: if two keys differ only by case, the first one wins
			var key = keys.FirstOrNone(k => string.Equals(k, name, comparisonType));
			if (key is Some<string>(var k) && !StringValues.IsNullOrEmpty(form[k]))
			{
				// a value for this property (title=x): a list is a level of its own
				json[property.Name] = isDeepest && type.Kind == JsonTypeInfoKind.Enumerable
					? throw new JsonException(null, name, null, null)
					: ToJson(form[k], type);
			}
			else if (type.Kind == JsonTypeInfoKind.Object)
			{
				// fields for a nested object (address.street=x): it gets only their names, because a type that holds itself
				// lets the client choose the depth, and searching every name at every level took seconds (#253)
				var nested = keys.Where(k => k.StartsWith(name + ".", comparisonType)).ToList();
				if (nested.Count == 0)
				{
					continue;
				}

				if (isDeepest)
				{
					throw new JsonException(null, name, null, null);
				}

				json[property.Name] = ToJson(form, nested, type, name + ".", depth + 1, options);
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
	/// Turn one form field into a JSON value: a collection as an array of its non-empty strings, and
	/// anything else as a string (the form options read numbers, checkboxes and dates from strings).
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

			// a JSON boolean, because a property with its own converter expects one
			_ when (type.Type == typeof(bool) || type.Type == typeof(bool?)) && TextParser.Parse<bool>(values.ToString()) is Some<bool>(var ticked) =>
				JsonValue.Create(ticked),

			// always a JSON string, so a value can never add JSON of its own
			_ =>
				JsonValue.Create(values.ToString())
		};

	[Failure("Form field {Name} is not valid.", Kind = HttpKind.BadRequestName)]
	private static partial Failure InvalidField(string name);

	[Failure("Form fields {Names} are missing.", Kind = HttpKind.BadRequestName)]
	private static partial Failure MissingFields(string names);

	[Failure("Type {Type} has no JSON properties, so it cannot be read from a form.", Kind = HttpKind.InternalServerErrorName)]
	private static partial Failure FormTypeHasNoProperties(Type type);
}
