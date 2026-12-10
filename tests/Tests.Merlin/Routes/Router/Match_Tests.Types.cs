// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Globalization;
using Merlin.Domain;
using Merlin.Routes.Matching;
using Microsoft.Extensions.DependencyInjection;

namespace Merlin.Routes.Router_Tests;

public partial class Match_Tests
{
	public class Types
	{
		// map one route with a typed param, lock, and match a path
		private static RouteMatch MatchOne(string template, string path)
		{
			var router = new Router();
			router.Map(template).Get(NewHandler());
			router.Lock(Sp, new ServiceCollection());
			return router.Match(Method.Get, path);
		}

		private static T Value<T>(RouteMatch result, string name) =>
			Assert.IsType<T>(Assert.IsType<Matched>(result).Values[name]);

		public class DateTime
		{
			[Fact]
			public void Keeps_Offset_As_Sent()
			{
				// Arrange
				var path = "/events/2026-11-28T10:00:00+02:00";

				// Act
				var result = MatchOne("/events/{at:datetime}", path);

				// Assert
				Assert.Equal(new DateTimeOffset(2026, 11, 28, 10, 0, 0, TimeSpan.FromHours(2)), Value<DateTimeOffset>(result, "at"));
			}

			[Theory]
			[InlineData("2026-11-28T10:00:00Z")]
			[InlineData("2026-11-28T10:00:00")]
			public void Utc_Or_No_Offset_Is_Utc(string value)
			{
				// Arrange
				var path = $"/events/{value}";

				// Act
				var result = MatchOne("/events/{at:datetime}", path);

				// Assert
				var at = Value<DateTimeOffset>(result, "at");
				Assert.Equal(TimeSpan.Zero, at.Offset);
				Assert.Equal(new DateTimeOffset(2026, 11, 28, 10, 0, 0, TimeSpan.Zero), at);
			}

			[Fact]
			public void Keeps_Fractional_Seconds()
			{
				// Arrange
				var path = "/events/2026-11-28T10:00:00.1234567Z";

				// Act
				var result = MatchOne("/events/{at:datetime}", path);

				// Assert
				Assert.Equal(1234567, Value<DateTimeOffset>(result, "at").Ticks % TimeSpan.TicksPerSecond);
			}

			[Theory]
			[InlineData("2026-11-28T10:00")]   // <input type="datetime-local"> leaves out zero seconds
			[InlineData("2026-11-28T10:00Z")]
			[InlineData("2026-11-28T10:00:00.0000000Z")]
			public void Accepts_Minutes_With_Or_Without_Seconds_And_Fraction(string value)
			{
				// Arrange
				var path = $"/events/{value}";

				// Act
				var result = MatchOne("/events/{at:datetime}", path);

				// Assert
				Assert.Equal(new DateTimeOffset(2026, 11, 28, 10, 0, 0, TimeSpan.Zero), Value<DateTimeOffset>(result, "at"));
			}

			[Theory]
			[InlineData("2026-11-28T10:00+02:00")]
			[InlineData("2026-11-28T10:00:00+0200")]
			[InlineData("2026-11-28T10:00:00.0000000+02:00")]   // what Url writes
			public void Accepts_Offset_With_Any_Precision(string value)
			{
				// Arrange
				var path = $"/events/{value}";

				// Act
				var result = MatchOne("/events/{at:datetime}", path);

				// Assert
				var at = Value<DateTimeOffset>(result, "at");
				Assert.Equal(TimeSpan.FromHours(2), at.Offset);
				Assert.Equal(new DateTimeOffset(2026, 11, 28, 10, 0, 0, TimeSpan.FromHours(2)), at);
			}

			[Theory]
			[InlineData("2026-11-28 10:00:00")]   // space instead of T
			[InlineData("2026-11-28")]   // a plain date: use dateonly
			[InlineData("10:30")]   // a time on its own would mean a different moment each day
			[InlineData("2026-11-28T10")]   // no minutes
			[InlineData("2026-11-28t10:00:00z")]   // lower case
			public void Does_Not_Match_Other_Forms(string value)
			{
				// Arrange
				var path = $"/events/{value}";

				// Act
				var result = MatchOne("/events/{at:datetime}", path);

				// Assert
				_ = Assert.IsType<NotFound>(result);
			}

			[Theory]
			[InlineData("2026-13-01T10:00:00Z")]
			[InlineData("2026-11-31T10:00:00Z")]
			[InlineData("2026-11-28T25:00:00Z")]
			[InlineData("not-a-date")]
			[InlineData("42")]
			public void Does_Not_Match_Invalid_Value(string value)
			{
				// Arrange
				var path = $"/events/{value}";

				// Act
				var result = MatchOne("/events/{at:datetime}", path);

				// Assert
				_ = Assert.IsType<NotFound>(result);
			}
		}

