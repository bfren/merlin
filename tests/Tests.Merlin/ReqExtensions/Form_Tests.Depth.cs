// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Text.Json;
using Merlin.Domain;
using Merlin.Routes;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;
using Wrap.Testing;
using static Merlin.ReqExtensions_Tests.Helpers;

namespace Merlin.ReqExtensions_Tests;

public partial class Form_Tests
{
	/// <summary>
	/// A type that holds itself lets the client choose how deep a form goes, so the depth and the work are limited (#253).
	/// </summary>
	public class Depth
	{
		private static string Nested(int levels, string field) =>
			string.Concat(Enumerable.Repeat("a.", levels)) + field;

		// 64 levels is the JSON serialiser's limit: the form itself is one, and so is a list
		[Theory]
		[InlineData(63, "v=1")]
		[InlineData(62, "tags=x")]
		public async Task Binds_Up_To_The_Limit(int levels, string field)
		{
			// Arrange

			// Act
			var result = await Bind<TreeDto>(Nested(levels, field));

			// Assert
			_ = result.AssertOk();
		}

		// the serialiser throws past its limit, which was a 500 that any client could cause: JSON this deep is a 400 too
		[Theory]
		[InlineData(64, "v=1", "a")]
		[InlineData(63, "tags=x", "tags")]
		[InlineData(1_000, "v=1", "a")]
		public async Task Too_Deep_Is_Invalid(int levels, string field, string named)
		{
			// Arrange

			// Act
			var result = await Bind<TreeDto>(Nested(levels, field));

			// Assert
			AssertFailure(result, HttpKind.BadRequest, InvalidField, Nested(63, named));
		}

		[Fact]
		public async Task Limit_Comes_From_The_Json_Options()
		{
			// Arrange
			var options = new JsonSerializerOptions(AppJson) { MaxDepth = 2 };
			var street = Rnd.Str;

			// Act
			var fits = await NewReq(Form, $"address.street={street}", options).Form<OrderDto>();
			var tooDeep = await NewReq(Form, "address.lines=x", options).Form<OrderDto>();

			// Assert
			Assert.Equal(street, fits.AssertOk().Address?.Street);
			AssertFailure(tooDeep, HttpKind.BadRequest, InvalidField, "address.lines");
		}

		// searching every name again for each nested object took seconds for a 120 KB form, so each object searches only
		// the names of its own fields: counted, because a time would fail on a slow machine
		[Fact]
		public async Task Reads_The_Whole_List_Of_Names_Once()
		{
			// Arrange
			var form = Substitute.For<IFormCollection>();
			form.Keys.Returns(["a.a.v", "a.b.v", "b.a.v", "b.b.v"]);
			form[Arg.Any<string>()].Returns(new StringValues("1"));
			form.ClearReceivedCalls();

			var http = new DefaultHttpContext();
			http.Request.Form = form;
			var req = new Req(http, null!, new Router(), RouteValuesDictionary.Empty, AppJson);

			// Act
			var result = await req.Form<TreeDto>();

			// Assert
			Assert.Equal(1, result.AssertOk().B?.A?.V);
			_ = form.Received(1).Keys;
		}
	}
}
