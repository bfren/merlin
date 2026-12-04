// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Wrap;

namespace Merlin.Routes.Templates.ParamType_Tests;

public class Create_Tests
{
	[Fact]
	public void Sets_Name_Type_And_Priority()
	{
		// Arrange
		var name = Rnd.Str;
		var priority = Rnd.Int;

		// Act
		var result = ParamType.Create<int>(name, priority);

		// Assert
		Assert.Equal(name, result.Name);
		Assert.Equal(typeof(int), result.Type);
		Assert.Equal(priority, result.Priority);
	}

	[Fact]
	public void TryParse_Returns_Parsed_Value()
	{
		// Arrange
		var type = ParamType.Create<int>(Rnd.Str, Rnd.Int);
		var value = Rnd.Int;

		// Act
		var result = type.TryParse(value.ToString(), out var parsed);

		// Assert
		Assert.True(result);
		Assert.Equal(value, Assert.IsType<int>(parsed));
	}

	[Fact]
	public void TryParse_Returns_False_And_Null_When_Invalid()
	{
		// Arrange
		var type = ParamType.Create<int>(Rnd.Str, Rnd.Int);

		// Act
		var result = type.TryParse("abc", out var parsed);

		// Assert
		Assert.False(result);
		Assert.Null(parsed);
	}

	[Fact]
	public void TryParse_Uses_Default_Culture()
	{
		// Arrange
		var type = ParamType.Create<DateOnly>(Rnd.Str, Rnd.Int);
		var date = new DateOnly(2026, 11, 25);
		var input = date.ToString(F.DefaultCulture);
		using var culture = TestCulture.SetCurrent("en-US");
		// only the default culture can read it (en-GB writes 25/11/2026)
		Assert.False(DateOnly.TryParse(input, CultureInfo.InvariantCulture, out _));
		Assert.False(DateOnly.TryParse(input, CultureInfo.CurrentCulture, out _));

		// Act
		var result = type.TryParse(input, out var parsed);

		// Assert
		Assert.True(result);
		Assert.Equal(date, parsed);
	}

	[Fact]
	public void TryParse_Parses_The_Span()
	{
		// Arrange
		var type = ParamType.Create<SpanOnly>(Rnd.Str, Rnd.Int);
		var value = Rnd.Str;

		// Act
		var result = type.TryParse(value, out var parsed);

		// Assert
		Assert.True(result);
		Assert.Equal(value, Assert.IsType<SpanOnly>(parsed).Value);
	}

	/// <summary>
	/// Parses from a span but never from a string, so a param type that parses a substring fails.
	/// </summary>
	public sealed record class SpanOnly(string Value) : ISpanParsable<SpanOnly>
	{
		public static SpanOnly Parse(string s, IFormatProvider? provider) =>
			throw new FormatException();

		public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, [MaybeNullWhen(false)] out SpanOnly result)
		{
			result = null;
			return false;
		}

		public static SpanOnly Parse(ReadOnlySpan<char> s, IFormatProvider? provider) =>
			new(s.ToString());

		public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider? provider, [MaybeNullWhen(false)] out SpanOnly result)
		{
			result = new(s.ToString());
			return true;
		}
	}
}
