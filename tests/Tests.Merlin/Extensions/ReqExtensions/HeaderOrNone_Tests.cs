// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Domain;
using Wrap.Testing;
using static Merlin.Extensions.ReqExtensions_Tests.Helpers;

namespace Merlin.Extensions.ReqExtensions_Tests;

public class HeaderOrNone_Tests
{
	private const string Message = "Header {Name} is not a valid {Type}.";

	public class Present
	{
		[Fact]
		public void Returns_Some_Parsed_Value()
		{
			// Arrange
			var value = Rnd.Int;
			var req = NewReqWithHeaders(("X-Page", $"{value}"));

			// Act
			var result = req.HeaderOrNone<int>("X-Page");

			// Assert
			Assert.Equal(value, result.AssertOk().AssertSome());
		}

		[Fact]
		public void Returns_Some_String()
		{
			// Arrange
			var value = Rnd.Str;
			var req = NewReqWithHeaders(("X-Name", value));

			// Act
			var result = req.HeaderOrNone<string>("X-Name");

			// Assert
			Assert.Equal(value, result.AssertOk().AssertSome());
		}

		[Fact]
		public void Ignores_Name_Case()
		{
			// Arrange
			var value = Rnd.Int;
			var req = NewReqWithHeaders(("X-PAGE", $"{value}"));

			// Act
			var result = req.HeaderOrNone<int>("x-page");

			// Assert
			Assert.Equal(value, result.AssertOk().AssertSome());
		}

		[Fact]
		public void Repeated_Header_Joins_Values_With_Comma()
		{
			// Arrange
			var req = NewReqWithHeaders(("Accept", "text/html"), ("Accept", "application/json"));

			// Act
			var result = req.HeaderOrNone<string>("Accept");

			// Assert
			Assert.Equal("text/html, application/json", result.AssertOk().AssertSome());
		}
	}

	public class Missing
	{
		[Fact]
		public void Returns_None()
		{
			// Arrange
			var req = NewReqWithHeaders(("X-Other", $"{Rnd.Int}"));

			// Act
			var result = req.HeaderOrNone<int>("X-Page");

			// Assert
			result.AssertOk().AssertNone();
		}

		[Fact]
		public void Empty_Value_Returns_None()
		{
			// Arrange
			var req = NewReqWithHeaders(("X-Name", string.Empty));

			// Act
			var result = req.HeaderOrNone<string>("X-Name");

			// Assert
			result.AssertOk().AssertNone();
		}

		[Fact]
		public void Repeated_Empty_Value_Is_Parsed_Joined()
		{
			// Arrange
			// two empty lines join to ", ", which is not empty
			var req = NewReqWithHeaders(("X-Name", string.Empty), ("X-Name", string.Empty));

			// Act
			var result = req.HeaderOrNone<string>("X-Name");

			// Assert
			Assert.Equal(", ", result.AssertOk().AssertSome());
		}
	}

	public class Invalid
	{
		[Theory]
		[InlineData("abc")]
		public void Unparseable_Value_Returns_Failure(string value)
		{
			// Arrange
			var req = NewReqWithHeaders(("X-Page", value));

			// Act
			var result = req.HeaderOrNone<int>("X-Page");

			// Assert
			result.AssertFailure(Message, "X-Page", typeof(int));
		}

		[Fact]
		public void Failure_Has_Kind_Invalid()
		{
			// Arrange
			var req = NewReqWithHeaders(("X-Page", "abc"));

			// Act
			var result = req.HeaderOrNone<int>("X-Page");

			// Assert
			Assert.Equal(HttpKind.BadRequest, result.AssertFailure().Kind);
		}
	}
}
