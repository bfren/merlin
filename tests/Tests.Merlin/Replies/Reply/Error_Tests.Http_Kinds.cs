// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Text.Json;
using Wrap;
using Wrap.Testing;
using static Merlin.Replies.Helpers;

namespace Merlin.Replies.Reply_Tests;

public partial class Error_Tests
{
	/// <summary>
	/// Merlin's own kinds, for the statuses Wrap has no kind for (#46). They are written here by name, because kinds
	/// compare by name and are written to JSON as it, so changing one would break an app that uses it.
	/// </summary>
	public class Http_Kinds
	{
		public static TheoryData<string, int, string> ClientKinds =>
			new()
			{
				{ "Merlin.PaymentRequired", 402, "Payment Required" },
				{ "Merlin.Gone", 410, "Gone" },
				{ "Merlin.PreconditionFailed", 412, "Precondition Failed" },
				{ "Merlin.PayloadTooLarge", 413, "Payload Too Large" },
				{ "Merlin.UnsupportedMediaType", 415, "Unsupported Media Type" },
				{ "Merlin.UnprocessableEntity", 422, "Unprocessable Entity" },
				{ "Merlin.Locked", 423, "Locked" },
				{ "Merlin.PreconditionRequired", 428, "Precondition Required" },
				{ "Merlin.TooManyRequests", 429, "Too Many Requests" },
				{ "Merlin.UnavailableForLegalReasons", 451, "Unavailable For Legal Reasons" },
			};

		public static TheoryData<string, int, string> ServerKinds =>
			new()
			{
				{ "Merlin.NotImplemented", 501, "Not Implemented" },
				{ "Merlin.BadGateway", 502, "Bad Gateway" },
			};

		private static async Task<(int Status, JsonElement Problem)> WriteErrorAsync(Failure failure)
		{
			var (_, response, body) = await WriteAsync(Reply.Error(failure).AssertOk());
			return (response.StatusCode, JsonElement.Parse(body));
		}

		[Theory]
		[MemberData(nameof(ClientKinds))]
		public async Task Client_Kind_Writes_Status_Title_And_Detail(string kind, int status, string title)
		{
			// Arrange
			var value = Rnd.Str;
			var failure = R.Fail("Value {Value} is wrong.", value).WithKind(new(kind));

			// Act
			var (code, problem) = await WriteErrorAsync(failure);

			// Assert
			Assert.Equal(status, code);
			Assert.Equal(status, problem.GetProperty("status").GetInt32());
			Assert.Equal(title, problem.GetProperty("title").GetString());
			Assert.Equal($"Value {value} is wrong.", problem.GetProperty("detail").GetString());
		}

		[Theory]
		[MemberData(nameof(ServerKinds))]
		public async Task Server_Kind_Writes_Status_And_Title_Without_Detail(string kind, int status, string title)
		{
			// Arrange
			var message = Rnd.Str;
			var failure = R.Fail(message).WithKind(new(kind));

			// Act
			var (code, problem) = await WriteErrorAsync(failure);

			// Assert
			Assert.Equal(status, code);
			Assert.Equal(status, problem.GetProperty("status").GetInt32());
			Assert.Equal(title, problem.GetProperty("title").GetString());
			Assert.False(problem.TryGetProperty("detail", out _));
			Assert.DoesNotContain(message, problem.GetRawText());
		}
	}
}
