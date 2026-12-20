// Merlin: Test Apps
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin;
using Merlin.Domain;
using Merlin.Replies;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Wrap;
using Wrap.Extensions;
using Wrap.Linq;
using Xunit;

namespace AotSmoke;

/// <summary>
/// A Merlin app on a free loopback port, with a route for each path that touches reflection-sensitive code. It is
/// started once, and every test sends it requests.
/// </summary>
public sealed class RunningApp : IAsyncLifetime
{
	private Func<Task> stop =
		() => Task.CompletedTask;

	public HttpClient Client { get; } =
		new();

	public async ValueTask InitializeAsync()
	{
		var app = new App([], AotJson.Default);
		app.Builder.WebHost.UseUrls("http://127.0.0.1:0");
		_ = app.Builder.Logging.SetMinimumLevel(LogLevel.Error); // the problem reply test logs a warning on purpose

		var started = new TaskCompletionSource<(Uri, IHostApplicationLifetime)>(
			TaskCreationOptions.RunContinuationsAsynchronously
		);
		_ = app.Builder.Services.AddHostedService(sp => new Started(sp, started));
		_ = app.Register<Greeter>();

		app.Router.Use(next => async req =>
			(await next(req)).Map(r => r with { Headers = r.Headers.SetItem("X-Hook", "ran") })
		);
		app.Router
			.Map("/add/{a:int}/{b:int}")
				.Get(req => from a in req.Route<int>("a")
							from b in req.Route<int>("b")
							from reply in Reply.Text($"{a + b}")
							select reply)
			.Map("/greet/{name}")
				.Get<Greeter>(g => req => from name in req.Route<string>("name")
										  from reply in Reply.Text(g.Greet(name))
										  select reply)
			.Map("/json")
				.Post(req => from item in req.Json<Item>()
							 from reply in Reply.Json(item with { Count = item.Count + 1 })
							 select reply)
			.Map("/form")
				.Post(req => from order in req.Form<Order>()
							 from reply in Reply.Json(order)
							 select reply)
			.Map("/fields")
				.Post(req => from name in req.Form<string>("name")
							 from agree in req.FormOrNone<bool>("agree")
							 from ids in req.FormAll<int>("id")
							 from reply in Reply.Text($"{name} {agree.IsTrue()} {string.Join(',', ids)}")
							 select reply)
			.Map("/every-field")
				.Post(req => from form in req.Form()
							 let fields = form
								.OrderBy(x => x.Key)
								.Select(x => $"{x.Key}={string.Join('|', x.Value.ToArray())}")
							 let files = form.Files.Select(x => $"{x.FileName}:{x.Length}")
							 from reply in Reply.Text(string.Join(' ', [.. fields, .. files]))
							 select reply)
			.Map("/page/{title}")
				.Get(req => from title in req.Route<string>("title")
							let page = Views.Page(title, [new("<Pen>", 12), new("Cup", 1)], 13, M.None)
							from reply in Reply.Html(page)
							select reply)
			.Map("/csrf")
				.Use(Hook.Csrf())
				.Post(_ => Reply.Text("changed"))
			.Map("/missing")
				.Get(_ => R.Fail("No such item.").WithKind(HttpKind.NotFound));

		var run = app.RunAsync();

		// surface a startup exception rather than waiting forever
		_ = await Task.WhenAny(started.Task, run);
		if (run.IsCompleted)
		{
			await run;
			throw new InvalidOperationException("The app stopped before it started.");
		}

		var (address, lifetime) = await started.Task;
		Client.BaseAddress = address;
		stop = () =>
		{
			lifetime.StopApplication();
			return run;
		};
	}

	public async ValueTask DisposeAsync()
	{
		Client.Dispose();
		await stop();
	}
}
