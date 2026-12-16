// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.Globalization;
using System.Linq;
using Merlin.Domain;
using Wrap;
using Wrap.Extensions;

namespace Merlin.Extensions;

public static partial class ReqExtensions
{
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

	[Failure("Form field {Name} is not a valid {Type}.", Kind = HttpKind.BadRequestName)]
	private static partial Failure FormFieldIsIncorrectType(string name, Type type);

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
}
