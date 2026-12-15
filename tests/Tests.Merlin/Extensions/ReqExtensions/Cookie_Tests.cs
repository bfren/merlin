// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Domain;
using Wrap;
using Wrap.Testing;
using static Merlin.Extensions.ReqExtensions_Tests.Helpers;

namespace Merlin.Extensions.ReqExtensions_Tests;

public class Cookie_Tests
{
	private const string MissingMessage = "Cookie {Name} is missing.";

	private const string InvalidMessage = "Cookie {Name} is not a valid {Type}.";

	public class Valid
	{
		[Fact]
		public void Returns_Parsed_Int()
		{
			// Arrange
			var value = Rnd.Int;
			var req = NewReqWithHeaders(("Cookie", $"page={value}"));

			// Act
			var result = req.Cookie<int>("page");

			// Assert
			result.AssertOk(value);
		}

		[Fact]
		public void Returns_String()
		{
			// Arrange
			var value = Rnd.Str;
			var req = NewReqWithHeaders(("Cookie", $"name={value}"));

			// Act
			var result = req.Cookie<string>("name");

			// Assert
			result.AssertOk(value);
		}

		[Fact]
		public void Returns_Parsed_Guid()
		{
			// Arrange
			var value = Guid.NewGuid();
			var req = NewReqWithHeaders(("Cookie", $"session={value}"));

			// Act
			var result = req.Cookie<Guid>("session");

			// Assert
			result.AssertOk(value);
		}

		[Fact]
		public void Finds_Cookie_Among_Others()
		{
			// Arrange
			var value = Rnd.Str;
			var req = NewReqWithHeaders(("Cookie", $"a={Rnd.Int}; name={value}; b={Rnd.Int}"));

			// Act
			var result = req.Cookie<string>("name");

			// Assert
			result.AssertOk(value);
		}

		[Fact]
		public void Decodes_Value()
		{
			// Arrange
			var req = NewReqWithHeaders(("Cookie", "name=Ben%20Green"));

			// Act
			var result = req.Cookie<string>("name");

			// Assert
			result.AssertOk("Ben Green");
		}

		[Fact]
		public void Ignores_Name_Case()
		{
			// Arrange
			// ASP.NET's cookie collection ignores case, although RFC 6265 names are case-sensitive
			var value = Rnd.Int;
			var req = NewReqWithHeaders(("Cookie", $"page={value}"));

			// Act
			var result = req.Cookie<int>("PAGE");

			// Assert
			result.AssertOk(value);
		}
	}

	[Collection(nameof(DisplayCultureCollection))]
	public class Culture
	{
		[Fact]
		public void Number_Ignores_Current_And_Default_Culture()
		{
			// Arrange
			var req = NewReqWithHeaders(("Cookie", "price=1.5"));
			using var current = TestCulture.SetCurrent("de-DE");
			using var @default = TestCulture.SetDisplay("de-DE");
			// de-DE reads "." as a group separator
			Assert.Equal(15m, decimal.Parse("1.5", F.DisplayCulture));

			// Act
			var result = req.Cookie<decimal>("price");

			// Assert
			result.AssertOk(1.5m);
		}
	}

	public class Failures
	{
		[Fact]
		public void Missing_Cookie_Returns_Failure()
		{
			// Arrange
			var name = Rnd.Str;
			var req = NewReqWithHeaders(("Cookie", $"other={Rnd.Int}"));

			// Act
			var result = req.Cookie<int>(name);

			// Assert
			result.AssertFailure(MissingMessage, name);
		}

		[Fact]
		public void No_Cookie_Header_Returns_Failure()
		{
			// Arrange
			var req = NewReqWithHeaders();

			// Act
			var result = req.Cookie<string>("name");

			// Assert
			result.AssertFailure(MissingMessage, "name");
		}

		[Fact]
		public void Empty_Value_Is_Missing()
		{
			// Arrange
			// ASP.NET's cookie parser drops a cookie with no value
			var req = NewReqWithHeaders(("Cookie", "name="));

			// Act
			var result = req.Cookie<string>("name");

			// Assert
			result.AssertFailure(MissingMessage, "name");
		}

		[Theory]
		[InlineData("abc")]
		[InlineData("1.5")]
		public void Unparseable_Value_Returns_Failure(string value)
		{
			// Arrange
			var req = NewReqWithHeaders(("Cookie", $"page={value}"));

			// Act
			var result = req.Cookie<int>("page");

			// Assert
			result.AssertFailure(InvalidMessage, "page", typeof(int));
		}

		[Fact]
		public void Missing_Has_Context()
		{
			// Arrange
			var req = NewReqWithHeaders();

			// Act
			var result = req.Cookie<int>(Rnd.Str);

			// Assert
			Assert.Equal(ContextOf("CookieIsMissing"), result.AssertFailure().Context);
		}

		[Fact]
		public void Invalid_Has_Context()
		{
			// Arrange
			var req = NewReqWithHeaders(("Cookie", "page=abc"));

			// Act
			var result = req.Cookie<int>("page");

			// Assert
			Assert.Equal(ContextOf("CookieIsIncorrectType"), result.AssertFailure().Context);
		}

		[Theory]
		[InlineData(null)]
		[InlineData("page=abc")]
		public void Failure_Has_Kind_Invalid(string? cookie)
		{
			// Arrange
			var req = cookie is null ? NewReqWithHeaders() : NewReqWithHeaders(("Cookie", cookie));

			// Act
			var result = req.Cookie<int>("page");

			// Assert
			Assert.Equal(HttpKind.BadRequest, result.AssertFailure().Kind);
		}
	}
}
