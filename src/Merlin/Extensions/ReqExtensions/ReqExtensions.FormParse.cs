// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using Merlin.Domain;
using Wrap;
using Wrap.Extensions;

namespace Merlin.Extensions;

public static partial class ReqExtensions
{
	/// <summary>
	/// Parse one form value.
	/// </summary>
	/// <typeparam name="T">Value type.</typeparam>
	/// <param name="name">Field name, for the failure.</param>
	/// <param name="value">Form value.</param>
	/// <returns>The parsed value, or a failure naming the field if it cannot be parsed.</returns>
	private static Result<T> ParseField<T>(string name, string value)
		where T : IParsable<T> =>
		TextParser.Parse<T>(value).ToResult(() => FormFieldIsIncorrectType(name, typeof(T)));

	[Failure("Form field {Name} is not a valid {Type}.", Kind = HttpKind.BadRequestName)]
	private static partial Failure FormFieldIsIncorrectType(string name, Type type);
}
