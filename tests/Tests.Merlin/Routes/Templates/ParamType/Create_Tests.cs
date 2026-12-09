// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Diagnostics.CodeAnalysis;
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

	[Fact]
	public void FormatValue_Without_Formatter_Uses_ToString()
	{
		// Arrange
		var type = ParamType.Create<decimal>(Rnd.Str, Rnd.Int);

		// Act
		var result = type.FormatValue(1.5m);

		// Assert
		Assert.Equal("1.5", result);
	}

	[Fact]
	public void FormatValue_Without_Formatter_Uses_ToString_When_Value_Is_Not_Formattable()
	{
		// Arrange
		var type = ParamType.Create<SpanOnly>(Rnd.Str, Rnd.Int);
		var value = new SpanOnly(Rnd.Str);

		// Act
		var result = type.FormatValue(value);

		// Assert
		Assert.Equal(value.ToString(), result);
	}

	[Fact]
	public void FormatValue_Without_Formatter_Writes_Dates_As_Iso_And_Parses_Them()
	{
		// Arrange
		// e.g. an app's own name for a date type: types.Add<DateOnly>("day")
		var type = ParamType.Create<DateOnly>(Rnd.Str, Rnd.Int);
		var value = new DateOnly(2026, 11, 25);

		// Act
		var formatted = type.FormatValue(value);
		var ok = type.TryParse(formatted, out var parsed);

		// Assert
		Assert.Equal("2026-11-25", formatted);
		Assert.True(ok);
		Assert.Equal(value, parsed);
	}

	[Fact]
	public void FormatValue_Uses_Given_Formatter()
	{
		// Arrange
		var formatted = Rnd.Str;
		var type = ParamType.Create<int>(Rnd.Str, Rnd.Int, _ => formatted);

		// Act
		var result = type.FormatValue(Rnd.Int);

		// Assert
		Assert.Equal(formatted, result);
	}

	[Collection(nameof(DefaultCultureCollection))]
	public class Culture
	{
		[Fact]
		public void TryParse_Ignores_Current_And_Default_Culture()
		{
			// Arrange
			var type = ParamType.Create<decimal>(Rnd.Str, Rnd.Int);
			using var current = TestCulture.SetCurrent("de-DE");
			using var @default = TestCulture.SetDefault("de-DE");
			// de-DE reads "." as a group separator
			Assert.Equal(15m, decimal.Parse("1.5", F.DefaultCulture));

			// Act
			var result = type.TryParse("1.5", out var parsed);

			// Assert
			Assert.True(result);
			Assert.Equal(1.5m, parsed);
		}

		[Fact]
		public void FormatValue_Without_Formatter_Ignores_Current_And_Default_Culture()
		{
			// Arrange
			var type = ParamType.Create<decimal>(Rnd.Str, Rnd.Int);
			using var current = TestCulture.SetCurrent("de-DE");
			using var @default = TestCulture.SetDefault("de-DE");
			// de-DE writes 1,5
			Assert.Equal("1,5", 1.5m.ToString(F.DefaultCulture));

			// Act
			var result = type.FormatValue(1.5m);

			// Assert
			Assert.Equal("1.5", result);
		}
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
