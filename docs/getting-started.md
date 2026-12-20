# Getting started

This page builds a small app one step at a time: an API for blog posts, kept in memory. Each step replaces or adds to `Program.cs`, and the whole file is at the end.

## 1. Create the project

You need the [.NET 11 SDK](https://dotnet.microsoft.com/download). Create a console app and add Merlin:

```bash
dotnet new console -o MyApp
cd MyApp
dotnet add package Merlin --prerelease
```

`--prerelease` is needed while Merlin is in beta. The package brings [Wrap](https://github.com/bfren/wrap) and ASP.NET Core with it.

## 2. Say hello

Replace everything in `Program.cs` with:

```csharp
using Merlin;
using Merlin.Replies;

var app = new App(args);

app.Router
    .Map("/")
        .Get(_ => Reply.Text("Hello, world!"));

await app.StartAsync();
```

Run it:

```bash
dotnet run
```

The log says `Now listening on: http://localhost:5000`. Try it from another terminal, or in a browser:

```bash
curl localhost:5000
# Hello, world!
```

- `new App(args)` creates the app.
- `Map("/")` adds a route, and `Get` gives it a **handler**: the function that runs when a `GET` request arrives.
- `StartAsync` starts the app and waits until you stop it with `Ctrl+C`. Add every route above it.

Stop and run the app again after each step below.

## 3. Read a value from the path

Put a parameter in the route with `{name}`, and read it with `req.Route`:

```csharp
using Merlin;
using Merlin.Extensions;
using Merlin.Replies;
using Wrap.Linq;

var app = new App(args);

app.Router
    .Map("/")
        .Get(_ => Reply.Text("Hello, world!"))
    .Map("/hello/{name}")
        .Get(req => from name in req.Route<string>("name")
                    from reply in Reply.Text($"Hello, {name}!")
                    select reply);

await app.StartAsync();
```

```bash
curl localhost:5000/hello/Ben
# Hello, Ben!
```

The handler now takes `req`, the request, and has two steps. Each `from` line runs one step and names its value, and the next line can use it. `select` gives the handler's reply.

Most handlers look like this: read what you need, do something with it, and reply.

## 4. Reply with JSON

Add a type for a post, and a list of the types the app uses as JSON:

```csharp
using System.Text.Json.Serialization;
using Merlin;
using Merlin.Domain;
using Merlin.Extensions;
using Merlin.Replies;
using Wrap;
using Wrap.Linq;

var app = new App(args, AppJson.Default);

app.Router
    .Map("/posts/{id:int}")
        .Get(req => from id in req.Route<int>("id")
                    from post in FindPost(id)
                    from reply in Reply.Json(post)
                    select reply);

await app.StartAsync();

static Result<Post> FindPost(int id) =>
    id == 1
        ? new Post(1, "First post")
        : R.Fail("Post {Id} was not found.", id).WithKind(HttpKind.NotFound);

internal sealed record class Post(int Id, string Title);

[JsonSerializable(typeof(Post))]
internal sealed partial class AppJson : JsonSerializerContext;
```

```bash
curl localhost:5000/posts/1
# {"id":1,"title":"First post"}
```

- **`{id:int}`** only matches a whole number, and gives the handler an `int`. `/posts/abc` doesn't match, so it is a 404.
- **`AppJson`** lists each type the app reads or writes as JSON, with one `[JsonSerializable]` line each. The compiler uses the list to write the JSON code, so Merlin doesn't need reflection. Pass it to `new App`.

## 5. Handle what goes wrong

`FindPost` returns a `Result<Post>`: either a post or a failure. Ask for a post that doesn't exist:

```bash
curl localhost:5000/posts/2
# {"title":"Not Found","status":404,"detail":"Post 2 was not found."}
```

When a step fails, the steps after it are skipped, and Merlin turns the failure into an error reply. `WithKind(HttpKind.NotFound)` makes it a 404. There is no `try`, no `if` and no exception in the handler.

A failure with no kind is a 500. Its message goes to the log but not to the client, because it may hold something private. [Results and failures](wrap.md) explains this in more detail.

## 6. Accept a post

Read a JSON body with `req.Json`. This is the whole app, with the posts kept in a dictionary:

```csharp
using System.Collections.Concurrent;
using System.Text.Json.Serialization;
using Merlin;
using Merlin.Domain;
using Merlin.Extensions;
using Merlin.Replies;
using Wrap;
using Wrap.Linq;

var app = new App(args, AppJson.Default);

var posts = new ConcurrentDictionary<int, Post>
{
    [1] = new Post(1, "First post")
};

app.Router
    .Map("/")
        .Get(_ => Reply.Text("Hello, world!"))
    .Map("/hello/{name}")
        .Get(req => from name in req.Route<string>("name")
                    from reply in Reply.Text($"Hello, {name}!")
                    select reply)
    .Map("/posts/{id:int}")
        .Get(req => from id in req.Route<int>("id")
                    from post in FindPost(id)
                    from reply in Reply.Json(post)
                    select reply)
    .Map("/posts")
        .Post(req => from post in req.Json<Post>()
                     from added in AddPost(post)
                     from reply in Reply.Json(added)
                     select reply with { Status = Status.Created });

await app.StartAsync();

Result<Post> FindPost(int id) =>
    posts.TryGetValue(id, out var post)
        ? post
        : R.Fail("Post {Id} was not found.", id).WithKind(HttpKind.NotFound);

Result<Post> AddPost(Post post) =>
    posts.TryAdd(post.Id, post)
        ? post
        : R.Fail("Post {Id} already exists.", post.Id).WithKind(HttpKind.Conflict);

internal sealed record class Post(int Id, string Title);

[JsonSerializable(typeof(Post))]
internal sealed partial class AppJson : JsonSerializerContext;
```

```bash
curl localhost:5000/posts -H "Content-Type: application/json" -d '{"id":2,"title":"Second post"}'
# {"id":2,"title":"Second post"}

curl localhost:5000/posts/2
# {"id":2,"title":"Second post"}

curl localhost:5000/posts -H "Content-Type: application/json" -d '{"id":2,"title":"Again"}'
# {"title":"Conflict","status":409,"detail":"Post 2 already exists."}

curl localhost:5000/posts -H "Content-Type: application/json" -d 'nonsense'
# {"title":"Bad Request","status":400,"detail":"Request body is not valid JSON at $."}
```

A reply is a record, so `reply with { … }` makes a copy with something changed: here, the status is 201 Created, not 200.

## Which `using` do I need?

| Namespace | Has |
| --- | --- |
| `Merlin` | `App` and `Req` |
| `Merlin.Replies` | `Reply` and `Problem` |
| `Merlin.Extensions` | Methods that read the request, such as `req.Route`, and the standard hooks |
| `Merlin.Domain` | `Status`, `HttpKind`, `Hook`, `Handler` and `HandlerAsync` |
| `Merlin.Plume` | HTML templates: `Html`, `H` and `[Template]` |
| `Merlin.Plume.Extensions` | `Reply.Html` |
| `Wrap` | `Result`, `Maybe`, `R` and `M` |
| `Wrap.Linq` | `from … select` |
| `Wrap.Extensions` | Methods on results, such as `Map`, `Bind` and `UnwrapOr` |

## A bigger example

[`apps/AppBasic`](../apps/AppBasic/Program.cs) is a small app that uses most of Merlin: a base path, groups, hooks, a service, JSON and a template.

Next: [Results and failures](wrap.md).
