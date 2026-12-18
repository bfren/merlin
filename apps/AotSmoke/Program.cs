// Merlin: Test Apps
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Net;
using System.Runtime;
using AotSmoke;
using Merlin;
using Merlin.Domain;
using Merlin.Extensions;
using Merlin.Plume.Extensions;
using Merlin.Replies;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Wrap;
using Wrap.Extensions;
using Wrap.Linq;

// A Merlin app on a free loopback port, with a route for each path that touches reflection-sensitive code
var app = new App(args, AotJson.Default);
app.Builder.WebHost.UseUrls("http://127.0.0.1:0");
_ = app.Builder.Logging.SetMinimumLevel(LogLevel.Error); // the problem reply check logs a warning on purpose

var started = new TaskCompletionSource<(Uri, IHostApplicationLifetime)>(TaskCreationOptions.RunContinuationsAsynchronously);
_ = app.Builder.Services.AddHostedService(sp => new Started(sp, started));
_ = app.Register<Greeter>();

app.Router.Use(next => async req => (await next(req)).Map(r => r with { Headers = r.Headers.SetItem("X-Hook", "ran") }));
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
	.Map("/page/{title}")
		.Get(req => from title in req.Route<string>("title")
					let page = Views.Page(title, [new("<Pen>", 12), new("Cup", 1)], 13, M.None)
					from reply in Reply.Html(page)
					select reply)
	.Map("/missing")
		.Get(_ => R.Fail("No such item.").WithKind(HttpKind.NotFound));

var run = app.StartAsync();
_ = await Task.WhenAny(started.Task, run);
if (run.IsCompleted)
{
	await run;
	Console.Error.WriteLine("FAILED: the app stopped before it started.");
	return 1;
}

var (address, lifetime) = await started.Task;
using var client = new HttpClient { BaseAddress = address };

// Each check sends a request to the native app and returns false on a wrong reply
(string Name, Func<Task<bool>> Check)[] checks =
[
	("Server GC is on, from the package's buildTransitive targets", () =>
		Task.FromResult(GCSettings.IsServerGC)
	),
	("App.Version is the packed version, without the commit", async () =>
		App.Version == (await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Version"))).Trim()
	),
	("A typed route param is parsed", async () =>
		await client.GetStringAsync("/add/2/3") == "5"
	),
	("A handler factory resolves a registered singleton", async () =>
		await client.GetStringAsync("/greet/Ben") == "Hello, Ben!"
	),
	("A hook adds a header", async () =>
	{
		using var response = await client.GetAsync("/add/1/1");
		return response.Headers.TryGetValues("X-Hook", out var v) && v.Single() == "ran";
	}),
	("req.Json<T>() reads a body and a JsonReply<T> writes it", async () =>
	{
		using var content = new StringContent("""{"name":"Pen","count":2}""", null, "application/json");
		using var response = await client.PostAsync("/json", content);
		return await response.Content.ReadAsStringAsync() == """{"name":"Pen","count":3}""";
	}),
	("req.Form<T>() binds a form, nested object included", async () =>
	{
		using var content = new FormUrlEncodedContent([new("name", "Pen"), new("count", "2"), new("address.city", "Leeds")]);
		using var response = await client.PostAsync("/form", content);
		return await response.Content.ReadAsStringAsync() == """{"name":"Pen","count":2,"address":{"city":"Leeds"}}""";
	}),
	("req.Form<T>(name), FormOrNone<T> and FormAll<T> read single fields from one body", async () =>
	{
		using var content = new FormUrlEncodedContent([new("name", "Pen"), new("agree", "on"), new("id", "1"), new("id", "2")]);
		using var response = await client.PostAsync("/fields", content);
		return await response.Content.ReadAsStringAsync() == "Pen True 1,2";
	}),
	("A .plume template from the package's generator renders, encodes its values and tests a Maybe", async () =>
		await client.GetStringAsync("/page/a&b") == "<h1>a&amp;b</h1>\n<ul>\n  <li>&lt;Pen&gt;: 0012</li>\n  <li>one</li>\n</ul>\n<p>13</p>\n"
	),
	("A Failure becomes a problem reply", async () =>
	{
		using var response = await client.GetAsync("/missing");
		var body = await response.Content.ReadAsStringAsync();
		return response.StatusCode == HttpStatusCode.NotFound
			&& response.Content.Headers.ContentType?.MediaType == "application/problem+json"
			&& body.Contains("\"detail\":\"No such item.\"", StringComparison.Ordinal);
	})
];

var failed = new List<string>();
foreach (var (name, check) in checks)
{
	if (!await Run(check))
	{
		failed.Add(name);
	}
}

failed.ForEach(f => Console.Error.WriteLine($"FAILED: {f}"));
Console.WriteLine($"{checks.Length - failed.Count} of {checks.Length} AOT checks passed.");

lifetime.StopApplication();
await run;
return failed.Count == 0 ? 0 : 1;

static async Task<bool> Run(Func<Task<bool>> check)
{
	try
	{
		return await check();
	}
	catch (Exception e)
	{
		Console.Error.WriteLine(e);
		return false;
	}
}
