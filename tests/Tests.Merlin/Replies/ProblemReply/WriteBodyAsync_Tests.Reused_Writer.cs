// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Wrap;
using Wrap.Testing;

namespace Merlin.Replies.ProblemReply_Tests;

public partial class WriteBodyAsync_Tests
{
	/// <summary>
	/// Problems are written with a JSON writer that each thread keeps for the next one (issue #48). Each test writes everything
	/// on one thread, without awaiting, so the replies share a writer.
	/// </summary>
	public class Reused_Writer
	{
		private static ProblemReply NewReply(string title) =>
			new(new Problem { Title = title, Status = 404 });

		private static string Expected(string title) =>
			/*lang=json,strict*/ $$"""{"title":"{{title}}","status":404}""";

		private static (Task<Result<bool>> Write, MemoryStream Body) Write(Reply reply, Stream? body = null, JsonSerializerOptions? json = null)
		{
			var memory = new MemoryStream();
			var response = new DefaultHttpContext().Response;
			response.Body = body ?? memory;

			return (reply.WriteAsync(response, json ?? Helpers.Json, TestContext.Current.CancellationToken), memory);
		}

		private static string Text(MemoryStream body) =>
			Encoding.UTF8.GetString(body.ToArray());

		[Fact]
		public async Task Each_Reply_Writes_Only_Its_Own_Body()
		{
			// Arrange
			string[] titles = ["a much longer title than the next one", "b", "c"];

			// Act
			var writes = titles.Select(t => Write(NewReply(t))).ToArray();

			// Assert
			foreach (var ((write, body), title) in writes.Zip(titles))
			{
				(await write).AssertTrue();
				Assert.Equal(Expected(title), Text(body));
			}
		}

		[Fact]
		public async Task Extension_Members_Do_Not_Reach_The_Next_Reply()
		{
			// Arrange
			var additional = new Dictionary<string, JsonElement> { ["traceId"] = JsonElement.Parse("\"abc\"") };
			var title = Rnd.Str;

			// Act
			var first = Write(new ProblemReply(new Problem { Title = "x", Status = 404 }, additional));
			var second = Write(NewReply(title));

			// Assert
			(await first.Write).AssertTrue();
			(await second.Write).AssertTrue();
			Assert.Equal(Expected(title), Text(second.Body));
		}

		[Fact]
		public async Task Failed_Write_Does_Not_Spoil_The_Next_One()
		{
			// Arrange
			// a default JsonElement can't be written, so the serialiser throws part way through the body
			var additional = new Dictionary<string, JsonElement> { ["ok"] = JsonElement.Parse("1"), ["bad"] = default };
			var title = Rnd.Str;

			// Act
			var failed = Write(new ProblemReply(new Problem { Title = "x", Status = 404 }, additional));
			var next = Write(NewReply(title));

			// Assert
			(await failed.Write).AssertFailure();
			(await next.Write).AssertTrue();
			Assert.Equal(Expected(title), Text(next.Body));
		}

		[Fact]
		public async Task Other_Json_Options_Are_Used()
		{
			// Arrange
			var indented = new JsonSerializerOptions(Helpers.Json) { WriteIndented = true };
			var title = Rnd.Str;

			// Act
			var first = Write(NewReply(title));
			var second = Write(NewReply(title), json: indented);
			var third = Write(NewReply(title));

			// Assert
			(await first.Write).AssertTrue();
			(await second.Write).AssertTrue();
			(await third.Write).AssertTrue();
			Assert.Equal(Expected(title), Text(first.Body));
			Assert.Contains("\n", Text(second.Body), StringComparison.Ordinal);
			Assert.Equal(Expected(title), Text(third.Body));
		}
	}
}
