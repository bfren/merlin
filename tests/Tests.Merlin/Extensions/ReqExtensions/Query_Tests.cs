// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Domain;
using Wrap;
using Wrap.Testing;
using static Merlin.Extensions.ReqExtensions_Tests.Helpers;

namespace Merlin.Extensions.ReqExtensions_Tests;

public class Query_Tests
{
	private const string MissingMessage = "Query value {Name} is missing.";

	private const string InvalidMessage = "Query value {Name} is not a valid {Type}.";

	public class Valid
	{
		[Fact]
		public void Returns_Parsed_Int()
		{
			// Arrange
			var value = Rnd.Int;
			var req = NewReq(query: $"?page={value}");

			// Act
			var result = req.Query<int>("page");

			// Assert
			result.AssertOk(value);
		}

		[Fact]
		public void Returns_String()
		{
			// Arrange
			var value = Rnd.Str;
			var req = NewReq(query: $"?q={value}");

			// Act
			var result = req.Query<string>("q");

			// Assert
			result.AssertOk(value);
		}

		[Fact]
		public void Returns_Parsed_Guid()
		{
			// Arrange
			var value = Guid.NewGuid();
			var req = NewReq(query: $"?id={value}");

			// Act
			var result = req.Query<Guid>("id");

			// Assert
			result.AssertOk(value);
		}

		[Theory]
		[InlineData("true", true)]
		[InlineData("False", false)]
		public void Returns_Parsed_Bool(string input, bool expected)
		{
			// Arrange
			var req = NewReq(query: $"?draft={input}");

			// Act
			var result = req.Query<bool>("draft");

			// Assert
			result.AssertOk(expected);
		}

		[Fact]
		public void Returns_Parsed_Iso_Date()
		{
			// Arrange
			// <input type="date"> sends yyyy-mm-dd whatever the user's locale
			var req = NewReq(query: "?from=2026-11-25");

			// Act
			var result = req.Query<DateOnly>("from");

			// Assert
			result.AssertOk(new DateOnly(2026, 11, 25));
		}

		[Fact]
		public void Decodes_Value()
		{
			// Arrange
			var req = NewReq(query: "?name=Ben%20Green");

			// Act
			var result = req.Query<string>("name");

			// Assert
			result.AssertOk("Ben Green");
		}

		[Fact]
		public void Ignores_Key_Case()
		{
			// Arrange
			var value = Rnd.Int;
			var req = NewReq(query: $"?Page={value}");

			// Act
			var result = req.Query<int>("page");

			// Assert
			result.AssertOk(value);
		}

		// as MVC does; minimal APIs join the values with a comma instead, so a repeated number is a 400
		[Fact]
		public void Repeated_Key_Uses_First_Value()
		{
			// Arrange
			var req = NewReq(query: "?page=1&page=2&tag=a&tag=b");

			// Act
			var page = req.Query<int>("page");
			var tag = req.Query<string>("tag");

			// Assert
			page.AssertOk(1);
			tag.AssertOk("a");
		}
	}

	[Collection(nameof(DisplayCultureCollection))]
	public class Culture
	{
		[Fact]
		public void Number_Ignores_Current_And_Default_Culture()
		{
			// Arrange
			// <input type="number"> sends a "." decimal point whatever the user's locale
			var req = NewReq(query: "?price=1.5");
			using var current = TestCulture.SetCurrent("de-DE");
			using var @default = TestCulture.SetDisplay("de-DE");
			// de-DE reads "." as a group separator
			Assert.Equal(15m, decimal.Parse("1.5", F.DisplayCulture));

			// Act
			var result = req.Query<decimal>("price");

			// Assert
			result.AssertOk(1.5m);
		}

		[Fact]
		public void Date_Ignores_Current_And_Default_Culture()
		{
			// Arrange
			var input = "25/11/2026";
			var req = NewReq(query: $"?from={Uri.EscapeDataString(input)}");
			using var current = TestCulture.SetCurrent("en-GB");
			using var @default = TestCulture.SetDisplay("en-GB");
			// en-GB reads it as 25 November
			Assert.True(DateOnly.TryParse(input, F.DisplayCulture, out _));

			// Act
			var result = req.Query<DateOnly>("from");

			// Assert
			result.AssertFailure(InvalidMessage, "from", typeof(DateOnly));
		}
	}

	public class Failures
	{
		[Theory]
		[InlineData("?q=")]
		[InlineData("?q")]
		public void Empty_Value_Is_Missing(string query)
		{
			// Arrange
			// a GET form sends every field, so an empty value means the field was left blank
			var req = NewReq(query: query);

			// Act
			var result = req.Query<string>("q");

			// Assert
			result.AssertFailure(MissingMessage, "q");
		}

		[Fact]
		public void Missing_Key_Returns_Failure()
		{
			// Arrange
			var name = Rnd.Str;
			var req = NewReq(query: $"?other={Rnd.Int}");

			// Act
			var result = req.Query<int>(name);

			// Assert
			result.AssertFailure(MissingMessage, name);
		}

		[Fact]
		public void Missing_Query_String_Returns_Failure()
		{
			// Arrange
			var req = NewReq();

			// Act
			var result = req.Query<string>("q");

			// Assert
			result.AssertFailure(MissingMessage, "q");
		}

		[Theory]
		[InlineData("?page=abc")]
		[InlineData("?page=1.5")]
		public void Unparseable_Value_Returns_Failure(string query)
		{
			// Arrange
			var req = NewReq(query: query);

			// Act
			var result = req.Query<int>("page");

			// Assert
			result.AssertFailure(InvalidMessage, "page", typeof(int));
		}

		[Fact]
		public void Missing_Has_Context()
		{
			// Arrange
			var req = NewReq();

			// Act
			var result = req.Query<int>(Rnd.Str);

			// Assert
			Assert.Equal(ContextOf("QueryValueIsMissing"), result.AssertFailure().Context);
		}

		[Fact]
		public void Invalid_Has_Context()
		{
			// Arrange
			var req = NewReq(query: "?page=abc");

			// Act
			var result = req.Query<int>("page");

			// Assert
			Assert.Equal(ContextOf("QueryValueIsIncorrectType"), result.AssertFailure().Context);
		}

		[Theory]
		[InlineData("")]
		[InlineData("?page=abc")]
		public void Failure_Has_Kind_Invalid(string query)
		{
			// Arrange
			var req = NewReq(query: query);

			// Act
			var result = req.Query<int>("page");

			// Assert
			Assert.Equal(HttpKind.BadRequest, result.AssertFailure().Kind);
		}
	}
}
