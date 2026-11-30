// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Domain;
using Merlin.Replies;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Wrap;

namespace Merlin.App_Tests;

public partial class StartAsync_Tests
{
	public class Dependencies
	{
		public sealed record class Greeting(string Text);

		public sealed record class Needy(Greeting Greeting);

		public sealed class Scoped;

		// related handlers in a class whose constructor takes their dependencies (stage 1 endpoint classes)
		public sealed class GreetingEndpoints(Greeting greeting)
		{
			public Task<Result<Reply>> Get(Req _) =>
				Task.FromResult(Reply.Text(greeting.Text));

			public Task<Result<Reply>> Post(Req _) =>
				Task.FromResult(Reply.Text(greeting.Text.ToUpperInvariant()));
		}

		[Fact]
		public async Task Singleton_Endpoint_Class_Methods_Reach_Routes_Through_Factories()
		{
			// Arrange
			var text = Rnd.Str;
			await using var host = await TestHost.StartAsync(
				r => r.Map("/")
					.Get(c => c.Get<GreetingEndpoints>().Get)
					.Post(c => c.Get<GreetingEndpoints>().Post),
				s => s.AddSingleton(new Greeting(text)).AddSingleton<GreetingEndpoints>()
			);

			// Act
			var (_, get, _) = await host.SendAsync(Method.Get, "/");
			var (_, post, _) = await host.SendAsync(Method.Post, "/");

			// Assert
			Assert.Equal(text, get);
			Assert.Equal(text.ToUpperInvariant(), post);
		}

		[Fact]
		public async Task Singleton_Endpoint_Class_Methods_Reach_Routes_Through_Generic_Overloads()
		{
			// Arrange
			var text = Rnd.Str;
			await using var host = await TestHost.StartAsync(
				r => r.Map("/")
					.Get<GreetingEndpoints>(e => e.Get)
					.Post<GreetingEndpoints>(e => e.Post),
				s => s.AddSingleton(new Greeting(text)).AddSingleton<GreetingEndpoints>()
			);

			// Act
			var (_, get, _) = await host.SendAsync(Method.Get, "/");
			var (_, post, _) = await host.SendAsync(Method.Post, "/");

			// Assert
			Assert.Equal(text, get);
			Assert.Equal(text.ToUpperInvariant(), post);
		}

		[Fact]
		public async Task Endpoint_Class_Is_Resolved_Once_Across_Routes_And_Requests()
		{
			// Arrange
			var created = 0;
			await using var host = await TestHost.StartAsync(
				r => r.Map("/")
					.Get<GreetingEndpoints>(e => e.Get)
					.Post<GreetingEndpoints>(e => e.Post),
				s => s.AddSingleton(new Greeting(Rnd.Str)).AddSingleton(sp =>
				{
					created++;
					return new GreetingEndpoints(sp.GetRequiredService<Greeting>());
				})
			);

			// Act
			_ = await host.SendAsync(Method.Get, "/");
			_ = await host.SendAsync(Method.Post, "/");
			_ = await host.SendAsync(Method.Get, "/");

			// Assert
			Assert.Equal(1, created);
		}

		[Fact]
		public async Task Unregistered_Endpoint_Class_Fails_StartAsync()
		{
			// Arrange
			static Task<TestHost> start() => TestHost.StartAsync(
				r => r.Map("/").Get<GreetingEndpoints>(e => e.Get),
				s => s.AddSingleton(new Greeting(Rnd.Str))
			);

			// Act
			var ex = await Assert.ThrowsAsync<InvalidOperationException>(start);

			// Assert
			Assert.Contains(nameof(GreetingEndpoints), ex.InnerException?.Message);
		}

		[Fact]
		public async Task Scoped_Endpoint_Class_Fails_StartAsync()
		{
			// Arrange
			static Task<TestHost> start() => TestHost.StartAsync(
				r => r.Map("/").Get<GreetingEndpoints>(e => e.Get),
				s => s.AddSingleton(new Greeting(Rnd.Str)).AddScoped<GreetingEndpoints>()
			);

			// Act
			var ex = await Assert.ThrowsAsync<InvalidOperationException>(start);

			// Assert
			Assert.Contains(nameof(GreetingEndpoints), ex.InnerException?.Message);
		}

		// a handler whose dependency is visible in its signature, as the design intends
		private static HandlerAsync Greet(Greeting greeting) =>
			_ => Task.FromResult(Reply.Text(greeting.Text));

		[Fact]
		public async Task Service_Registered_In_Builder_Reaches_Handler()
		{
			// Arrange
			var text = Rnd.Str;
			await using var host = await TestHost.StartAsync(
				r => r.Map("/").Get(c => Greet(c.Get<Greeting>())),
				s => s.AddSingleton(new Greeting(text))
			);

			// Act
			var (response, body, _) = await host.SendAsync(Method.Get, "/");

			// Assert
			Assert.Equal(200, (int)response.StatusCode);
			Assert.Equal(text, body);
		}

		[Fact]
		public async Task Factory_Runs_Once_Across_Requests()
		{
			// Arrange
			var calls = 0;
			await using var host = await TestHost.StartAsync(
				r => r.Map("/").Get(c =>
				{
					calls++;
					return Greet(c.Get<Greeting>());
				}),
				s => s.AddSingleton(new Greeting(Rnd.Str))
			);

			// Act
			_ = await host.SendAsync(Method.Get, "/");
			_ = await host.SendAsync(Method.Get, "/");
			_ = await host.SendAsync(Method.Head, "/");

			// Assert
			Assert.Equal(1, calls);
		}

