// Merlin Test Applications
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

// ASP.NET Core Minimal APIs with the same routes as Benchmark.Merlin, or a single app.Run delegate with RAW=1
var builder = WebApplication.CreateSlimBuilder(args);
builder.WebHost.ConfigureKestrel(o => o.AddServerHeader = false);
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.TypeInfoResolverChain.Insert(0, BenchJson.Default));
var app = builder.Build();

if (Environment.GetEnvironmentVariable("RAW") == "1")
{
	// one terminal delegate and no routing: ASP.NET Core hosting alone, the floor for allocations
	app.Run(ctx => ctx.Response.WriteAsync(ctx.Request.Path.Value switch
	{
		"/__alloc" => Probe.Allocated(),
		"/__gc" => Probe.Gc(),
		_ => "Hello, World!"
	}));
	app.Run();
	return;
}

for (var i = 0; i < 20; i++)
{
	app.MapGet($"/filler{i}/{{id:int}}", (int id) => "filler");
}

app.MapGet("/__alloc", Probe.Allocated);
app.MapGet("/__gc", Probe.Gc);
app.MapGet("/plaintext", () => "Hello, World!");
app.MapGet("/json", () => new Greeting("Hello, World!"));
app.MapGet("/hello/{name}", (string name) => $"Hello, {name}!");
app.MapGet("/posts/{id:int}", (int id) => new Post(id, "Post"));

app.Run();