		public class DateOnly
		{
			[Fact]
			public void Captures_Iso_Date()
			{
				// Arrange
				var path = "/events/2026-11-25";

				// Act
				var result = MatchOne("/events/{day:dateonly}", path);

				// Assert
				Assert.Equal(new System.DateOnly(2026, 11, 25), Value<System.DateOnly>(result, "day"));
			}

			[Theory]
			[InlineData("25-11-2026")]   // en-GB reads this, but URLs are not in a local form
			[InlineData("11-25-2026")]
			[InlineData("2026-11-25T00:00:00")]
			[InlineData("2026-13-01")]
			public void Does_Not_Match_Other_Values(string value)
			{
				// Arrange
				var path = $"/events/{value}";

				// Act
				var result = MatchOne("/events/{day:dateonly}", path);

				// Assert
				_ = Assert.IsType<NotFound>(result);
			}
		}

		public class TimeOnly
		{
			[Theory]
			[InlineData("10:30", 10, 30, 0)]
			[InlineData("10:30:15", 10, 30, 15)]
			[InlineData("00:00", 0, 0, 0)]
			public void Captures_Time(string value, int hour, int minute, int second)
			{
				// Arrange
				var path = $"/opens/{value}";

				// Act
				var result = MatchOne("/opens/{at:timeonly}", path);

				// Assert
				Assert.Equal(new System.TimeOnly(hour, minute, second), Value<System.TimeOnly>(result, "at"));
			}

			[Fact]
			public void Captures_Fractional_Seconds()
			{
				// Arrange
				var path = "/opens/10:30:15.25";

				// Act
				var result = MatchOne("/opens/{at:timeonly}", path);

				// Assert
				Assert.Equal(new System.TimeOnly(10, 30, 15, 250), Value<System.TimeOnly>(result, "at"));
			}

			[Theory]
			[InlineData("2026-11-28")]
			[InlineData("12")]
			[InlineData("25:00")]
			[InlineData("10:60")]
			[InlineData("10:30 PM")]   // not ISO
			[InlineData("10:30 AM")]
			[InlineData("9:30")]   // ISO hours have two digits
			public void Does_Not_Match_Other_Values(string value)
			{
				// Arrange
				var path = $"/opens/{value}";

				// Act
				var result = MatchOne("/opens/{at:timeonly}", path);

				// Assert
				_ = Assert.IsType<NotFound>(result);
			}
		}

		public class Decimals
		{
			[Theory]
			[InlineData("42", "42")]
			[InlineData("1.5", "1.5")]
			[InlineData("-1.5", "-1.5")]
			[InlineData("1,000", "1000")]   // the invariant group separator
			[InlineData("1,000.5", "1000.5")]
			[InlineData("1,5", "15")]   // group sizes are not checked
			public void Captures_Value(string value, string expected)
			{
				// Arrange
				var path = $"/prices/{value}";

				// Act
				var result = MatchOne("/prices/{p:decimal}", path);

				// Assert
				Assert.Equal(decimal.Parse(expected, CultureInfo.InvariantCulture), Value<decimal>(result, "p"));
			}

			[Fact]
			public void Ignores_Current_Culture()
			{
				// Arrange
				var value = "1.5";
				using var culture = TestCulture.SetCurrent("de-DE");
				// de-DE reads "." as a group separator
				Assert.Equal(15m, decimal.Parse(value, CultureInfo.CurrentCulture));

				// Act
				var result = MatchOne("/prices/{p:decimal}", $"/prices/{value}");

				// Assert
				Assert.Equal(1.5m, Value<decimal>(result, "p"));
			}

			[Theory]
			[InlineData("1e5")]   // no exponents
			[InlineData("NaN")]
			[InlineData("79228162514264337593543950336")]   // decimal.MaxValue + 1
			[InlineData("abc")]
			public void Does_Not_Match_Other_Values(string value)
			{
				// Arrange
				var path = $"/prices/{value}";

				// Act
				var result = MatchOne("/prices/{p:decimal}", path);

				// Assert
				_ = Assert.IsType<NotFound>(result);
			}
		}

		public class Doubles
		{
			[Theory]
			[InlineData("42", 42d)]
			[InlineData("1.5", 1.5d)]
			[InlineData("-1.5", -1.5d)]
			[InlineData("1e5", 1e5d)]
			[InlineData("1e300", 1e300d)]
			[InlineData("1,000", 1000d)]   // the invariant group separator
			[InlineData("1,5", 15d)]   // group sizes are not checked
			public void Captures_Value(string value, double expected)
			{
				// Arrange
				var path = $"/points/{value}";

				// Act
				var result = MatchOne("/points/{d:double}", path);

				// Assert
				Assert.Equal(expected, Value<double>(result, "d"));
			}

