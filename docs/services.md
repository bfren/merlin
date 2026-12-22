# Services

A **service** is something your handlers need, such as a database. You register it once, and Merlin gives it to the handlers that ask for it when the app starts. The examples on this page add to this `Program.cs` (see [Using the examples](README.md#using-the-examples)):

```csharp
using System.Text.Json.Serialization;
using Merlin;
using Merlin.Domain;
using Merlin.Replies;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Wrap;
using Wrap.Extensions;
using Wrap.Linq;

var app = new App(args, AppJson.Default);

app.Register<IPostStore, PostStore>();

await app.RunAsync();

internal sealed record class Post(int Id, string Title);

internal interface IPostStore
{
    Task<Result<Post>> FindAsync(int id, CancellationToken cancellation);
}

internal sealed class PostStore : IPostStore
{
    // a real store would read a database here
    public async Task<Result<Post>> FindAsync(int id, CancellationToken cancellation)
    {
        await Task.Delay(10, cancellation);

        return id == 1
            ? new Post(1, "First post")
            : R.Fail("Post {Id} was not found.", id).WithKind(HttpKind.NotFound);
    }
}

[JsonSerializable(typeof(Post))]
internal sealed partial class AppJson : JsonSerializerContext;
```

`Register<IPostStore, PostStore>()` means "when something asks for an `IPostStore`, give it a `PostStore`". If you have no interface, use `app.Register<PostStore>()`.

There are two ways to give a service to a handler. Use whichever you prefer.

## Endpoint classes

An endpoint class holds related handlers, and its constructor asks for what they need:

```csharp
internal sealed class Posts(IPostStore store)
{
    public Task<Result<Reply>> Get(Req req) =>
        from id in req.Route<int>("id")
        from post in store.FindAsync(id, req.Cancellation)
        from reply in Reply.Json(post)
        select reply;
}
```

Register the class as well, then choose one of its methods for each route:

```csharp
app.Register<Posts>();

app.Router
    .Map("/posts/{id:int}")
        .Get<Posts>(posts => posts.Get);
```

```bash
curl localhost:5000/posts/1
# {"id":1,"title":"First post"}
```

## Methods that make a handler

A method can take the service and return the handler. There is no class to write or register:

```csharp
app.Router
    .Map("/titles/{id:int}")
        .Get<IPostStore>(GetTitle);

static HandlerAsync GetTitle(IPostStore store) =>
    req => from id in req.Route<int>("id")
           from post in store.FindAsync(id, req.Cancellation)
           from reply in Reply.Text(post.Title)
           select reply;
```

## Hooks that need a service

Give the service's type to `Use`. This hook gets .NET's clock, and closes part of the site at night:

```csharp
app.Builder.Services.AddSingleton(TimeProvider.System);

app.Router.Group("/shop")
    .Use<TimeProvider>(OpenFrom9To17)
    .Map("/basket")
        .Get(_ => Reply.Text("Your basket"));

static Hook OpenFrom9To17(TimeProvider clock) =>
    next => req => clock.GetLocalNow().Hour is >= 9 and < 17
        ? next(req)
        : Reply.Text("Closed until 9 o'clock.").AsTask();
```

## One service for the whole app

Merlin gives a handler its services once, when the app starts, and the handler keeps them until it stops. This means that:

- **A service must be a singleton**, which is one object that every request shares. `app.Register` makes one. A scoped or transient service stops the app starting.
- **Several requests use it at once**, so it must be safe to use that way.
- **For something each request needs its own copy of**, such as a database connection, register a singleton that makes them, and make one inside the handler. Examples are Npgsql's `NpgsqlDataSource` and Entity Framework's `IDbContextFactory<T>`.
- **A service that you forget to register** stops the app starting, so you find out straight away: `IPostStore is not registered`.

`app.Builder.Services` is ASP.NET Core's own list of services. Use it for anything `Register` can't do, such as `AddSingleton(TimeProvider.System)` above.

## Configuration

`app.Builder` is ASP.NET Core's `WebApplicationBuilder`, so settings work as they do there. They come from `appsettings.json`, environment variables and the command line:

```csharp
var greeting = app.Builder.Configuration["Greeting"] ?? "Hello";

app.Router
    .Map("/greet")
        .Get(_ => Reply.Text(greeting));
```

```bash
dotnet run -- --Greeting "Good morning"
```

```bash
curl localhost:5000/greet
# Good morning
```

Don't call `app.Builder.Build()`: `RunAsync` does that.

## Logging

Failures and exceptions are logged for you. To write to the log yourself, use `req.Logger`. Set how much is logged on the builder:

```csharp
app.Builder.Logging.SetMinimumLevel(LogLevel.Warning);
```

Requests aren't logged unless you ask for them: [Logging every request](running.md#logging-every-request) says how.

Next: [HTML templates](templates.md).
