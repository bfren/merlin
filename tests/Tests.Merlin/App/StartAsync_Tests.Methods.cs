// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Replies;

namespace Merlin.App_Tests;

public partial class StartAsync_Tests
{
	public class Methods
	{
		[Fact]
		public async Task Lower_Case_Method_Reaches_Router_Unchanged()
		{
			// Arrange
			await using var host = await TestHost.StartAsync(r => r.Map("/").Get(_ => Reply.Text(Rnd.Str)));

			// Act: write the request by hand, so HttpClient can't change the method's case
			var response = await host.SendRawAsync("get / HTTP/1.1\r\nHost: localhost\r\nConnection: close\r\n\r\n");

			// Assert: Kestrel doesn't normalise it, so it isn't GET and the route answers 405
			Assert.StartsWith("HTTP/1.1 405", response);
			Assert.Contains("Allow: GET, HEAD", response, StringComparison.OrdinalIgnoreCase);
		}
	}
}
