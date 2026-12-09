// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Globalization;
using Merlin.Domain;
using Wrap.Testing;

namespace Merlin.Routes.Router_Tests;

public partial class Url_Tests
{
	public class Formats
	{
		// writes an int with five digits, which int.TryParse reads back
		private static readonly FormatValue Padded =
			v => v is int i ? i.ToString("D5", CultureInfo.InvariantCulture) : string.Empty;

		[Fact]
		public void Uses_Param_Type_Formatter()
		{
			// Arrange
			var router = new Router();
			router.Types.Add<int>("padded", 50, Padded);
			_ = router.Map("/posts/{id:padded}", "post");

			// Act
			var result = router.Url("post", ("id", 42));

			// Assert
			result.AssertOk("/posts/00042");
		}

		[Fact]
		public void Uses_Param_Type_Formatter_For_Optional_Param()
		{
			// Arrange
			var router = new Router();
			router.Types.Add<int>("padded", 50, Padded);
			_ = router.Map("/posts/{id:padded?}", "post");

			// Act
			var result = router.Url("post", ("id", 42));

			// Assert
			result.AssertOk("/posts/00042");
		}

		[Fact]
		public void Formats_Date_As_Iso()
		{
			// Arrange
			var router = MapOne("/events/{day:dateonly}", "events");

			// Act
			var result = router.Url("events", ("day", new DateOnly(2026, 12, 7)));

			// Assert
			// the culture's short date would be 07/12/2026, which Match does not decode from %2F
			result.AssertOk("/events/2026-12-07");
		}

		[Fact]
		public void Formats_Time_With_Seconds()
		{
			// Arrange
			var router = MapOne("/opens/{at:timeonly}", "opens");

			// Act
			var result = router.Url("opens", ("at", new TimeOnly(10, 30)));

			// Assert
			// the culture's short time would be 10:30, which drops seconds
			result.AssertOk("/opens/10%3A30%3A00");
		}

		[Fact]
		public void Formats_Value_Of_Another_Type_With_ToString()
		{
			// Arrange
			var router = MapOne("/prices/{value:decimal}", "price");

			// Act
			var result = router.Url("price", ("value", 1.5d));

			// Assert
			// a double is not the decimal type's value, so its own ToString is used, then parsed as a decimal
			result.AssertOk("/prices/1.5");
		}

		public static TheoryData<object, string> IsoValues =>
			new()
			{
				{ new DateOnly(2026, 11, 25), "2026-11-25" },
				{ new TimeOnly(10, 30), "10:30:00" },
				{ new TimeOnly(10, 30, 15, 250), "10:30:15.25" },
				{ new DateTimeOffset(2026, 11, 28, 10, 0, 0, TimeSpan.FromHours(2)), "2026-11-28T10:00:00.0000000+02:00" },
				// a DateTime is a clock time, written without a zone so binders read the same clock time back
				{ new DateTime(2026, 11, 28, 10, 0, 0, DateTimeKind.Utc), "2026-11-28T10:00:00" },
				{ new DateTime(2026, 11, 28, 10, 0, 0, DateTimeKind.Local), "2026-11-28T10:00:00" },
				{ new DateTime(2026, 11, 28, 10, 0, 0, 250, DateTimeKind.Unspecified), "2026-11-28T10:00:00.25" }
			};

		[Theory]
		[MemberData(nameof(IsoValues))]
		public void Formats_Query_Date_And_Time_As_Iso(object value, string expected)
		{
			// Arrange
			var router = MapOne("/search", "search");

			// Act
			var result = router.Url("search", ("v", value));

			// Assert
			// a query value has no param type: the invariant short date would be 11/25/2026
			result.AssertOk($"/search?v={Uri.EscapeDataString(expected)}");
		}

		[Theory]
		[MemberData(nameof(IsoValues))]
		public void Formats_Catch_All_Date_And_Time_As_Iso(object value, string expected)
		{
			// Arrange
			var router = MapOne("/files/{path:*}", "files");

			// Act
			var result = router.Url("files", ("path", value));

			// Assert
			// a catch-all has no param type: the invariant short date would be split into 11/25/2026
			result.AssertOk($"/files/{Uri.EscapeDataString(expected)}");
		}
	}

	[Collection(nameof(DefaultCultureCollection))]
	public class Culture
	{
		[Fact]
		public void Param_Ignores_Current_And_Default_Culture()
		{
			// Arrange
			var router = MapOne("/prices/{value:decimal}", "price");
			using var current = TestCulture.SetCurrent("de-DE");
			using var @default = TestCulture.SetDefault("de-DE");

			// Act
			var result = router.Url("price", ("value", 1.5m));

			// Assert
			// de-DE would give 1,5
			result.AssertOk("/prices/1.5");
		}

		[Fact]
		public void Value_Of_Another_Type_Ignores_Current_And_Default_Culture()
		{
			// Arrange
			var router = MapOne("/prices/{value:decimal}", "price");
			using var current = TestCulture.SetCurrent("de-DE");
			using var @default = TestCulture.SetDefault("de-DE");

			// Act
			var result = router.Url("price", ("value", 1.5d));

			// Assert
			result.AssertOk("/prices/1.5");
		}

		[Fact]
		public void Catch_All_Ignores_Current_And_Default_Culture()
		{
			// Arrange
			var router = MapOne("/files/{path:*}", "files");
			using var current = TestCulture.SetCurrent("de-DE");
			using var @default = TestCulture.SetDefault("de-DE");

			// Act
			var result = router.Url("files", ("path", 1.5m));

			// Assert
			result.AssertOk("/files/1.5");
		}

		[Fact]
		public void Query_Ignores_Current_And_Default_Culture()
		{
			// Arrange
			var router = MapOne("/search", "search");
			using var current = TestCulture.SetCurrent("de-DE");
			using var @default = TestCulture.SetDefault("de-DE");

			// Act
			var result = router.Url("search", ("min", 1.5m));

			// Assert
			result.AssertOk("/search?min=1.5");
		}
	}
}
