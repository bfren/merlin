# Routing

A route is a path, an HTTP method and the handler that runs for them. The examples on this page add to this `Program.cs` (see [Using the examples](README.md#using-the-examples)):

```csharp
using System.Net;
using Merlin;
using Merlin.Domain;
using Merlin.Replies;
using Wrap;
using Wrap.Extensions;
using Wrap.Linq;

var app = new App(args);

await app.RunAsync();
```

## Adding routes

`Map` takes the route's path, called its **template**. Then add a handler for each HTTP method: `Get`, `Post`, `Put`, `Patch`, `Delete`, `Head` or `Trace`. The next `Map` starts another route:

```csharp
app.Router
    .Map("/notes")
        .Get(_ => Reply.Text("All notes"))
        .Post(_ => Reply.Text("Added a note"))
    .Map("/notes/{id:int}")
        .Get(req => from id in req.Route<int>("id")
                    from reply in Reply.Text($"Note {id}")
                    select reply)
        .Delete(_ => Reply.NoContent());
```

- A path that matches a route, but not its methods, is a 405. Its `Allow` header lists the methods that would work.
- Any other path is a 404.
- HTTP methods are case sensitive, so a request sent as `get` doesn't use the `GET` handler, and is a 405.
- A `HEAD` request uses the `GET` handler, unless the route has its own `Head` handler. The reply has no body.

A mistake in a route stops the app starting, so you find it straight away. Mistakes include a template that can't be read, an unknown type, and the same method twice on one template.

## Handlers

A handler takes a `Req` and returns a `Result<Reply>`, or a `Task` of one if it waits for something:

```csharp
public delegate Result<Reply> Handler(Req req);
public delegate Task<Result<Reply>> HandlerAsync(Req req);
```

You can write a handler as a lambda, as above, or as a method, which keeps the routes short:

```csharp
app.Router
    .Map("/square/{n:int}")
        .Get(Square)
    .Map("/wait")
        .Get(Wait);

static Result<Reply> Square(Req req) =>
    from n in req.Route<int>("n")
    from reply in Reply.Text($"{n * n}")
    select reply;

static async Task<Result<Reply>> Wait(Req req)
{
    await Task.Delay(100, req.Cancellation);
    return Reply.Text("Done");
}
```

## Parameters

| Template | Matches |
| --- | --- |
| `/about` | `/about`, in upper or lower case |
| `/posts/{slug}` | Any one part of a path, as a `string` |
| `/posts/{id:int}` | One part that is an `int` |
| `/posts/{page:int?}` | `/posts` and `/posts/2`. An optional parameter must come last and have a type |
| `/files/{path:*}` | Everything that is left, including slashes, as a `string`. This is a **catch-all**, and must come last |

Read a parameter with `req.Route<T>`, using the type from the template. For an optional one, use `req.RouteOrNone<T>`:

```csharp
app.Router
    .Map("/archive/{page:int?}")
        .Get(req => from page in req.RouteOrNone<int>("page")
                    from reply in Reply.Text($"Archive, page {page.UnwrapOr(1)}")
                    select reply)
    .Map("/files/{path:*}")
        .Get(req => from path in req.Route<string>("path")
                    from reply in Reply.Text($"File {path}")
                    select reply);
```

```bash
curl localhost:5000/archive
# Archive, page 1

curl localhost:5000/files/2026/notes.txt
# File 2026/notes.txt
```

### Upper and lower case

- **Fixed parts of a path** ignore case, including the base path and the paths of groups: `/Archive` matches `/archive`.
- **Values** keep the case they were sent in: `/files/Notes.TXT` gives `Notes.TXT`.
- **Parameter names and types** ignore case, so `req.Route<int>("ID")` reads `{id:int}`, and `{id:INT}` means the same.

There is one exception. When routes for the same method have a parameter of the same type in the same place, its name must be the same in each, including its case. `/posts/{id}` and `/posts/{Id}/comments` stop the app starting, with the error `{Id} conflicts with {id}`.

### Parameter types

| Type | Gives | Matches |
| --- | --- | --- |
| `string` | `string` | Anything. `{name}` means the same as `{name:string}` |
| `int`, `long` | `int`, `long` | Digits, with an optional sign |
| `decimal`, `double` | `decimal`, `double` | Digits, with an optional sign, `.` and exponent |
| `bool` | `bool` | `true` or `false`, `on` or `off`, `1` or `0` |
| `guid` | `Guid` | A GUID with hyphens |
| `dateonly` | `DateOnly` | `2026-12-19` |
| `timeonly` | `TimeOnly` | `14:30` or `14:30:15` |
| `datetime` | `DateTimeOffset` | `2026-12-19T14:30`, with optional seconds, and `Z` or an offset. Without either, it is UTC |

A value of the wrong type means that the route doesn't match, so `/notes/abc` is a 404, not a 400.

These types read values in the same way whatever language the server or the user has: `1.5` is always one and a half, and `1,5` never matches.

### Which route wins

When several routes match, the most specific one wins, whatever order you add them in:

1. fixed text
2. a parameter with a type, such as `int`
3. a `string` parameter
4. a catch-all

```csharp
app.Router
    .Map("/books/new")
        .Get(_ => Reply.Text("New book"))
    .Map("/books/{id:int}")
        .Get(_ => Reply.Text("Book by ID"))
    .Map("/books/{title}")
        .Get(_ => Reply.Text("Book by title"));
```

```bash
curl localhost:5000/books/new
# New book

curl localhost:5000/books/42
# Book by ID

curl localhost:5000/books/emma
# Book by title
```

### Your own parameter types

Any type that implements `ISpanParsable<T>` can be a parameter type, which includes most of .NET's simple types. Add it before the routes that use it:

```csharp
app.Router.Types.Add<IPAddress>("ip");

app.Router
    .Map("/visitors/{address:ip}")
        .Get(req => from address in req.Route<IPAddress>("address")
                    from reply in Reply.Text($"{address} is {address.AddressFamily}")
                    select reply);
```

```bash
curl localhost:5000/visitors/127.0.0.1
# 127.0.0.1 is InterNetwork
```

The type's own `TryParse` decides what matches.

If two routes have parameters in the same place, the type with the lower priority is tried first. The built-in types use 10 to 40, `bool` uses 60 and `string` uses 100. Yours has 50, unless you give another: `Types.Add<IPAddress>("ip", priority: 5)`.

## Groups

Routes in a group share the start of their path, and any [hooks](hooks.md) you add to the group. A group can have groups of its own:

```csharp
var api = app.Router.Group("/api");

api.Map("/status").Get(_ => Reply.Text("OK"));

api.Group("/admin")
    .Use(Hook.NoStore())
    .Map("/users").Get(_ => Reply.Text("Users"));
```

These routes are `/api/status` and `/api/admin/users`, and only the second has the `NoStore` hook.

A group's path can have parameters too, such as `app.Router.Group("/{tenant}")`.

## Base path

If your app isn't at the top of its site, such as `example.com/blog`, put the folder in front of every route with `Base`. Call it once, before you add any routes:

```csharp
app.Router.Base("/blog");
```

The route `/posts` is then at `/blog/posts`. A base path can't have parameters: use a group for that.

## Building URLs

To link to a route, give it a name, and build its URL from the name. The link then stays right if you change the template:

```csharp
app.Router
    .Map("/articles/{id:int}", "article")
        .Get(_ => Reply.Text("An article"))
    .Map("/latest")
        .Get(req => from url in req.Url("article", ("id", 42), ("from", "latest"))
                    from reply in Reply.Redirect(url)
                    select reply);
```

`url` is `/articles/42?from=latest`. A value that isn't a parameter in the template goes in the query string. The URL includes the base path and the paths of any groups.

Route names are case sensitive, so `req.Url("Article")` doesn't find `article`. The names of the values ignore case, as [parameter names](#upper-and-lower-case) do.

**A value of `.` or `..` is a failure**, and so is a catch-all value with one between its slashes, such as `../admin`. A browser would take it as a step up to another page.

Outside a handler, use `app.Router.Url` in the same way.

## Listing your routes

Merlin logs every route at debug level when the app starts, with its base path and groups. The log doesn't show them unless you ask for them, in `appsettings.json`:

```json
{
  "Logging": {
    "LogLevel": {
      "Merlin.Routes": "Debug"
    }
  }
}
```

To see them once, use the command line instead: `dotnet run -- --Logging:LogLevel:Merlin.Routes=Debug`.

## Routes are checked when the app builds

A handler reads a route value by its name and type, so it could ask for one that its template doesn't have. Merlin makes that a build error:

```csharp
app.Router
    .Map("/posts/{id:int}")
        .Get(req => from id in req.Route<Guid>("id") // MERLIN001: 'id' is 'int', not 'Guid'
                    from reply in Reply.Text(id.ToString())
                    select reply);
```

| Error | Meaning |
| --- | --- |
| `MERLIN001` | The route value is read as a type it isn't. |
| `MERLIN002` | The route has no parameter with that name. |
| `MERLIN003` | `Route<T>` is used for an optional parameter, such as `{id:int?}`. Use `RouteOrNone<T>`, as the path can leave the value out. |

It checks handlers that are lambdas, methods or [endpoint classes](services.md#endpoint-classes) in the same project as the route, and includes the parameters of groups chained before `Map`. One handler can serve several routes: it is checked against each, but `RouteOrNone<T>` only needs the name to be in one of them.

Where it can't be sure, it reports nothing, so test your routes as well. It doesn't check:

- a template or a name that isn't a constant
- a name that a group might have, when the group is in a variable
- the type of a param type you added yourself, such as `{address:ip}`
- a handler in a variable, or code in another method that the handler passes `req` to
- a handler that a derived class can override
- a name in `RouteOrNone<T>`, when the handler may have a route the analyzer can't see: it is also called from a lambda, say, or is public in a library
- route values read in a hook

Next: [Reading requests](requests.md).
