// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Domain;
using Microsoft.AspNetCore.Http;
using Wrap.Testing;
using static Merlin.ReqExtensions_Tests.Helpers;

namespace Merlin.ReqExtensions_Tests;

public partial class Form_Tests
{
	/// <summary>
	/// <c>Form()</c>, which reads every field as it was sent, so that an app can show a refused form again (#184).
	/// </summary>
	public class Every_Field
	{
		[Fact]
		public async Task Returns_Every_Field_Decoded()
		{
			// Arrange
			var port = Rnd.Str;
			var req = NewReq(Form, $"name=Ben+%26+co&port={port}");

			// Act
			var result = await req.Form();

			// Assert
			var form = result.AssertOk();
			Assert.Equal(["name", "port"], form.Keys.Order());
			Assert.Equal("Ben & co", form["name"]);
			Assert.Equal(port, form["port"]);
		}

		[Fact]
		public async Task Keeps_Empty_And_Repeated_Values()
		{
			// Arrange
			// the other form binders leave out an empty value (#109), but here the app has to be able to tell what was
			// sent
			var (v0, v1) = (Rnd.Str, Rnd.Str);
			var req = NewReq(Form, $"empty=&tag={v0}&tag=&tag={v1}");

			// Act
			var result = await req.Form();

			// Assert
			var form = result.AssertOk();
			Assert.True(form.ContainsKey("empty"));
			Assert.Equal("", form["empty"]);
			Assert.Equal([v0, "", v1], form["tag"].ToArray());
		}

		[Fact]
		public async Task Names_Ignore_Case()
		{
			// Arrange
			var value = Rnd.Str;
			var req = NewReq(Form, $"Name={value}");

			// Act
			var result = await req.Form();

			// Assert
			Assert.Equal(value, result.AssertOk()["name"]);
		}

		[Fact]
		public async Task Empty_Form_Has_No_Fields()
		{
			// Arrange
			var req = NewReq(Form, "");

			// Act
			var result = await req.Form();

			// Assert
			Assert.Empty(result.AssertOk());
		}

		[Fact]
		public async Task Returns_What_Was_Typed_After_Form_Of_T_Fails()
		{
			// Arrange
			var (title, views) = (Rnd.Str, Rnd.Str);
			var req = NewReq(Form, $"title={title}&views={views}");

			// Act
			var bound = await req.Form<PostDto>();
			var result = await req.Form();

			// Assert
			AssertFailure(bound, HttpKind.BadRequest, InvalidField, "views");
			var form = result.AssertOk();
			Assert.Equal(title, form["title"]);
			Assert.Equal(views, form["views"]);
		}

		[Fact]
		public async Task Reads_Multipart_With_Its_Files()
		{
			// Arrange
			var (name, content) = (Rnd.Str, Rnd.Str);
			var body = string.Join("\r\n",
				"--b",
				"Content-Disposition: form-data; name=\"name\"",
				"",
				name,
				"--b",
				"Content-Disposition: form-data; name=\"upload\"; filename=\"a.txt\"",
				"Content-Type: text/plain",
				"",
				content,
				"--b--",
				"");
			var req = NewReq("multipart/form-data; boundary=b", body);

			// Act
			var result = await req.Form();

			// Assert
			var form = result.AssertOk();
			Assert.Equal(name, form["name"]);
			var file = Assert.Single(form.Files);
			Assert.Equal("a.txt", file.FileName);
			using var reader = new StreamReader(file.OpenReadStream());
			Assert.Equal(content, await reader.ReadToEndAsync(TestContext.Current.CancellationToken));
		}

		[Theory]
		[InlineData("application/json")]
		[InlineData(null)]
		public async Task Wrong_Content_Type_Is_Unsupported_Media_Type(string? contentType)
		{
			// Arrange
			var req = NewReq(contentType, "title=x");

			// Act
			var result = await req.Form();

			// Assert
			AssertFailure(result, HttpKind.UnsupportedMediaType, NotForm);
		}

		[Fact]
		public async Task Unreadable_Body_Is_Invalid()
		{
			// Arrange
			var req = NewReq(Form, new BadHttpRequestException(Rnd.Str, StatusCodes.Status400BadRequest));

			// Act
			var result = await req.Form();

			// Assert
			AssertFailure(result, HttpKind.BadRequest, NotReadable);
		}

		[Fact]
		public async Task Body_Over_Max_Size_Is_Payload_Too_Large()
		{
			// Arrange
			var req = NewReq(Form, new BadHttpRequestException(Rnd.Str, StatusCodes.Status413PayloadTooLarge));

			// Act
			var result = await req.Form();

			// Assert
			AssertFailure(result, HttpKind.PayloadTooLarge, TooLarge);
		}

		[Fact]
		public async Task Cancelled_Read_Has_Kind_Cancelled()
		{
			// Arrange
			var req = NewReq(Form, "title=x", cancelled: true);

			// Act
			var result = await req.Form();

			// Assert
			Assert.Equal(Wrap.FailureKind.Cancelled, result.AssertFailure().Kind);
		}
	}
}
