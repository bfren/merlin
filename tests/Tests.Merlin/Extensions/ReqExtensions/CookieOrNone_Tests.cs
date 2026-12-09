// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Wrap;
using Wrap.Testing;
using static Merlin.Extensions.ReqExtensions_Tests.Helpers;

namespace Merlin.Extensions.ReqExtensions_Tests;

public class CookieOrNone_Tests
{
	private const string Message = "Cookie {Name} is missing or not a valid {Type}.";

	public class Present
	{
		[Fact]
		public void Returns_Some_Parsed_Value()
		{
			// Arrange
			var value = Rnd.Int;
			var req = NewReqWithHeaders(("Cookie", $"page={value}"));

			// Act
			var result = req.CookieOrNone<int>("page");

			// Assert
			Assert.Equal(value, result.AssertOk().AssertSome());
		}

		[Fact]
		public void Returns_Some_String()
		{
			// Arrange
			var value = Rnd.Str;
			var req = NewReqWithHeaders(("Cookie", $"name={value}"));

			// Act
			var result = req.CookieOrNone<string>("name");

			// Assert
			Assert.Equal(value, result.AssertOk().AssertSome());
		}
	}

	public class Missing
	{
		[Fact]
		public void Returns_None()
		{
			// Arrange
			var req = NewReqWithHeaders(("Cookie", $"other={Rnd.Int}"));

			// Act
			var result = req.CookieOrNone<int>("page");

			// Assert
			result.AssertOk().AssertNone();
		}

		[Fact]
		public void Returns_None_When_No_Cookie_Header()
		{
			// Arrange
			var req = NewReqWithHeaders();

			// Act
			var result = req.CookieOrNone<string>("name");

			// Assert
			result.AssertOk().AssertNone();
		}

		[Fact]
		public void Returns_None_When_Value_Is_Empty()
		{
			// Arrange
			// ASP.NET's cookie parser drops a cookie with no value
			var req = NewReqWithHeaders(("Cookie", "page="));

			// Act
			var result = req.CookieOrNone<int>("page");

			// Assert
			result.AssertOk().AssertNone();
		}
	}

	public class Invalid
	{
		[Theory]
		[InlineData("abc")]
		[InlineData("1.5")]
		public void Unparseable_Value_Returns_Failure(string value)
		{
			// Arrange
			var req = NewReqWithHeaders(("Cookie", $"page={value}"));

			// Act
			var result = req.CookieOrNone<int>("page");

			// Assert
			result.AssertFailure(Message, "page", typeof(int));
		}

		[Fact]
		public void Failure_Has_Kind_Invalid()
		{
			// Arrange
			var req = NewReqWithHeaders(("Cookie", "page=abc"));

			// Act
			var result = req.CookieOrNone<int>("page");

			// Assert
			Assert.Equal(FailureKind.Invalid, result.AssertFailure().Kind);
		}
	}
}
