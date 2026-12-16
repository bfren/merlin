// Merlin: Test Apps
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using AppBasic;
using Merlin;
using Merlin.Extensions;
using Merlin.Plume;
using Merlin.Plume.Extensions;
using Merlin.Replies;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Wrap;
using Wrap.Linq;

var app = new App(args, Json.Default);

// register ASP.NET middleware and services
app.Use(
	s => s.AddCors(),
	b => b.UseCors()
);

// register singletons with the dependency provider
app.Register<ISpeak, Speak>();
app.Register<Clock>();

// add a URL prefix and middleware that runs on every request
app.Router.Base("/test")
	.Use<Clock>(Hooks.Timing);

// map various methods, hooks can be added to all methods mapped to a URL template
app.Router
	.Map("/")
		.Use(Hooks.NoStore)
		.Get(Handlers.Home)
	.Map("/hello/{name}")
		.Use(Hooks.NoStore)
		.Get<Speak>(Handlers.SayHello)
		.Post(req => from name in req.Route<string>("name")
					 from json in R.Wrap(new Greeting(name))
					 from reply in Reply.Json(json)
					 select reply)
	.Map("/plume/{name}")
		.Get(req => from name in req.Route<string>("name")
					from text in req.QueryOrNone<string>("text")
					let view = Views.Index(name, text)
					from reply in Reply.Html(view)
					select reply)
	.Map("/today")
		.Post(_ => Reply.Html(H.Of($"""
			<h1>Today</h1>
			<p>{DateTime.Now:d}</p>
			""")));

// create a group and apply a hook to every request within the group
app.Router.Group("/calculate")
	.Use(Hooks.RequireKey("let-me-in"))
	.Map("/age/{dob:dateonly}")
		.Get(Handlers.CalculateAgeInDays)
	.Map("/nothing/{num:int?}")
		.Get(req => from num in req.RouteOrNone<int>("num")
					from reply in Reply.Text(num.ToString())
					select reply);

await app.StartAsync();
