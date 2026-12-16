// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Merlin.Domain;
using Microsoft.AspNetCore.Http;
using Wrap;
using Wrap.Extensions;

namespace Merlin.Extensions;

public static partial class ReqExtensions
{
	/// <summary>
	/// Get a required form field, parsed as <typeparamref name="T"/>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The type does not need registering for JSON. Values parse with the invariant culture, as
	/// <see cref="Query{T}(Req, string)"/> parses them, which accepts some text that <see cref="Form{T}(Req)"/> does not
	/// (e.g. spaces around a number, or <c>12/16/2026</c> as a date). A repeated field uses the first value (use
	/// <see cref="FormAll{T}(Req, string)"/> for every value), and an empty field is missing.
	/// </para>
	/// <para>
	/// A <see langword="bool"/> is read as a checkbox: <c>on</c>, <c>true</c> and <c>1</c> are <see langword="true"/>,
	/// <c>off</c>, <c>false</c> and <c>0</c> are <see langword="false"/>, and case is ignored. A browser sends nothing
	/// for an unticked checkbox, so it is missing: use <see cref="FormOrNone{T}(Req, string)"/> unless it must be ticked.
	/// </para>
	/// </remarks>
	/// <typeparam name="T">Value type.</typeparam>
	/// <param name="this">Request.</param>
	/// <param name="name">Field name (case is ignored).</param>
	/// <returns>
	/// The parsed value; a <see cref="HttpKind.BadRequest"/> failure if the field is missing or empty, or its value
	/// cannot be parsed; or a failure if the body is not a form or cannot be read (e.g. it breaks one of the server's
	/// form or body size limits).
	/// </returns>
	public static async Task<Result<T>> Form<T>(this Req @this, string name)
		where T : IParsable<T> =>
		await FormOrNone<T>(@this, name) switch
		{
			Ok<Maybe<T>>(Some<T>(var v)) =>
				v,

			Ok<Maybe<T>>(None) =>
				FormFieldIsMissing(name),

			Failure f =>
				f
		};

	[Failure("Form field {Name} is missing.", Kind = HttpKind.BadRequestName)]
	private static partial Failure FormFieldIsMissing(string name);

	[Failure("Form field {Name} is not a valid {Type}.", Kind = HttpKind.BadRequestName)]
	private static partial Failure FormFieldIsIncorrectType(string name, Type type);

	/// <summary>
	/// Get an optional form field, parsed as <typeparamref name="T"/>.
	/// </summary>
	/// <remarks>
	/// Values parse as they do for <see cref="Form{T}(Req, string)"/>, checkboxes included. A repeated field uses the
	/// first value (use <see cref="FormAll{T}(Req, string)"/> for every value), and an empty field is missing.
	/// </remarks>
	/// <typeparam name="T">Value type.</typeparam>
	/// <param name="this">Request.</param>
	/// <param name="name">Field name (case is ignored).</param>
	/// <returns>
	/// Some value; None if the field is missing (as an unticked checkbox is) or empty; a
	/// <see cref="HttpKind.BadRequest"/> failure if its value cannot be parsed; or a failure if the body is not a form
	/// or cannot be read (e.g. it breaks one of the server's form or body size limits).
	/// </returns>
	public static Task<Result<Maybe<T>>> FormOrNone<T>(this Req @this, string name)
		where T : IParsable<T> =>
		ReadForm(@this).BindAsync(form => form[name] switch
		{
			[{ Length: > 0 } value, ..] =>
				ParseField<T>(name, value).Map(x => M.Wrap(x)),

			_ =>
				default(Maybe<T>)
		});

	/// <summary>
	/// Get every value of a form field, parsed as <typeparamref name="T"/>.
	/// </summary>
	/// <remarks>
	/// Values parse as they do for <see cref="Form{T}(Req, string)"/>, checkboxes included, and keep their order in the
	/// form, duplicates included. An empty value is skipped. Unlike <see cref="QueryAll{T}(Req, string)"/>, a value that
	/// cannot be parsed is a failure, not skipped.
	/// </remarks>
	/// <typeparam name="T">Value type.</typeparam>
	/// <param name="this">Request.</param>
	/// <param name="name">Field name (case is ignored).</param>
	/// <returns>
	/// Every value, in order; an empty list if the field is missing or has only empty values; a
	/// <see cref="HttpKind.BadRequest"/> failure if any value cannot be parsed; or a failure if the body is not a form
	/// or cannot be read (e.g. it breaks one of the server's form or body size limits).
	/// </returns>
	public static Task<Result<ImmutableArray<T>>> FormAll<T>(this Req @this, string name)
		where T : IParsable<T> =>
		ReadForm(@this).BindAsync(form => form[name]
			.OfType<string>()
			.Where(value => value.Length > 0)
			.Select(value => ParseField<T>(name, value))
			.Collect()
			.Map(x => x.ToImmutableArray())
		);

	/// <summary>
	/// Parse one form value: a <see langword="bool"/> as a checkbox, and anything else with the invariant culture.
	/// </summary>
	/// <typeparam name="T">Value type.</typeparam>
	/// <param name="name">Field name, for the failure.</param>
	/// <param name="value">Form value.</param>
	/// <returns>The parsed value, or a failure naming the field if it cannot be parsed.</returns>
	private static Result<T> ParseField<T>(string name, string value)
		where T : IParsable<T>
	{
		var parsed = typeof(T) == typeof(bool)
			? ParseCheckbox(value).Bind(x => x is T t ? M.Wrap(t) : M.None)
			: M.Parse<T>(value, CultureInfo.InvariantCulture);

		return parsed.ToResult(() => FormFieldIsIncorrectType(name, typeof(T)));
	}

	/// <summary>
	/// Parse a checkbox value, ignoring case.
	/// </summary>
	/// <param name="value">Form value.</param>
	/// <returns>True or false, or None if it is not a checkbox value.</returns>
	private static Maybe<bool> ParseCheckbox(string value) =>
		Checked.Contains(value, StringComparer.OrdinalIgnoreCase) switch
		{
			true =>
				true,

			false when Unchecked.Contains(value, StringComparer.OrdinalIgnoreCase) =>
				false,

			false =>
				M.None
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

	/// <summary>
	/// Read the request body as a form. ASP.NET keeps the form it has read, so several binders can share one body.
	/// </summary>
	/// <param name="this">Request.</param>
	/// <returns>
	/// The form, or a failure if the body is not a form or cannot be read (e.g. it breaks one of the server's form or
	/// body size limits).
	/// </returns>
	private static async Task<Result<IFormCollection>> ReadForm(Req @this)
	{
		// check content type to support various valid options for Form content
		if (!@this.HasFormContentType)
		{
			return RequestIsNotAForm();
		}

		try
		{
			return R.Wrap(await @this.ReadFormAsync());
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

	[Failure("Request body is not a form.", Kind = HttpKind.UnsupportedMediaTypeName)]
	private static partial Failure RequestIsNotAForm();

	[Failure("Request body could not be read.", Kind = HttpKind.BadRequestName)]
	private static partial Failure FormBodyIsNotReadable();

	[Failure("Request body is too large.", Kind = HttpKind.PayloadTooLargeName)]
	private static partial Failure FormBodyIsTooLarge();
}
