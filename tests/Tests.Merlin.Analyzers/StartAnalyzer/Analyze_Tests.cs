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
		[InlineData("_ = app.StartAsync().Result;")]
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
			// the program reaches its end, so the app stops as soon as it has started (#199)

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
		public async Task Statement_With_A_Conditional_Call()
		{
			// the call the compiler sees starts at the dot

			// Act
			var result = await Analyze("public void Start() { app?.StartAsync(); }");

			// Assert
			Assert.Equal(["MERLIN004 .StartAsync()"], result);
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

	public class Lost
	{
		// the result is used, but in a way that leaves nothing to dispose

		[Theory]
		[InlineData("public Task Start() => app.StartAsync();")]
		[InlineData("public Task Start() { return app.StartAsync(); }")]
		[InlineData("public async Task Start() { Task start = app.StartAsync(); await start; }")]
		[InlineData("public Task Start() => Task.WhenAll(app.StartAsync(), Task.Delay(1));")]
		public async Task Handed_On_As_A_Task_With_No_Result(string member)
		{
			// Act
			var result = await Analyze(member);

			// Assert
			Assert.Equal(["MERLIN004 app.StartAsync()"], result);
		}

		[Fact]
		public async Task Only_Whether_It_Started_In_Time_Is_Kept()
		{
			// Act
			var result = await Analyze("public bool Start() => app.StartAsync().Wait(5000);");

			// Assert
			Assert.Equal(["MERLIN004 app.StartAsync()"], result);
		}

		[Theory]
		[InlineData("public async Task<Uri> Start() => (await app.StartAsync()).Address;")]
		[InlineData("public Uri Start() => app.StartAsync().Result.Address;")]
		[InlineData("public async Task Start() { var address = (await app.StartAsync())?.Address; }")]
		[InlineData("public Func<Task<Uri>> Start() => async () => (await app.StartAsync()).Address;")]
		public async Task Only_The_Address_Is_Kept(string member)
		{
			// Act
			var result = await Analyze(member);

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
		[InlineData("_ = (await app.StartAsync())?.DisposeAsync();")]
		[InlineData("var start = app.StartAsync(); await Task.WhenAny(start, Task.Delay(1)); await using var running = await start;")]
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
		[InlineData("public Action Start() => () => app.StartAsync().Wait();")]
		[InlineData("public Action Start() => () => app?.StartAsync().Wait();")]
		[InlineData("public Func<object?> Start() => () => app.StartAsync().Wait(5000);")]
		public async Task Lambda_That_Only_Waits(string member)
		{
			// the last is what the compiler makes of Assert.Throws(() => app.StartAsync().Wait(5000))

			// Act
			var result = await Analyze(member);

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