			[Fact]
			public void Captures_Not_A_Number_And_Infinity_With_Invariant_Symbols()
			{
				// Arrange
				var nan = CultureInfo.InvariantCulture.NumberFormat.NaNSymbol;
				var infinity = CultureInfo.InvariantCulture.NumberFormat.PositiveInfinitySymbol;

				// Act
				var nanResult = MatchOne("/points/{d:double}", $"/points/{nan}");
				var infinityResult = MatchOne("/points/{d:double}", $"/points/{infinity}");

				// Assert
				Assert.True(double.IsNaN(Value<double>(nanResult, "d")));
				Assert.True(double.IsPositiveInfinity(Value<double>(infinityResult, "d")));
			}

			[Fact]
			public void Ignores_Current_Culture()
			{
				// Arrange
				var value = "1.5";
				using var culture = TestCulture.SetCurrent("de-DE");
				// de-DE reads "." as a group separator
				Assert.Equal(15d, double.Parse(value, CultureInfo.CurrentCulture));

				// Act
				var result = MatchOne("/points/{d:double}", $"/points/{value}");

				// Assert
				Assert.Equal(1.5d, Value<double>(result, "d"));
			}

			[Theory]
			[InlineData("1.5.5")]
			[InlineData("abc")]
			public void Does_Not_Match_Other_Values(string value)
			{
				// Arrange
				var path = $"/points/{value}";

				// Act
				var result = MatchOne("/points/{d:double}", path);

				// Assert
				_ = Assert.IsType<NotFound>(result);
			}
		}

		[Collection(nameof(DisplayCultureCollection))]
		public class Ignores_Default_Culture
		{
			[Fact]
			public void Decimal_Uses_Invariant_Separators()
			{
				// Arrange
				using var culture = TestCulture.SetDisplay("de-DE");

				// Act
				var point = MatchOne("/prices/{p:decimal}", "/prices/1.5");
				var comma = MatchOne("/prices/{p:decimal}", "/prices/1,5");

				// Assert
				Assert.Equal(1.5m, Value<decimal>(point, "p"));   // de-DE would read 15
				Assert.Equal(15m, Value<decimal>(comma, "p"));   // "," is the invariant group separator
			}

			[Fact]
			public void Double_Uses_Invariant_Separators()
			{
				// Arrange
				using var culture = TestCulture.SetDisplay("de-DE");

				// Act
				var point = MatchOne("/points/{d:double}", "/points/1.5");
				var comma = MatchOne("/points/{d:double}", "/points/1,5");

				// Assert
				Assert.Equal(1.5d, Value<double>(point, "d"));   // de-DE would read 15
				Assert.Equal(15d, Value<double>(comma, "d"));   // "," is the invariant group separator
			}

			[Fact]
			public void DateOnly_Reads_Iso_Date()
			{
				// Arrange
				using var current = TestCulture.SetCurrent("en-US");
				using var @default = TestCulture.SetDisplay("de-DE");

				// Act
				var result = MatchOne("/events/{day:dateonly}", "/events/2026-11-25");

				// Assert
				Assert.Equal(new System.DateOnly(2026, 11, 25), Value<System.DateOnly>(result, "day"));
			}
		}

		public class Dates_Side_By_Side
		{
			[Theory]
			[InlineData(true)]
			[InlineData(false)]
			public void Date_Goes_To_DateOnly_And_Timestamp_To_DateTime_In_Any_Order(bool dateOnlyFirst)
			{
				// Arrange
				var router = new Router();
				var day = NewHandler();
				var at = NewHandler();
				if (dateOnlyFirst)
				{
					router.Map("/events/{day:dateonly}").Get(day);
					router.Map("/events/{at:datetime}").Get(at);
				}
				else
				{
					router.Map("/events/{at:datetime}").Get(at);
					router.Map("/events/{day:dateonly}").Get(day);
				}

				router.Lock(Sp, new ServiceCollection());

				// Act
				var date = router.Match(Method.Get, "/events/2026-11-28");
				var timestamp = router.Match(Method.Get, "/events/2026-11-28T10:00:00Z");

				// Assert
				Assert.Same(day, Assert.IsType<Matched>(date).Handler.Value);
				Assert.Same(at, Assert.IsType<Matched>(timestamp).Handler.Value);
			}
		}
	}
}
