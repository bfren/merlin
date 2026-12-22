// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Microsoft.CodeAnalysis;

namespace Merlin.Analyzers.StartAnalyzer_Tests;

public class Analyze_Tests
{
	/// <summary>
	/// Analyze some members of a class that has an <c>app</c>.
	/// </summary>
	private static Task<string[]> Analyze(string members) =>
		AnalyzerRunner.Analyze(new StartAnalyzer(), OutputKind.DynamicallyLinkedLibrary, $$"""
			public class Site(App app)
			{
				public App App => app;

				{{members}}
			}
			""");

	public class Thrown_Away
	{
		[Theory]
		[InlineData("await app.StartAsync();")]
		[InlineData("await app.StartAsync().ConfigureAwait(false);")]
		[InlineData("await (app.StartAsync());")]
		[InlineData("_ = await app.StartAsync();")]
		[InlineData("_ = app.StartAsync();")]
		[InlineData("app.StartAsync();")]
		[InlineData("app.StartAsync().Wait();")]
		[InlineData("app.StartAsync().GetAwaiter().GetResult();")]
		[InlineData("await app.StartAsync().WaitAsync(TimeSpan.FromSeconds(1));")]
		public async Task Statement(string statement)
		{
			// Act
			var result = await Analyze($$"""
				public async Task Start()
				{
					{{statement}}
					await Task.Yield();
				}
				""");

			// Assert
			Assert.Equal(["MERLIN004 app.StartAsync()"], result);
		}

		[Fact]
		public async Task Program()
		{
			// this is Program.cs from a beta, when StartAsync was the name of RunAsync: it still builds, but the app
			// stops as soon as it has started (#199)

			// Act
			var result = await AnalyzerRunner.GetDiagnostics(new StartAnalyzer(), OutputKind.ConsoleApplication, """
				var app = new App(args);
				await app.StartAsync();
				""");

			// Assert
			var warning = Assert.Single(result);
			Assert.Equal("MERLIN004", warning.Id);
			Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
			Assert.Contains("RunAsync", warning.GetMessage(), StringComparison.Ordinal);
		}

		[Fact]
		public async Task Method_With_An_Expression_Body()
		{
			// Act
			var result = await Analyze("public async Task Start() => await app.StartAsync();");

			// Assert
			Assert.Equal(["MERLIN004 app.StartAsync()"], result);
		}

		[Fact]
		public async Task Statement_In_A_Lambda()
		{
			// Act
			var result = await Analyze("public Func<Task> Start() => async () => { await app.StartAsync(); };");

			// Assert
			Assert.Equal(["MERLIN004 app.StartAsync()"], result);
		}
	}

	public class Silent
	{
		[Theory]
		[InlineData("await using var running = await app.StartAsync();")]
		[InlineData("await using (await app.StartAsync()) { }")]
		[InlineData("var running = await app.StartAsync(); await running.DisposeAsync();")]
		[InlineData("var start = app.StartAsync(); await using var running = await start;")]
		[InlineData("await (await app.StartAsync()).DisposeAsync();")]
		[InlineData("Console.WriteLine((await app.StartAsync()).Address);")]
		[InlineData("await using var running = app.StartAsync().GetAwaiter().GetResult();")]
		public async Task Result_Is_Used(string statements)
		{
			// Act
			var result = await Analyze($$"""
				public async Task Start()
				{
					{{statements}}
				}
				""");

			// Assert
			Assert.Empty(result);
		}

		[Theory]
		[InlineData("public Task<App.Running> Start() => app.StartAsync();")]
		[InlineData("public async Task<App.Running> Start() => await app.StartAsync();")]
		[InlineData("public Func<Task<App.Running>> Start() => app.StartAsync;")]
		public async Task Result_Is_Returned(string member)
		{
			// Act
			var result = await Analyze(member);

			// Assert
			Assert.Empty(result);
		}

		[Theory]
		[InlineData("async () => await app.StartAsync()")]
		[InlineData("async () => _ = await app.StartAsync()")]
		[InlineData("() => app.StartAsync()")]
		public async Task Lambda_With_An_Expression_Body(string lambda)
		{
			// a test that an app fails to start passes one of these to Assert.ThrowsAsync, and there is no result to keep

			// Act
			var result = await Analyze($"public Func<Task> Start() => {lambda};");

			// Assert
			Assert.Empty(result);
		}

		[Theory]
		[InlineData("await app.RunAsync();")]
		[InlineData("await app.Builder.Build().StartAsync();")]
		public async Task Other_Methods(string statement)
		{
			// the second is ASP.NET Core's StartAsync, which returns nothing to keep

			// Act
			var result = await Analyze($$"""
				public async Task Start()
				{
					{{statement}}
				}
				""");

			// Assert
			Assert.Empty(result);
		}
	}
}
