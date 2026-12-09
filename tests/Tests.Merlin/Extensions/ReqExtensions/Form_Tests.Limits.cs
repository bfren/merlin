// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Microsoft.AspNetCore.Http;
using static Merlin.Extensions.ReqExtensions_Tests.Helpers;

namespace Merlin.Extensions.ReqExtensions_Tests;

public partial class Form_Tests
{
	/// <summary>
	/// A request that breaks one of ASP.NET's body limits is the client's fault, so it is a 400, not a 500 (#93).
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
			AssertFailure(result, Wrap.FailureKind.Invalid, NotReadable);
		}

		[Theory]
		[InlineData(StatusCodes.Status413PayloadTooLarge)]
		[InlineData(StatusCodes.Status400BadRequest)]
		public async Task Bad_Request_Body_Is_Invalid(int status)
		{
			// Arrange
			var req = NewReq(Form, new BadHttpRequestException(Rnd.Str, status));

			// Act
			var result = await req.Form<PostDto>();

			// Assert
			AssertFailure(result, Wrap.FailureKind.Invalid, NotReadable);
		}
	}
}
