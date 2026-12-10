// Merlin: Test Apps
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using AppBasic;
using Merlin;
using Merlin.Extensions;
using Merlin.Replies;
using Wrap;
using Wrap.Linq;

var app = new App(args, Json.Default);
app.Register<ISpeak, Speak>();
app.Register<Clock>();

app.Router.Use<Clock>(Hooks.Timing);
app.Router.Base("/test")
	.Map("/").Use(Hooks.NoStore)
		.Get(Handlers.Home)
	.Map("/hello/{name}").Use(Hooks.NoStore)
		.Get<Speak>(Handlers.SayHello)
		.Post(req => from name in req.Route<string>("name")
					 from json in R.Wrap(new Greeting(name))
					 from reply in Reply.Json(json)
					 select reply)
	.Group("/calculate").Use(Hooks.RequireKey("let-me-in"))
		.Map("/age/{dob:dateonly}")
			.Get(Handlers.CalculateAgeInDays)
		.Map("/nothing/{num:int?}")
			.Get(req => from num in req.RouteOrNone<int>("num")
						from reply in Reply.Text(num.ToString())
						select reply);
;

await app.StartAsync();
