// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Replies;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Merlin.App_Tests;

public partial class RunAsync_Tests
{
	// the other tests start the app with StartAsync, through TestHost, so this is what is left of RunAsync itself (#195)
	public class Started
	{
		[Fact]
		public async Task Completes_When_The_App_Shuts_Down()
		{
			// Arrange
			var (limit, ct) = (TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
			var started = new TaskCompletionSource<IHostApplicationLifetime>(TaskCreationOptions.RunContinuationsAsynchronously);
			var app = TestApp.Create();
			app.Use(b =>
			{
				var lifetime = b.ApplicationServices.GetRequiredService<IHostApplicationLifetime>();
				lifetime.ApplicationStarted.Register(() => started.SetResult(lifetime));
			});

			// Act
			var run = app.RunAsync();
			var lifetime = await started.Task.WaitAsync(limit, ct);
			var early = run.IsCompleted;
			lifetime.StopApplication();
			await run.WaitAsync(limit, ct);

			// Assert
			Assert.False(early);
		}

		[Fact]
		public async Task Starting_Twice_Throws()
		{
			// Arrange
			await using var host = await TestHost.StartAsync(r => r.Map("/").Get(_ => Reply.Text(Rnd.Str)));

			// Act
			// RunAsync isn't async, so the guard throws before a Task is returned
			var result = Record.Exception(() => { _ = host.App.RunAsync(); });

			// Assert
			var ex = Assert.IsType<InvalidOperationException>(result);
			Assert.Equal("You can only start the application once.", ex.Message);
		}

		[Fact]
		public void Setup_That_Throws_Disposes_Services()
		{
			// Arrange
			var log = new List<string>();
			var app = TestApp.Create();
			app.Builder.Services.AddSingleton(log).AddSingleton<StartAsync_Tests.Disposed>();
			app.Use(b =>
			{
				_ = b.ApplicationServices.GetRequiredService<StartAsync_Tests.Disposed>();
				throw new InvalidOperationException(Rnd.Str);
			});

			// Act
			var result = Record.Exception(() => { _ = app.RunAsync(); });

			// Assert
			Assert.IsType<InvalidOperationException>(result);
			// RunAsync only disposes the app once it has run, so a service made while setting it up has to be disposed too
			Assert.Equal(["disposed"], log);
		}
	}
}
