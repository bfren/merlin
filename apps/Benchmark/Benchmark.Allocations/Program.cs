// Merlin: Test Apps
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

// Bytes allocated by each step of Merlin's request path, run in a loop on one thread, with no Kestrel.
// Router.Lock, App.Json and App.Adapter are internal or private, so they are reached by reflection. The whole
// request rows call App.Adapter itself, not a copy, so they follow any change to it.

using System.Collections.Immutable;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Merlin;
using Merlin.Domain;
using Merlin.Extensions;
using Merlin.Replies;
using Merlin.Routes;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Wrap.Extensions;
using Wrap.Linq;

const int iterations = 200_000;
string[] paths = ["/plaintext", "/json", "/hello/bob", "/posts/42", "/nope"];

// the same routes as Benchmark.Merlin
var app = new App([], BenchJson.Default);
for (var i = 0; i < 20; i++)
{
	app.Router.Map($"/filler{i}/{{id:int}}").Get(_ => Reply.Text("filler"));
}

app.Router
	.Map("/plaintext").Get(_ => Reply.Text("Hello, World!"))
	.Map("/json").Get(_ => Reply.Json(new Greeting("Hello, World!")))
	.Map("/hello/{name}").Get(req => from name in req.Route<string>("name")
									 from reply in Reply.Text($"Hello, {name}!")
									 select reply)
	.Map("/posts/{id:int}").Get(req => from id in req.Route<int>("id")
									   from reply in Reply.Json(new Post(id, "Post"))
									   select reply);

var json = (JsonSerializerOptions)typeof(App)
	.GetProperty("Json", BindingFlags.NonPublic | BindingFlags.Instance)!
	.GetValue(app)!;
var services = new ServiceCollection();
_ = typeof(Router)
	.GetMethod("Lock", BindingFlags.NonPublic | BindingFlags.Instance)!
	.Invoke(app.Router, [services.BuildServiceProvider(), services]);

var ctx = new DefaultHttpContext();
ctx.Response.Body = Stream.Null;
var logger = NullLogger.Instance;

Console.WriteLine("-- pieces");
Row("Method.Wrap(\"GET\")", () => Method.Wrap("GET"));
Row("\"/hello/bob\".Split('/')", () => _ = "/hello/bob".Split('/', StringSplitOptions.RemoveEmptyEntries));
Row("new Req(...)", () => _ = new Req(ctx, logger, app.Router, RouteValuesDictionary.Empty, json));
Row("RouteValuesDictionary.Empty.Add(name, value)", () => RouteValuesDictionary.Empty.Add("name", "bob"));
Row("Reply.Text(\"Hello, World!\")", () => Reply.Text("Hello, World!"));
Row("  of which: Reply headers (ImmutableDictionary, 3 x Add)", () => ImmutableDictionary<string, string>.Empty
	.Add("Content-Type", "text/plain; charset=utf-8")
	.Add("Server", "Merlin")
	.Add("X-Clacks-Overhead", "GNU Terry Pratchett"));
Row("Reply.Json(new Greeting(..))", () => Reply.Json(new Greeting("Hello, World!")));
Row("Reply.NotFound()", () => Reply.NotFound());
Row("Encoding.UTF8.GetBytes(\"Hello, World!\")", () => Encoding.UTF8.GetBytes("Hello, World!"));
Row("Task.FromResult(Reply.Text(..)) (sync handler)", () => Task.FromResult(Reply.Text("x")));

Reply text = new TextReply("Hello, World!");
Reply greeting = new JsonReply<Greeting>(new Greeting("Hello, World!"));
var notFound = Reply.NotFound();
Row("TextReply.WriteAsync(..)", () => Sync(text.WriteAsync(ctx.Response, json, default)));
Row("JsonReply.WriteAsync(..)", () => Sync(greeting.WriteAsync(ctx.Response, json, default)));
Row("NotFound reply WriteAsync(..)", () => Sync(notFound.BindAsync(r => r.WriteAsync(ctx.Response, json, default))));

Console.WriteLine("-- Router.Match (method already wrapped)");
foreach (var path in paths)
{
	Row($"Router.Match(GET, {path})", () => app.Router.Match(Method.Get, path));
}

// App.Adapter itself, as a delegate made once, so calling it allocates nothing of its own
var adapter = typeof(App)
	.GetMethod("Adapter", BindingFlags.NonPublic | BindingFlags.Instance)!
	.CreateDelegate<Func<HttpContext, ILogger, Task>>(app);

Console.WriteLine("-- whole request, through App.Adapter (body written to Stream.Null)");
foreach (var path in paths)
{
	var requestPath = new PathString(path);
	Row($"App.Adapter(GET {path})", () =>
	{
		// Kestrel starts each request with no response headers
		ctx.Response.Headers.Clear();
		ctx.Request.Method = HttpMethods.Get;
		ctx.Request.Path = requestPath;
		Sync(adapter(ctx, logger));
	});
}

Console.WriteLine("-- whole request, with a header set before Merlin (as CORS middleware would)");
var plaintext = new PathString("/plaintext");
Row("App.Adapter(GET /plaintext) + Vary: Origin", () =>
{
	ctx.Response.Headers.Clear();
	ctx.Response.Headers.Vary = "Origin";
	ctx.Request.Method = HttpMethods.Get;
	ctx.Request.Path = plaintext;
	Sync(adapter(ctx, logger));
});

// print the average bytes allocated by one call
static void Row(string what, Action action)
{
	// warm up, so tiered compilation has finished
	for (var i = 0; i < 10_000; i++)
	{
		action();
	}

	var before = GC.GetAllocatedBytesForCurrentThread();
	for (var i = 0; i < iterations; i++)
	{
		action();
	}

	var perCall = (GC.GetAllocatedBytesForCurrentThread() - before) / iterations;
	Console.WriteLine($"{perCall,6} B  {what}");
}

// allocations are counted on this thread, so every task must complete without leaving it
static void Sync(Task task)
{
	if (!task.IsCompleted)
	{
		throw new InvalidOperationException("Completed asynchronously.");
	}

	task.GetAwaiter().GetResult();
}
