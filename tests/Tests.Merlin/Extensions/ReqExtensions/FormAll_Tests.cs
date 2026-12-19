// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Domain;
using Wrap.Testing;
using static Merlin.Extensions.ReqExtensions_Tests.Helpers;

namespace Merlin.Extensions.ReqExtensions_Tests;

public class FormAll_Tests
{
	private const string Form = "application/x-www-form-urlencoded";

	public class Present
	{
		[Fact]
		public async Task Returns_Every_Value_In_Order_With_Duplicates()
		{
			// Arrange
			var (v0, v1) = (Rnd.Int, Rnd.Int);
			var req = NewReq(Form, $"id={v0}&other=x&ID={v1}&id={v0}");

			// Act
			var result = await req.FormAll<int>("id");

			// Assert
			Assert.Equal([v0, v1, v0], result.AssertOk());
		}

		[Fact]
		public async Task Reads_Checkbox_Values()
		{
			// Arrange
			var req = NewReq(Form, "agree=on&agree=0");

			// Act
			var result = await req.FormAll<bool>("agree");

			// Assert
			Assert.Equal([true, false], result.AssertOk());
		}

		[Fact]
		public async Task Skips_Empty_Values()
		{
			// Arrange
			var (v0, v1) = (Rnd.Str, Rnd.Str);
			var req = NewReq(Form, $"tag={v0}&tag=&tag={v1}");

			// Act
			var result = await req.FormAll<string>("tag");

			// Assert
			Assert.Equal([v0, v1], result.AssertOk());
		}
	}

	public class Missing
	{
		[Theory]
		[InlineData("")]
		[InlineData("other=1")]
		[InlineData("id=")]
		[InlineData("id=&id=")]
		public async Task Returns_Empty_List(string body)
		{
			// Arrange
			var req = NewReq(Form, body);

			// Act
			var result = await req.FormAll<int>("id");

			// Assert
			Assert.Empty(result.AssertOk());
		}
	}

	public class Invalid
	{
		[Fact]
		public async Task Unparseable_Value_Returns_Failure()
		{
			// Arrange
			// QueryAll<T> skips it, but Form<T>() fails on it too, and FormAll<T> returns a Result anyway, because the
			// body may not be readable (#126)
			var req = NewReq(Form, "id=1&id=abc");

			// Act
			var result = await req.FormAll<int>("id");

			// Assert
			var failure = result.AssertFailure("Form field {Name} is not a valid {Type}.", "id", typeof(int));
			Assert.Equal(HttpKind.BadRequest, failure.Kind);
		}

		[Fact]
		public async Task Wrong_Content_Type_Is_Not_An_Empty_List()
		{
			// Arrange
			var req = NewReq("application/json", "{}");

			// Act
			var result = await req.FormAll<int>("id");

			// Assert
			Assert.Equal(HttpKind.UnsupportedMediaType, result.AssertFailure().Kind);
		}
	}
}
