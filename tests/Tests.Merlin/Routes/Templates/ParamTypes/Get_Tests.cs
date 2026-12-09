// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace Merlin.Routes.Templates.ParamTypes_Tests;

public class Get_Tests
{
	[Theory]
	[InlineData("int", typeof(int), 10)]
	[InlineData("long", typeof(long), 20)]
	[InlineData("decimal", typeof(decimal), 30)]
	[InlineData("double", typeof(double), 40)]
	[InlineData("guid", typeof(Guid), 10)]
	[InlineData("bool", typeof(bool), 10)]
	[InlineData("dateonly", typeof(DateOnly), 10)]
	[InlineData("timeonly", typeof(TimeOnly), 10)]
	[InlineData("datetime", typeof(DateTimeOffset), 20)]
	[InlineData("string", typeof(string), 100)]
	public void Returns_Built_In_Type(string name, Type type, int priority)
	{
		// Arrange
		var types = new ParamTypes();

		// Act
		var result = types.Get(name);

		// Assert
		Assert.Equal(name, result.Name);
		Assert.Equal(type, result.Type);
		Assert.Equal(priority, result.Priority);
	}

	[Fact]
	public void Ignores_Case()
	{
		// Arrange
		var types = new ParamTypes();

		// Act
		var result = types.Get("GuId");

		// Assert
		Assert.Equal(typeof(Guid), result.Type);
	}

	[Fact]
	public void Unknown_Name_Throws()
	{
		// Arrange
		var types = new ParamTypes();
		var name = Rnd.Str;

		// Act
		var result = Record.Exception(() => types.Get(name));

		// Assert
		var ex = Assert.IsType<InvalidOperationException>(result);
		Assert.Contains(name, ex.Message);
	}

	public static TheoryData<string, object, string> Formats =>
		new()
		{
			{ "int", -42, "-42" },
			{ "long", 5_000_000_000L, "5000000000" },
			{ "decimal", 1234.5m, "1234.5" },
			{ "double", 2.5d, "2.5" },
			{ "guid", new Guid("0f8fad5b-d9cb-469f-a165-70867728950e"), "0f8fad5b-d9cb-469f-a165-70867728950e" },
			{ "bool", true, "True" },
			{ "dateonly", new DateOnly(2026, 12, 7), "2026-12-07" },
			{ "timeonly", new TimeOnly(10, 30), "10:30:00" },
			{ "timeonly", new TimeOnly(10, 30, 15, 250), "10:30:15.25" },
			{ "datetime", new DateTimeOffset(2026, 11, 28, 10, 0, 0, TimeSpan.FromHours(2)), "2026-11-28T10:00:00.0000000+02:00" },
			{ "datetime", new DateTimeOffset(2026, 11, 28, 10, 0, 0, TimeSpan.Zero), "2026-11-28T10:00:00.0000000+00:00" },
			{ "string", "a b", "a b" }
		};

	[Theory]
	[MemberData(nameof(Formats))]
	public void Built_In_Type_Formats_Value(string name, object value, string expected)
	{
		// Arrange
		var type = new ParamTypes().Get(name);

		// Act
		var result = type.FormatValue(value);

		// Assert
		Assert.Equal(expected, result);
	}

	[Theory]
	[MemberData(nameof(Formats))]
	public void Built_In_Type_Parses_What_It_Formats(string name, object value, string _)
	{
		// Arrange
		var type = new ParamTypes().Get(name);

		// Act
		var ok = type.TryParse(type.FormatValue(value), out var result);

		// Assert
		Assert.True(ok);
		Assert.Equal(value, result);
	}

	[Theory]
	[InlineData("25-11-2026")]
	[InlineData("25/11/2026")]
	[InlineData("11/25/2026")]
	[InlineData("2026/11/25")]
	[InlineData("25 November 2026")]
	[InlineData("2026-11-25T00:00:00")]
	public void DateOnly_Parses_Only_Iso_Dates(string value)
	{
		// Arrange
		var type = new ParamTypes().Get("dateonly");

		// Act
		var result = type.TryParse(value, out _);

		// Assert
		Assert.False(result);
	}

	[Collection(nameof(DefaultCultureCollection))]
	public class Culture
	{
		[Theory]
		[MemberData(nameof(Formats), MemberType = typeof(Get_Tests))]
		public void Built_In_Type_Formats_And_Parses_Ignoring_Current_And_Default_Culture(string name, object value, string expected)
		{
			// Arrange
			var type = new ParamTypes().Get(name);
			using var current = TestCulture.SetCurrent("de-DE");
			using var @default = TestCulture.SetDefault("de-DE");

			// Act
			var formatted = type.FormatValue(value);
			var ok = type.TryParse(formatted, out var parsed);

			// Assert
			Assert.Equal(expected, formatted);
			Assert.True(ok);
			Assert.Equal(value, parsed);
		}
	}
}
