// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Replies;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Merlin.App_Tests.Running_Tests;

public class DisposeAsync_Tests
{
	private static CancellationToken Ct =>
		TestContext.Current.CancellationToken;

	// takes a moment to finish what it is doing when the app stops, and is made by the app's services, so they dispose it
	public sealed class Worker(List<string> log) : IHostedService, IDisposable
	{
		public Task StartAsync(CancellationToken cancellationToken) =>
			Task.CompletedTask;

		public async Task StopAsync(CancellationToken cancellationToken)
		{
			await Task.Delay(100, cancellationToken);
			log.Add("stopped");
		}

		public void Dispose() =>
			log.Add("disposed");
	}

	public sealed class Broken(List<string> log) : IHostedService, IDisposable
	{
		public static string Message { get; } =
			Rnd.Str;

		public Task StartAsync(CancellationToken cancellationToken) =>
			Task.CompletedTask;

		public Task StopAsync(CancellationToken cancellationToken) =>
			throw new InvalidOperationException(Message);

		public void Dispose() =>
			log.Add("disposed");
	}

	[Fact]
	public async Task App_Stops_Listening()
	{
		// Arrange
		var app = TestApp.Create();
		app.Router.Map("/").Get(_ => Reply.Text(Rnd.Str));
		var running = await app.StartAsync();
		var address = running.Address;

		// Act
		await running.DisposeAsync();

		// Assert
		using var client = new HttpClient { BaseAddress = address };
		await Assert.ThrowsAsync<HttpRequestException>(() => client.GetAsync("/", Ct));
	}

	// disposing the host alone doesn't wait for its services to stop, so a test could delete a database still in use (#195)
	[Fact]
	public async Task Waits_For_Services_To_Stop_Then_Disposes_Them()
	{
		// Arrange
		var log = new List<string>();
		var app = TestApp.Create();
		app.Builder.Services.AddSingleton(log).AddHostedService<Worker>();
		var running = await app.StartAsync();

		// Act
		await running.DisposeAsync();

		// Assert
		Assert.Equal(["stopped", "disposed"], log);
	}

	[Fact]
	public async Task Disposing_Twice_Does_Nothing_More()
	{
		// Arrange
		var log = new List<string>();
		var app = TestApp.Create();
		app.Builder.Services.AddSingleton(log).AddHostedService<Worker>();
		var running = await app.StartAsync();
		await running.DisposeAsync();

		// Act
		var result = await Record.ExceptionAsync(() => running.DisposeAsync().AsTask());

		// Assert
		Assert.Null(result);
		Assert.Equal(["stopped", "disposed"], log);
	}

	// as RunAsync does: the caller can't dispose the services itself (#195)
	[Fact]
	public async Task Service_Throws_When_Stopping_Disposes_Services_And_Throws()
	{
		// Arrange
		var log = new List<string>();
		var app = TestApp.Create();
		app.Builder.Services.AddSingleton(log).AddHostedService<Broken>();
		var running = await app.StartAsync();

		// Act
		var result = await Record.ExceptionAsync(() => running.DisposeAsync().AsTask());

		// Assert
		var ex = Assert.IsType<InvalidOperationException>(result);
		Assert.Equal(Broken.Message, ex.Message);
		Assert.Equal(["disposed"], log);
	}
}
