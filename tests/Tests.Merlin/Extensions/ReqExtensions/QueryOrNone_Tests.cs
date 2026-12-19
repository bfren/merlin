// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Domain;
using Wrap.Testing;
using static Merlin.Extensions.ReqExtensions_Tests.Helpers;

namespace Merlin.Extensions.ReqExtensions_Tests;

public class QueryOrNone_Tests
{
	private const string Message = "Query value {Name} is not a valid {Type}.";

	public class Present
	{
		[Fact]
		public void Returns_Some_Parsed_Value()
		{
			// Arrange
			var value = Rnd.Int;
			var req = NewReq(query: $"?page={value}");

			// Act
			var result = req.QueryOrNone<int>("page");

			// Assert
			Assert.Equal(value, result.AssertOk().AssertSome());
		}

		[Fact]
		public void Returns_Some_String()
		{
			// Arrange
			var value = Rnd.Str;
			var req = NewReq(query: $"?q={value}");

			// Act
			var result = req.QueryOrNone<string>("q");

			// Assert
			Assert.Equal(value, result.AssertOk().AssertSome());
		}

		[Fact]
		public void Ignores_Key_Case()
		{
			// Arrange
			var value = Rnd.Int;
			var req = NewReq(query: $"?PAGE={value}");

			// Act
			var result = req.QueryOrNone<int>("page");

			// Assert
			Assert.Equal(value, result.AssertOk().AssertSome());
		}

		[Fact]
		public void Repeated_Key_Uses_First_Value()
		{
			// Arrange
			var req = NewReq(query: "?page=1&page=2");

			// Act
			var result = req.QueryOrNone<int>("page");

			// Assert
			Assert.Equal(1, result.AssertOk().AssertSome());
		}
	}

	public class Missing
	{
		[Fact]
		public void Returns_None()
		{
			// Arrange
			var req = NewReq(query: $"?other={Rnd.Int}");

			// Act
			var result = req.QueryOrNone<int>("page");

			// Assert
			result.AssertOk().AssertNone();
		}

		[Fact]
		public void No_Query_String_Returns_None()
		{
			// Arrange
			var req = NewReq();

			// Act
			var result = req.QueryOrNone<string>("q");

			// Assert
			result.AssertOk().AssertNone();
		}

		[Theory]
		[InlineData("?page=")]
		[InlineData("?page")]
		[InlineData("?page=&page=1")]
		public void Empty_Value_Returns_None(string query)
		{
			// Arrange
			// a GET form sends every field, so an empty value means the field was left blank
			var req = NewReq(query: query);

			// Act
			var result = req.QueryOrNone<int>("page");

			// Assert
			result.AssertOk().AssertNone();
		}

		[Fact]
		public void Empty_String_Returns_None()
		{
			// Arrange
			var req = NewReq(query: "?q=");

			// Act
			var result = req.QueryOrNone<string>("q");

			// Assert
			result.AssertOk().AssertNone();
		}
	}

	/// <summary>
	/// Every <c>OrNone</c> binder gives a failure for a bad value, not <c>None</c> (#98): a caller can turn the failure
	/// into <c>None</c>, but couldn't learn that a <c>None</c> was a bad value.
	/// </summary>
	public class Invalid
	{
		[Theory]
		[InlineData("?page=abc")]
		[InlineData("?page=abc&page=1")]
		public void Unparseable_Value_Returns_Failure(string query)
		{
			// Arrange
			var req = NewReq(query: query);

			// Act
			var result = req.QueryOrNone<int>("page");

			// Assert
			result.AssertFailure(Message, "page", typeof(int));
		}

		[Fact]
		public void Failure_Has_Kind_Invalid()
		{
			// Arrange
			var req = NewReq(query: "?page=abc");

			// Act
			var result = req.QueryOrNone<int>("page");

			// Assert
			Assert.Equal(HttpKind.BadRequest, result.AssertFailure().Kind);
		}
	}
}
