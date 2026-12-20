// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Domain;
using static Merlin.ReqExtensions_Tests.Helpers;

namespace Merlin.ReqExtensions_Tests;

public partial class Form_Tests
{
	/// <summary>
	/// A multipart body that ends too soon is the sender's fault, so it is a 400, not a 500. ASP.NET's reader throws a
	/// plain <see cref="IOException"/> for it, not an <see cref="InvalidDataException"/> (#187).
	/// </summary>
	public class Malformed
	{
		private const string Multipart = "multipart/form-data; boundary=b";

		private const string Field = "--b\r\nContent-Disposition: form-data; name=\"title\"\r\n\r\nx";

		private const string File = "--b\r\nContent-Disposition: form-data; name=\"f\"; filename=\"a.txt\"\r\n\r\nx";

		[Theory]
		[InlineData(Field)]
		[InlineData(File)]
		[InlineData("not multipart")]
		public async Task Multipart_Without_Its_End_Is_Invalid(string body)
		{
			// Arrange
			var req = NewReq(Multipart, body);

			// Act
			var result = await req.Form();

			// Assert
			AssertFailure(result, HttpKind.BadRequest, NotReadable);
		}

		[Fact]
		public async Task Empty_Chunked_Multipart_Is_Invalid()
		{
			// Arrange
			// with no Content-Length, ASP.NET can't tell that the body is empty until it looks for the first boundary
			var req = NewReq(Multipart, "", chunked: true);

			// Act
			var result = await req.Form();

			// Assert
			AssertFailure(result, HttpKind.BadRequest, NotReadable);
		}

		[Fact]
		public async Task Other_Form_Binders_Fail_In_The_Same_Way()
		{
			// Arrange

			// Act
			var whole = await NewReq(Multipart, Field).Form<PostDto>();
			var field = await NewReq(Multipart, Field).Form<string>("title");
			var every = await NewReq(Multipart, Field).FormAll<string>("title");

			// Assert
			AssertFailure(whole, HttpKind.BadRequest, NotReadable);
			AssertFailure(field, HttpKind.BadRequest, NotReadable);
			AssertFailure(every, HttpKind.BadRequest, NotReadable);
		}
	}
}