		[Fact]
		public async Task Missing_Service_Fails_StartAsync()
		{
			// Arrange
			static Task<TestHost> start() => TestHost.StartAsync(r => r.Map("/greet").Get(c => Greet(c.Get<Greeting>())));

			// Act
			var result = await Record.ExceptionAsync(start);

			// Assert
			var ex = Assert.IsType<InvalidOperationException>(result);
			Assert.Contains("GET", ex.Message);
			Assert.Contains("/greet", ex.Message);
			_ = Assert.IsType<InvalidOperationException>(ex.InnerException);
		}

		[Fact]
		public async Task Scoped_Service_From_Factory_Fails_StartAsync()
		{
			// Arrange
			static Task<TestHost> start() => TestHost.StartAsync(
				r => r.Map("/").Get(c =>
				{
					_ = c.Get<Scoped>();
					return Greet(new(Rnd.Str));
				}),
				s => s.AddScoped<Scoped>()
			);

			// Act
			var result = await Record.ExceptionAsync(start);

			// Assert
			var ex = Assert.IsType<InvalidOperationException>(result);
			var inner = Assert.IsType<InvalidOperationException>(ex.InnerException);
			Assert.Contains("scoped", inner.Message, StringComparison.OrdinalIgnoreCase);
		}

		[Fact]
		public async Task Scope_Factory_From_Factory_Fails_StartAsync()
		{
			// Arrange: a scope from the app's scope factory would hand out scoped services
			Scoped? leaked = null;
			Task<TestHost> start() => TestHost.StartAsync(
				r => r.Map("/").Get(c =>
				{
					leaked = c.Get<IServiceScopeFactory>().CreateScope().ServiceProvider.GetRequiredService<Scoped>();
					return Greet(new(Rnd.Str));
				}),
				s => s.AddScoped<Scoped>()
			);

			// Act
			var result = await Record.ExceptionAsync(start);

			// Assert
			var ex = Assert.IsType<InvalidOperationException>(result);
			var inner = Assert.IsType<InvalidOperationException>(ex.InnerException);
			Assert.Contains(nameof(IServiceScopeFactory), inner.Message);
			Assert.Null(leaked);
		}

		[Fact]
		public async Task Service_Provider_From_Factory_Fails_StartAsync()
		{
			// Arrange
			static Task<TestHost> start() => TestHost.StartAsync(r => r.Map("/").Get(c =>
			{
				_ = c.Get<IServiceProvider>();
				return Greet(new(Rnd.Str));
			}));

			// Act
			var result = await Record.ExceptionAsync(start);

			// Assert
			var ex = Assert.IsType<InvalidOperationException>(result);
			var inner = Assert.IsType<InvalidOperationException>(ex.InnerException);
			Assert.Contains(nameof(IServiceProvider), inner.Message);
		}

		[Fact]
		public async Task Logger_Reaches_Factory()
		{
			// Arrange: ILogger<T> is registered by its open definition, ILogger<>
			object? logger = null;
			await using var host = await TestHost.StartAsync(r => r.Map("/").Get(c =>
			{
				logger = c.Get<ILogger<Scoped>>();
				return Greet(new(Rnd.Str));
			}));

			// Act
			_ = await host.SendAsync(Method.Get, "/");

			// Assert
			_ = Assert.IsType<ILogger<Scoped>>(logger, exactMatch: false);
		}

		[Fact]
		public async Task Transient_Service_From_Factory_Fails_StartAsync()
		{
			// Arrange
			static Task<TestHost> start() => TestHost.StartAsync(
				r => r.Map("/").Get(c => Greet(c.Get<Greeting>())),
				s => s.AddTransient(_ => new Greeting(Rnd.Str))
			);

			// Act
			var result = await Record.ExceptionAsync(start);

			// Assert
			var ex = Assert.IsType<InvalidOperationException>(result);
			var inner = Assert.IsType<InvalidOperationException>(ex.InnerException);
			Assert.Contains(nameof(ServiceLifetime.Transient), inner.Message);
		}

		[Fact]
		public async Task Singleton_Registered_By_Extension_Method_Reaches_Factory()
		{
			// Arrange
			Greeting? resolved = null;
			var greeting = new Greeting(Rnd.Str);

			// Act
			await using var host = await TestHost.StartAsync(
				r => r.Map("/").Get(c =>
				{
					resolved = c.Get<Greeting>();
					return Greet(resolved);
				}),
				s => s.AddGreeting(greeting)
			);

			// Assert
			Assert.Same(greeting, resolved);
		}

		[Fact]
		public async Task Registration_With_Missing_Dependency_Fails_StartAsync()
		{
			// Arrange
			static Task<TestHost> start() => TestHost.StartAsync(
				r => r.Map("/").Get(_ => Reply.Text(Rnd.Str)),
				s => s.AddSingleton<Needy>()
			);

			// Act
			var result = await Record.ExceptionAsync(start);

			// Assert
			_ = Assert.IsType<AggregateException>(result);
		}
	}
}

// stands in for a library's AddX() extension method
internal static class GreetingServiceCollectionExtensions
{
	public static IServiceCollection AddGreeting(this IServiceCollection services, StartAsync_Tests.Dependencies.Greeting greeting) =>
		services.AddSingleton(greeting);
}
