// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Merlin.Domain;
using Microsoft.AspNetCore.Http;
using Wrap;
using Wrap.Extensions;

namespace Merlin;

public static partial class ReqExtensions
{
	/// <summary>
	/// Get a required form field, parsed as <typeparamref name="T"/>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The type does not need registering for JSON. Values parse by the same rules as <see cref="Query{T}(Req, string)"/>
	/// and <see cref="Form{T}(Req)"/>. A repeated field uses the first value (use
	/// <see cref="FormAll{T}(Req, string)"/> for every value), and an empty field is missing.
	/// </para>
	/// <para>
	/// A <see langword="bool"/> is read as a checkbox: <c>on</c>, <c>true</c> and <c>1</c> are <see langword="true"/>,
	/// <c>off</c>, <c>false</c> and <c>0</c> are <see langword="false"/>, and case is ignored. A browser sends nothing
	/// for an unticked checkbox, so a missing or empty field is <see langword="false"/> too, and so is a mistyped name:
	/// use <see cref="FormOrNone{T}(Req, string)"/> to tell a field that was not sent from one that is false.
	/// </para>
	/// </remarks>
	/// <typeparam name="T">Value type.</typeparam>
	/// <param name="this">Request.</param>
	/// <param name="name">Field name (case is ignored).</param>
	/// <returns>
	/// The parsed value; <see langword="false"/> if a <see langword="bool"/> field is missing or empty; a
	/// <see cref="HttpKind.BadRequest"/> failure if any other field is missing or empty, or a value cannot be parsed; or
	/// a failure if the body is not a form or cannot be read (e.g. it breaks one of the server's form or body size
	/// limits).
	/// </returns>
	public static async Task<Result<T>> Form<T>(this Req @this, string name)
		where T : IParsable<T> =>
		await FormOrNone<T>(@this, name) switch
		{
			Ok<Maybe<T>>(Some<T>(var v)) =>
				v,

			// checkbox missing means it is unchecked, not an error
			// so None when T is bool needs to return false - i.e. default(bool)
			Ok<Maybe<T>>(None) when default(bool) is T checkboxIsFalse =>
				checkboxIsFalse,

			Ok<Maybe<T>>(None) =>
				FormFieldIsMissing(name),

			Failure f =>
				f
		};

	[Failure("Form field {Name} is missing.", Kind = HttpKind.BadRequestName)]
	private static partial Failure FormFieldIsMissing(string name);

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
		Form(@this).BindAsync(form => form[name] switch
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
		Form(@this).BindAsync(form => form[name]
			.OfType<string>()
			.Where(value => value.Length > 0)
			.Select(value => ParseField<T>(name, value))
			.Collect()
			.Map(x => x.ToImmutableArray())
		);

	/// <summary>
	/// Read every field of a form as it was sent, e.g. to show a form again with what was typed in it.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Nothing is parsed, and every value is kept, including the empty ones that the other form binders leave out. Case
	/// is ignored in field names. Uploaded files are in <see cref="IFormCollection.Files"/>.
	/// </para>
	/// <para>
	/// The body is read once and kept, so this and the other form binders can be used on the same request.
	/// </para>
	/// </remarks>
	/// <param name="this">Request.</param>
	/// <returns>
	/// The form, or a failure if the body is not a form or cannot be read (e.g. it is cut short, or breaks one of the
	/// server's form or body size limits).
	/// </returns>
	public static async Task<Result<IFormCollection>> Form(this Req @this)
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
