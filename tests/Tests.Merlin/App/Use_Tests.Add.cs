// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Replies;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace Merlin.App_Tests;

public partial class Use_Tests
{
	public class Add
	{
		public interface IService;

		public sealed class First : IService;

		public sealed class Second : IService;

		public sealed class Third : IService;

		[Fact]
		public void Is_Called_Straight_Away()
		{
			// Arrange
			var app = new App([]);

			// Act
			_ = app.Use(s => s.AddSingleton<First>(), _ => { });

			// Assert
			_ = Assert.Single(app.Builder.Services, d => d.ServiceType == typeof(First));
		}

		[Fact]
		public void Registers_In_Call_Order()
		{
			// Arrange
			var app = new App([]);

			// Act
			_ = app.Builder.Services.AddSingleton<IService, First>();
			_ = app.Use(s => s.AddSingleton<IService, Second>(), _ => { });
			_ = app.Builder.Services.AddSingleton<IService, Third>();

			// Assert
			var types = app.Builder.Services.Where(d => d.ServiceType == typeof(IService)).Select(d => d.ImplementationType);
			Assert.Equal([typeof(First), typeof(Second), typeof(Third)], types);
		}

		[Fact]
		public async Task Service_Can_Be_Used_By_Endpoint_Class()
		{
			// Arrange
			First? resolved = null;

			// Act
			await using var host = await TestHost.StartAsync(
				r => r.Map("/").Get<First>(f => { resolved = f; return _ => Task.FromResult(Reply.Text(Rnd.Str)); }),
				setup: app => app.Use(s => s.AddSingleton<First>(), _ => { })
			);

			// Assert
			Assert.NotNull(resolved);
		}

		[Fact]
		public async Task With_Use_Answers_Cors_Preflight()
		{
			// Arrange
			var origin = $"https://{Rnd.Str.ToLowerInvariant()}.test";
			var counter = new Counter();
			await using var host = await TestHost.StartAsync(
				Counted(Rnd.Str, counter),
				setup: app => app.Use(
					s => s.AddCors(o => o.AddDefaultPolicy(p => p.WithOrigins(origin).WithMethods("GET"))),
					b => b.UseCors()
				)
			);
			var request = new HttpRequestMessage(HttpMethod.Options, "/");
			request.Headers.Add("Origin", origin);
			request.Headers.Add("Access-Control-Request-Method", "GET");

			// Act
			var (response, _, _) = await host.SendAsync(request);

			// Assert
			Assert.Equal(204, (int)response.StatusCode);
			Assert.Equal(origin, Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
			Assert.Equal(0, counter.Value);
		}

		[Fact]
		public async Task That_Throws_Leaves_Middleware_Out()
		{
			// Arrange
			var exception = new InvalidOperationException(Rnd.Str);
			var used = false;
			var thrown = default(Exception);

			// Act
			await using var host = await TestHost.StartAsync(
				r => r.Map("/").Get(_ => Reply.Text(Rnd.Str)),
				setup: app => thrown = Record.Exception(() => app.Use(_ => throw exception, _ => used = true))
			);

			// Assert
			Assert.Same(exception, thrown);
			Assert.False(used);
		}

		[Fact]
		public async Task After_StartAsync_Throws_Without_Calling_Add()
		{
			// Arrange
			var called = false;
			await using var host = await TestHost.StartAsync(r => r.Map("/").Get(_ => Reply.Text(Rnd.Str)));

			// Act
			var result = Record.Exception(() => host.App.Use(_ => called = true, _ => { }));

			// Assert
			var ex = Assert.IsType<InvalidOperationException>(result);
			Assert.Equal("You must add middleware before starting the App.", ex.Message);
			Assert.False(called);
		}
	}
}
