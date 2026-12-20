// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Replies;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Merlin.App_Tests;

// TestHost starts every app with StartAsync, so the RunAsync and Use tests cover the rest of it (#195)
public class StartAsync_Tests
{
	private const string StartedTwice = "You can only start the application once.";

	private static CancellationToken Ct =>
		TestContext.Current.CancellationToken;

	// made by the app's services, so they dispose it
	public sealed class Disposed(List<string> log) : IHostedService, IDisposable
	{
		public Task StartAsync(CancellationToken cancellationToken) =>
			Task.CompletedTask;

		public Task StopAsync(CancellationToken cancellationToken) =>
			Task.CompletedTask;

		public void Dispose() =>
			log.Add("disposed");
	}

	[Fact]
	public async Task App_Is_Listening_When_It_Returns()
	{
		// Arrange
		var text = Rnd.Str;
		var app = TestApp.Create();
		app.Router.Map("/").Get(_ => Reply.Text(text));

		// Act
		await using var running = await app.StartAsync();

		// Assert
		using var client = new HttpClient { BaseAddress = running.Address };
		Assert.Equal(text, await client.GetStringAsync("/", Ct));
	}

	[Fact]
	public async Task Routes_Are_Locked()
	{
		// Arrange
		var app = TestApp.Create();

		// Act
		await using var running = await app.StartAsync();

		// Assert
		Assert.Throws<InvalidOperationException>(() => app.Router.Map("/"));
	}

	[Fact]
	public async Task Starting_Twice_Throws()
	{
		// Arrange
		var app = TestApp.Create();
		await using var running = await app.StartAsync();

		// Act
		var result = await Record.ExceptionAsync(app.StartAsync);

		// Assert
		var ex = Assert.IsType<InvalidOperationException>(result);
		Assert.Equal(StartedTwice, ex.Message);
	}

	[Fact]
	public async Task Address_In_Use_Throws_And_Disposes_Services()
	{
		// Arrange
		await using var first = await TestApp.Create().StartAsync();
		var log = new List<string>();
		var app = TestApp.Create(first.Address.ToString());
		app.Builder.Services.AddSingleton(log).AddHostedService<Disposed>();

		// Act
		var result = await Record.ExceptionAsync(app.StartAsync);

		// Assert
		Assert.IsAssignableFrom<IOException>(result);
		// the caller gets no Running to dispose, so StartAsync has to do it, as RunAsync does
		Assert.Equal(["disposed"], log);
	}

	[Fact]
	public async Task Setup_That_Throws_Disposes_Services()
	{
		// Arrange
		var log = new List<string>();
		var app = TestApp.Create();
		app.Builder.Services.AddSingleton(log).AddSingleton<Disposed>();
		app.Use(b =>
		{
			_ = b.ApplicationServices.GetRequiredService<Disposed>();
			throw new InvalidOperationException(Rnd.Str);
		});

		// Act
		var result = await Record.ExceptionAsync(app.StartAsync);

		// Assert
		Assert.IsType<InvalidOperationException>(result);
		// the app is built before it is set up, so a service made by then has to be disposed too
		Assert.Equal(["disposed"], log);
	}
}
