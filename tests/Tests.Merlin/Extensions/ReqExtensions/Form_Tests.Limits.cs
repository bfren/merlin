// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Domain;
using Microsoft.AspNetCore.Http;
using static Merlin.Extensions.ReqExtensions_Tests.Helpers;

namespace Merlin.Extensions.ReqExtensions_Tests;

public partial class Form_Tests
{
	/// <summary>
	/// A request that breaks one of ASP.NET's body limits is the client's fault, so it is a 400, or a 413 for a body that is too large, not a 500 (#93, #46).
	/// </summary>
	public class Limits
	{
		// FormOptions defaults: ValueCountLimit 1,024, KeyLengthLimit 2,048, ValueLengthLimit 4 MiB
		public static TheoryData<string> Over_Limits() =>
			[
				string.Join('&', Enumerable.Range(0, 1_025).Select(i => $"f{i}=x")),
				new string('k', 2_049) + "=x",
				"title=" + new string('v', (4 * 1024 * 1024) + 1)
			];

		[Theory]
		[MemberData(nameof(Over_Limits))]
		public async Task Form_Over_Limit_Is_Invalid(string body)
		{
			// Arrange
			var req = NewReq(Form, body);

			// Act
			var result = await req.Form<PostDto>();

			// Assert
			AssertFailure(result, HttpKind.BadRequest, NotReadable);
		}

		[Fact]
		public async Task Body_Over_Max_Size_Is_Payload_Too_Large()
		{
			// Arrange
			// what Kestrel throws past MaxRequestBodySize (#46)
			var req = NewReq(Form, new BadHttpRequestException(Rnd.Str, StatusCodes.Status413PayloadTooLarge));

			// Act
			var result = await req.Form<PostDto>();

			// Assert
			AssertFailure(result, new("Merlin.PayloadTooLarge"), TooLarge);
		}

		[Fact]
		public async Task Bad_Request_Body_Is_Invalid()
		{
			// Arrange
			var req = NewReq(Form, new BadHttpRequestException(Rnd.Str, StatusCodes.Status400BadRequest));

			// Act
			var result = await req.Form<PostDto>();

			// Assert
			AssertFailure(result, HttpKind.BadRequest, NotReadable);
		}
	}
}
