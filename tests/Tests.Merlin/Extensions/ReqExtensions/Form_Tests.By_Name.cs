// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Domain;
using Microsoft.AspNetCore.Http;
using Wrap.Testing;
using static Merlin.Extensions.ReqExtensions_Tests.Helpers;

namespace Merlin.Extensions.ReqExtensions_Tests;

public partial class Form_Tests
{
	/// <summary>
	/// <c>Form&lt;T&gt;(name)</c>, which reads one field (#126).
	/// </summary>
	public class By_Name
	{
		private const string MissingField = "Form field {Name} is missing.";

		private const string IncorrectType = "Form field {Name} is not a valid {Type}.";

		[Fact]
		public async Task Returns_Parsed_Value()
		{
			// Arrange
			var value = Rnd.Int;
			var req = NewReq(Form, $"views={value}");

			// Act
			var result = await req.Form<int>("views");

			// Assert
			Assert.Equal(value, result.AssertOk());
		}

		[Fact]
		public async Task Decodes_String()
		{
			// Arrange
			var req = NewReq(Form, "name=Ben+%26+co");

			// Act
			var result = await req.Form<string>("name");

			// Assert
			Assert.Equal("Ben & co", result.AssertOk());
		}

		[Fact]
		public async Task Type_Does_Not_Need_Registering_For_Json()
		{
			// Arrange
			var value = Rnd.Int;
			var req = NewReq(Form, $"views={value}", options: new());

			// Act
			var result = await req.Form<int>("views");

			// Assert
			Assert.Equal(value, result.AssertOk());
		}

		[Fact]
		public async Task Reads_Multipart()
		{
			// Arrange
			var body = "--b\r\nContent-Disposition: form-data; name=\"name\"\r\n\r\nx\r\n--b--\r\n";
			var req = NewReq("multipart/form-data; boundary=b", body);

			// Act
			var result = await req.Form<string>("name");

			// Assert
			Assert.Equal("x", result.AssertOk());
		}

		[Fact]
		public async Task Reads_Several_Fields_From_One_Body()
		{
			// Arrange
			var (name, views) = (Rnd.Str, Rnd.Int);
			var req = NewReq(Form, $"name={name}&views={views}");

			// Act
			var first = await req.Form<string>("name");
			var second = await req.Form<int>("views");

			// Assert
			Assert.Equal(name, first.AssertOk());
			Assert.Equal(views, second.AssertOk());
		}

		[Fact]
		public async Task Repeated_Field_Uses_First_Value()
		{
			// Arrange
			var req = NewReq(Form, "views=1&views=2");

			// Act
			var result = await req.Form<int>("views");

			// Assert
			Assert.Equal(1, result.AssertOk());
		}

		[Theory]
		[InlineData("")]
		[InlineData("other=1")]
		[InlineData("views=")]
		[InlineData("views")]
		public async Task Missing_Or_Empty_Field_Is_Missing(string body)
		{
			// Arrange
			var req = NewReq(Form, body);

			// Act
			var result = await req.Form<int>("views");

			// Assert
			AssertFailure(result, HttpKind.BadRequest, MissingField, "views");
		}

		[Fact]
		public async Task Unparseable_Value_Is_Invalid()
		{
			// Arrange
			var req = NewReq(Form, "views=abc");

			// Act
			var result = await req.Form<int>("views");

			// Assert
			AssertFailure(result, HttpKind.BadRequest, IncorrectType, "views", typeof(int));
		}

		[Fact]
		public async Task Ticked_Checkbox_Without_A_Value_Is_True()
		{
			// Arrange
			// a ticked checkbox with no value attribute sends "on"
			var req = NewReq(Form, "agree=on");

			// Act
			var result = await req.Form<bool>("agree");

			// Assert
			Assert.True(result.AssertOk());
		}

		[Theory]
		[InlineData("")]
		[InlineData("other=x")]   // an unticked checkbox sends nothing
		[InlineData("agree=")]
		public async Task Unticked_Checkbox_Is_False(string body)
		{
			// Arrange
			var req = NewReq(Form, body);

			// Act
			var result = await req.Form<bool>("agree");

			// Assert
			Assert.False(result.AssertOk());
		}

		[Fact]
		public async Task Checkbox_With_Another_Value_Is_Invalid()
		{
			// Arrange
			var req = NewReq(Form, "agree=banana");

			// Act
			var result = await req.Form<bool>("agree");

			// Assert
			AssertFailure(result, HttpKind.BadRequest, IncorrectType, "agree", typeof(bool));
		}

		[Fact]
		public async Task Checkbox_In_A_Body_That_Is_Not_A_Form_Is_A_Failure()
		{
			// Arrange
			var req = NewReq("application/json", "{}");

			// Act
			var result = await req.Form<bool>("agree");

			// Assert
			AssertFailure(result, HttpKind.UnsupportedMediaType, NotForm);
		}

		[Fact]
		public async Task Wrong_Content_Type_Is_Unsupported_Media_Type()
		{
			// Arrange
			var req = NewReq("application/json", "views=1");

			// Act
			var result = await req.Form<int>("views");

			// Assert
			AssertFailure(result, HttpKind.UnsupportedMediaType, NotForm);
		}

		[Fact]
		public async Task Body_Over_Max_Size_Is_Payload_Too_Large()
		{
			// Arrange
			var req = NewReq(Form, new BadHttpRequestException(Rnd.Str, StatusCodes.Status413PayloadTooLarge));

			// Act
			var result = await req.Form<int>("views");

			// Assert
			AssertFailure(result, HttpKind.PayloadTooLarge, TooLarge);
		}

		[Fact]
		public async Task Unreadable_Body_Is_Invalid()
		{
			// Arrange
			var req = NewReq(Form, new BadHttpRequestException(Rnd.Str, StatusCodes.Status400BadRequest));

			// Act
			var result = await req.Form<int>("views");

			// Assert
			AssertFailure(result, HttpKind.BadRequest, NotReadable);
		}

		[Fact]
		public async Task Cancelled_Read_Has_Kind_Cancelled()
		{
			// Arrange
			var req = NewReq(Form, "views=1", cancelled: true);

			// Act
			var result = await req.Form<int>("views");

			// Assert
			Assert.Equal(Wrap.FailureKind.Cancelled, result.AssertFailure().Kind);
		}
	}
}
