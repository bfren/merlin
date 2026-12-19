# Services

A handler gets what it needs by closure, when the app starts, not from a service provider on each request. Its dependencies are then plain parameters, which a test can fill with fakes.

## Endpoint classes

An endpoint class holds related handlers, and its constructor takes what they need. Register it, and what it needs, as singletons, then map a route to one of its handlers:

```csharp
internal sealed class Posts(IPostStore store)
{
    public Task<Result<Reply>> Get(Req req) =>
        from id in req.Route<int>("id")
        from post in store.FindAsync(id, req.Cancellation)
        from reply in Reply.Json(post)
        select reply;
}

app.Register<IPostStore, PostStore>();
app.Register<Posts>();

app.Router
    .Map("/posts/{id:int}")
        .Get<Posts>(posts => posts.Get);
```

## Handler factories

A static method that takes the service and returns a handler works the same way, without a class:

```csharp
static HandlerAsync GetPost(IPostStore store) =>
    req => from id in req.Route<int>("id")
           from post in store.FindAsync(id, req.Cancellation)
           from reply in Reply.Json(post)
           select reply;

app.Router
    .Map("/posts/{id:int}")
        .Get<IPostStore>(GetPost);
```

## Rules

- **Singletons only.** Each handler is made once, so it keeps its services for the life of the app. For something used once per request, such as a database connection, register a singleton that makes them (`NpgsqlDataSource`, `IDbContextFactory<T>`, `Func<T>`) and open one inside the handler.
- **Missing services stop the app starting.** `StartAsync` makes every handler, so a service that isn't registered fails there, not on the first request.
- `app.Register<T>()` and `app.Register<TService, TImplementation>()` add singletons. For anything else, use `app.Builder.Services`, and `app.Use(services => …, app => …)` for middleware that needs services.
- Hooks that need a service are added with `Use<T>`, in the same way.

## Configuration and logging

`app.Builder` is ASP.NET Core's `WebApplicationBuilder`, so configuration and logging work as they do there:

```csharp
var greeting = app.Builder.Configuration["Greeting"] ?? "Hello";
app.Builder.Logging.SetMinimumLevel(LogLevel.Warning);
```

Merlin calls `Build()` itself, in `StartAsync`, so don't call it yourself.

Next: [HTML templates](templates.md).
