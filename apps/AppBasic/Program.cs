// Merlin: Test Apps
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Text.Json.Serialization;
using Merlin;
using Merlin.Domain;
using Merlin.Extensions;
using Merlin.Replies;
using Wrap;
using Wrap.Linq;

var app = new App(args, AppJson.Default);
app.Register<ISpeak, Speak>();

static Task<Result<Reply>> Home(Req req) =>
	Reply.Text("Home").AsTask();

static HandlerAsync SayHello(ISpeak speak) =>
	req => from name in req.Route<string>("name")
		   from text in R.TryAsync(() => speak.SayHello(name))
		   from reply in Reply.Text(text)
		   select reply;

static Result<Reply> CalculateAgeInDays(Req req) =>
	from dob in req.Route<DateTimeOffset>("dob")
	from age in R.Try(() => (DateTime.Now.Date - dob.Date).Days)
	from text in R.Try(() => $"You are {age} days old.")
	from reply in Reply.Text(text)
	select reply;

app.Router.Base("/test")
	.Map("/")
		.Get(Home)
	.Map("/hello/{name}")
		.Get<Speak>(SayHello)
		.Post(req => from name in req.Route<string>("name")
					 from json in R.Wrap(new Greeting(name))
					 from reply in Reply.Json(json)
					 select reply)
	.Group("/calculate")
		.Map("/age/{dob:datetime}")
			.Get(CalculateAgeInDays)
		.Map("/nothing/{num:int?}")
			.Get(req => from num in req.RouteOrNone<int>("num")
						from reply in Reply.Text(num.ToString())
						select reply);
;

await app.StartAsync();

internal interface ISpeak
{
	public Task<string> SayHello(string name);
}

internal sealed class Speak : ISpeak
{
	public Task<string> SayHello(string name) =>
		Task.FromResult($"Hello, {name}!");
}

internal readonly record struct Greeting(string Hello);

[JsonSerializable(typeof(Greeting))]
internal sealed partial class AppJson : JsonSerializerContext;
