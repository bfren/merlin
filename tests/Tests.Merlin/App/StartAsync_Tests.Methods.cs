// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Net.Sockets;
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
			var ct = TestContext.Current.CancellationToken;
			await using var host = await TestHost.StartAsync(r => r.Map("/").Get(_ => Reply.Text(Rnd.Str)));
			var address = host.Client.BaseAddress!;
			using var tcp = new TcpClient();
			await tcp.ConnectAsync(address.Host, address.Port, ct);
			await using var stream = tcp.GetStream();

			// Act: write the request by hand, so HttpClient can't change the method's case
			await stream.WriteAsync("get / HTTP/1.1\r\nHost: localhost\r\nConnection: close\r\n\r\n"u8.ToArray(), ct);
			var response = await new StreamReader(stream).ReadToEndAsync(ct);

			// Assert: Kestrel doesn't normalise it, so it isn't GET and the route answers 405
			Assert.StartsWith("HTTP/1.1 405", response);
			Assert.Contains("Allow: GET, HEAD", response, StringComparison.OrdinalIgnoreCase);
		}
	}
}
