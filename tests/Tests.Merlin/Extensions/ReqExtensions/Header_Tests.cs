// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Domain;
using Wrap;
using Wrap.Testing;
using static Merlin.Extensions.ReqExtensions_Tests.Helpers;

namespace Merlin.Extensions.ReqExtensions_Tests;

public class Header_Tests
{
	private const string MissingMessage = "Header {Name} is missing.";

	private const string InvalidMessage = "Header {Name} is not a valid {Type}.";

	public class Valid
	{
		[Fact]
		public void Returns_Parsed_Int()
		{
			// Arrange
			var value = Rnd.Int;
			var req = NewReqWithHeaders(("X-Page", $"{value}"));

			// Act
			var result = req.Header<int>("X-Page");

			// Assert
			result.AssertOk(value);
		}

		[Fact]
		public void Returns_String()
		{
			// Arrange
			var value = Rnd.Str;
			var req = NewReqWithHeaders(("X-Name", value));

			// Act
			var result = req.Header<string>("X-Name");

			// Assert
			result.AssertOk(value);
		}

		[Fact]
		public void Returns_Parsed_Guid()
		{
			// Arrange
			var value = Guid.NewGuid();
			var req = NewReqWithHeaders(("X-Request-Id", value.ToString()));

			// Act
			var result = req.Header<Guid>("X-Request-Id");

			// Assert
			result.AssertOk(value);
		}

		[Theory]
		[InlineData("Wed, 21 Oct 2026 07:28:00 GMT")]
		[InlineData("Wednesday, 21-Oct-26 07:28:00 GMT")]   // RFC 850
		[InlineData("Wed Oct 21 07:28:00 2026")]   // asctime
		public void Returns_Parsed_Http_Date(string value)
		{
			// Arrange
			// RFC 9110 has servers read all three forms, always in GMT
			var req = NewReqWithHeaders(("If-Modified-Since", value));

			// Act
			var result = req.Header<DateTimeOffset>("If-Modified-Since");

			// Assert
			result.AssertOk(new DateTimeOffset(2026, 10, 21, 7, 28, 0, TimeSpan.Zero));
		}

		[Fact]
		public void Returns_Http_Date_As_Utc_DateTime()
		{
			// Arrange
			var req = NewReqWithHeaders(("If-Modified-Since", "Wed, 21 Oct 2026 07:28:00 GMT"));

			// Act
			var result = req.Header<DateTime>("If-Modified-Since");

			// Assert
			var value = result.AssertOk();
			Assert.Equal(new DateTime(2026, 10, 21, 7, 28, 0, DateTimeKind.Utc), value);
			Assert.Equal(DateTimeKind.Utc, value.Kind);
		}

		[Fact]
		public void Ignores_Name_Case()
		{
			// Arrange
			var value = Rnd.Int;
			var req = NewReqWithHeaders(("x-page", $"{value}"));

			// Act
			var result = req.Header<int>("X-PAGE");

			// Assert
			result.AssertOk(value);
		}

		[Fact]
		public void Repeated_Header_Joins_Values_With_Comma()
		{
			// Arrange
			// RFC 9110 5.3: repeated lines of a list header mean the same as one line with the values comma-separated
			var req = NewReqWithHeaders(("Accept", "text/html"), ("Accept", "application/json"));

			// Act
			var result = req.Header<string>("Accept");

			// Assert
			result.AssertOk("text/html, application/json");
		}
	}

	[Collection(nameof(DisplayCultureCollection))]
	public class Culture
	{
		[Fact]
		public void Number_Ignores_Current_And_Default_Culture()
		{
			// Arrange
			var req = NewReqWithHeaders(("X-Price", "1.5"));
			using var current = TestCulture.SetCurrent("de-DE");
			using var @default = TestCulture.SetDisplay("de-DE");
			// de-DE reads "." as a group separator
			Assert.Equal(15m, decimal.Parse("1.5", F.DisplayCulture));

			// Act
			var result = req.Header<decimal>("X-Price");

			// Assert
			result.AssertOk(1.5m);
		}
	}

	public class Failures
	{
		[Fact]
		public void Empty_Value_Is_Missing()
		{
			// Arrange
			var req = NewReqWithHeaders(("X-Name", string.Empty));

			// Act
			var result = req.Header<string>("X-Name");

			// Assert
			result.AssertFailure(MissingMessage, "X-Name");
		}

		[Fact]
		public void Missing_Header_Returns_Failure()
		{
			// Arrange
			var name = Rnd.Str;
			var req = NewReqWithHeaders(("X-Other", $"{Rnd.Int}"));

			// Act
			var result = req.Header<int>(name);

			// Assert
			result.AssertFailure(MissingMessage, name);
		}

		[Theory]
		[InlineData("abc")]
		[InlineData("1.5")]
		public void Unparseable_Value_Returns_Failure(string value)
		{
			// Arrange
			var req = NewReqWithHeaders(("X-Page", value));

			// Act
			var result = req.Header<int>("X-Page");

			// Assert
			result.AssertFailure(InvalidMessage, "X-Page", typeof(int));
		}

		[Fact]
		public void Repeated_Header_Is_Parsed_Joined()
		{
			// Arrange
			var req = NewReqWithHeaders(("X-Page", "1"), ("X-Page", "2"));

			// Act
			var result = req.Header<int>("X-Page");

			// Assert
			result.AssertFailure(InvalidMessage, "X-Page", typeof(int));
		}

		[Fact]
		public void Missing_Has_Context()
		{
			// Arrange
			var req = NewReqWithHeaders();

			// Act
			var result = req.Header<int>(Rnd.Str);

			// Assert
			Assert.Equal(ContextOf("HeaderIsMissing"), result.AssertFailure().Context);
		}

		[Fact]
		public void Invalid_Has_Context()
		{
			// Arrange
			var req = NewReqWithHeaders(("X-Page", "abc"));

			// Act
			var result = req.Header<int>("X-Page");

			// Assert
			Assert.Equal(ContextOf("HeaderIsIncorrectType"), result.AssertFailure().Context);
		}

		[Theory]
		[InlineData(null)]
		[InlineData("abc")]
		public void Failure_Has_Kind_Invalid(string? value)
		{
			// Arrange
			var req = value is null ? NewReqWithHeaders() : NewReqWithHeaders(("X-Page", value));

			// Act
			var result = req.Header<int>("X-Page");

			// Assert
			Assert.Equal(HttpKind.BadRequest, result.AssertFailure().Kind);
		}
	}
}
