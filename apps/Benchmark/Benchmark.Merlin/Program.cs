// Merlin Test Applications
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin;
using Merlin.Extensions;
using Merlin.Replies;
using Wrap;
using Wrap.Linq;

// the same routes as Benchmark.AspNet: 20 filler routes, so the router has a realistic number to search
var app = new App(args, BenchJson.Default);
for (var i = 0; i < 20; i++)
{
	app.Router.Map($"/filler{i}/{{id:int}}").Get(_ => Reply.Text("filler"));
}

app.Router
	.Map("/__alloc").Get(_ => Reply.Text(Probe.Allocated()))
	.Map("/__gc").Get(_ => Reply.Text(Probe.Gc()))
	.Map("/plaintext").Get(_ => Reply.Text("Hello, World!"))
	.Map("/json").Get(_ => Reply.Json(new Greeting("Hello, World!")))
	.Map("/hello/{name}").Get(req => from name in req.Route<string>("name")
									 from reply in Reply.Text($"Hello, {name}!")
									 select reply)
	.Map("/posts/{id:int}").Get(req => from id in req.Route<int>("id")
									   from reply in Reply.Json(new Post(id, "Post"))
									   select reply);

await app.StartAsync();
