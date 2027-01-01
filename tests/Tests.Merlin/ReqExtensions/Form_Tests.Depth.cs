// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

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

		// 64 levels is the JSON serialiser's limit: the form itself is one, and one is kept for a list in the
		// deepest object, so that the limit is the same with or without a list
		[Theory]
		[InlineData("v=1")]
		[InlineData("tags=x")]
		public async Task Binds_Up_To_The_Limit(string field)
		{
			// Arrange

			// Act
			var result = await Bind<TreeDto>(Nested(62, field));

			// Assert
			_ = result.AssertOk();
		}

		// the serialiser throws past its limit, which was a 500 that any client could cause: JSON this deep is a 400 too
		[Theory]
		[InlineData(63, "v=1")]
		[InlineData(63, "tags=x")]
		[InlineData(1_000, "v=1")]
		public async Task Too_Deep_Is_Invalid(int levels, string field)
		{
			// Arrange

			// Act
			var result = await Bind<TreeDto>(Nested(levels, field));

			// Assert
			AssertFailure(result, HttpKind.BadRequest, InvalidField, Nested(63, string.Empty).TrimEnd('.'));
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
