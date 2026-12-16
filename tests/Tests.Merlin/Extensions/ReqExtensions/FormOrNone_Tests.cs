// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Domain;
using Wrap.Testing;
using static Merlin.Extensions.ReqExtensions_Tests.Helpers;

namespace Merlin.Extensions.ReqExtensions_Tests;

public class FormOrNone_Tests
{
	private const string Form = "application/x-www-form-urlencoded";

	private const string Message = "Form field {Name} is not a valid {Type}.";

	public class Present
	{
		[Fact]
		public async Task Returns_Some_Parsed_Value()
		{
			// Arrange
			var value = Rnd.Int;
			var req = NewReq(Form, $"views={value}");

			// Act
			var result = await req.FormOrNone<int>("views");

			// Assert
			Assert.Equal(value, result.AssertOk().AssertSome());
		}

		[Fact]
		public async Task Ignores_Name_Case()
		{
			// Arrange
			var value = Rnd.Int;
			var req = NewReq(Form, $"VIEWS={value}");

			// Act
			var result = await req.FormOrNone<int>("views");

			// Assert
			Assert.Equal(value, result.AssertOk().AssertSome());
		}

		[Fact]
		public async Task Repeated_Field_Uses_First_Value()
		{
			// Arrange
			var req = NewReq(Form, "views=1&views=abc");

			// Act
			var result = await req.FormOrNone<int>("views");

			// Assert
			Assert.Equal(1, result.AssertOk().AssertSome());
		}

		[Fact]
		public async Task Parses_With_Invariant_Culture()
		{
			// Arrange
			var req = NewReq(Form, "price=1.5");

			// Act
			var result = await req.FormOrNone<decimal>("price");

			// Assert
			Assert.Equal(1.5m, result.AssertOk().AssertSome());
		}
	}

	public class Missing
	{
		[Theory]
		[InlineData("")]
		[InlineData("other=1")]
		[InlineData("name=")]
		[InlineData("name")]
		[InlineData("name=&name=x")]
		public async Task Missing_Or_Empty_Field_Returns_None(string body)
		{
			// Arrange
			var req = NewReq(Form, body);

			// Act
			var result = await req.FormOrNone<string>("name");

			// Assert
			result.AssertOk().AssertNone();
		}
	}

	public class Invalid
	{
		[Fact]
		public async Task Unparseable_Value_Returns_Failure()
		{
			// Arrange
			var req = NewReq(Form, "views=abc");

			// Act
			var result = await req.FormOrNone<int>("views");

			// Assert
			var failure = result.AssertFailure(Message, "views", typeof(int));
			Assert.Equal(HttpKind.BadRequest, failure.Kind);
		}

		[Fact]
		public async Task Wrong_Content_Type_Is_Not_None()
		{
			// Arrange
			var req = NewReq("application/json", "{}");

			// Act
			var result = await req.FormOrNone<int>("views");

			// Assert
			Assert.Equal(HttpKind.UnsupportedMediaType, result.AssertFailure().Kind);
		}
	}

	/// <summary>
	/// A checkbox means the same as it does in <c>Form&lt;T&gt;()</c> (see <c>Form_Tests.Checkboxes</c>).
	/// </summary>
	public class Checkboxes
	{
		[Theory]
		[InlineData("on", true)]
		[InlineData("true", true)]
		[InlineData("1", true)]
		[InlineData("ON", true)]
		[InlineData("off", false)]
		[InlineData("false", false)]
		[InlineData("0", false)]
		[InlineData("False", false)]
		public async Task Returns_Some_Value(string value, bool expected)
		{
			// Arrange
			var req = NewReq(Form, $"agree={value}");

			// Act
			var result = await req.FormOrNone<bool>("agree");

			// Assert
			Assert.Equal(expected, result.AssertOk().AssertSome());
		}

		[Theory]
		[InlineData("yes")]
		[InlineData("2")]
		[InlineData("+true+")] // bool.Parse trims spaces, but Form<T>() doesn't accept them
		public async Task Other_Value_Returns_Failure(string value)
		{
			// Arrange
			var req = NewReq(Form, $"agree={value}");

			// Act
			var result = await req.FormOrNone<bool>("agree");

			// Assert
			_ = result.AssertFailure(Message, "agree", typeof(bool));
		}

		[Fact]
		public async Task Unticked_Returns_None()
		{
			// Arrange
			var req = NewReq(Form, "other=x");

			// Act
			var result = await req.FormOrNone<bool>("agree");

			// Assert
			result.AssertOk().AssertNone();
		}
	}
}
