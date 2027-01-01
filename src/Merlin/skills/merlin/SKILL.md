---
name: merlin
description: Write web apps and APIs in C# with Merlin, the small Hono-like web framework for .NET (NuGet package Merlin). Use when a project references Merlin, when code has `using Merlin;`, `new App(args)`, `app.Router.Map`, `Reply.Json`, `req.Route<T>`, `Hook` or `.plume` templates, or when the user asks to create, change, test or debug a Merlin app, route, handler, hook or template.
---

# Writing Merlin apps

Merlin maps a route to a handler. A handler is a function from a `Req` to a `Result<Reply>`, or a `Task` of one. It runs on Kestrel but isn't minimal APIs or MVC, so `MapGet`, `IResult`, `[FromBody]`, `[Authorize]` and model binding don't apply.

It is built on [Wrap](https://github.com/bfren/wrap): `Result<T>` is a value or a `Failure`, and `Maybe<T>` is a value or `None`.

## Rules

- **Write a handler as one `from … select` chain**: read what you need, do the work, reply. Each `from` is a step that returns a `Result`, and the first failure skips the rest. Use `let` for a step that can't fail.
- **Don't write `async` or `await` in a chain.** A step can return a `Task<Result<T>>`, and the whole chain becomes a `Task`.
- **Return a failure; don't throw.** `R.Fail("Post {Id} was not found.", id).WithKind(HttpKind.NotFound)` is a 404. A failure with no kind is a 500. Wrap code that throws in `R.Try(() => …)` or `R.TryAsync(() => …)`.
- **Pass values to `R.Fail` after the message**, not with `$"…"`, so that logs keep them apart.
- **List every type you read or write as JSON, or read as a whole form,** in the `JsonSerializerContext` passed to `new App`. A type that isn't listed is a 500.
- **Use `OrNone` for a value that may be missing**, such as `req.QueryOrNone<int>("page")`, which gives a `Maybe<int>`. Don't use `null`.
- **A service that a handler or hook asks for must be a singleton**, and safe for several requests to use at once.
- **Add routes, hooks and services above `await app.RunAsync();`.** Don't call `app.Builder.Build()`.

## A whole app

Merlin needs the .NET 11 SDK. Start from a console project, not a web one:

```bash
dotnet new console -o MyApp
cd MyApp
dotnet add package Merlin --prerelease
```

`Program.cs`:

```csharp
using System.Collections.Concurrent;
using System.Text.Json.Serialization;
using Merlin;
using Merlin.Domain;
using Merlin.Replies;
using Wrap;
using Wrap.Extensions;
using Wrap.Linq;

var app = new App(args, AppJson.Default);

app.Register<PostStore>();
app.Register<Posts>();

app.Router
    .Use(Hook.Timer())
    .Map("/")
        .Get(_ => Reply.Text("Hello, world!"))
    .Map("/posts")
        .Post<Posts>(posts => posts.Add)
    .Map("/posts/{id:int}", "post")
        .Get<Posts>(posts => posts.Get);

await app.RunAsync();

internal sealed record class Post(int Id, string Title);

internal sealed record class NewPost
{
    public required string Title { get; init; }
}

// an endpoint class: handlers that share the services in its constructor
internal sealed class Posts(PostStore store)
{
    public Result<Reply> Get(Req req) =>
        from id in req.Route<int>("id")
        from post in store.Find(id)
        from reply in Reply.Json(post)
        select reply;

    // reading a body waits, so this one is a Task
    public Task<Result<Reply>> Add(Req req) =>
        from body in req.Json<NewPost>()
        let post = store.Add(body.Title)
        from url in req.Url("post", ("id", post.Id))
        from reply in Reply.Json(post)
        select reply with
        {
            Status = Status.Created,
            Headers = reply.Headers.SetItem("Location", url)
        };
}

internal sealed class PostStore
{
    private readonly ConcurrentDictionary<int, Post> posts = new() { [1] = new(1, "First post") };

    private int last = 1;

    public Post Add(string title)
    {
        var post = new Post(Interlocked.Increment(ref last), title);
        posts[post.Id] = post;
        return post;
    }

    public Result<Post> Find(int id) =>
        posts.TryGetValue(id, out var post)
            ? post
            : R.Fail("Post {Id} was not found.", id).WithKind(HttpKind.NotFound);
}

[JsonSerializable(typeof(Post))]
[JsonSerializable(typeof(NewPost))]
internal sealed partial class AppJson : JsonSerializerContext;
```

```bash
curl localhost:5000/posts/1
# {"id":1,"title":"First post"}

curl localhost:5000/posts/9
# {"title":"Not Found","status":404,"detail":"Post 9 was not found."}

curl localhost:5000/posts -H "Content-Type: application/json" -d '{"title":"Second post"}'
# {"id":2,"title":"Second post"}
```

To check your work, run the app in the background with `dotnet run -- --urls http://localhost:5080`, call it with `curl`, then stop it. On macOS, an empty 403 from port 5000 is AirPlay, not the app.

The other examples below add to this file: statements go above `await app.RunAsync();`, and types at the end.

| Namespace | Has |
| --- | --- |
| `Merlin` | `App`, `Req`, and the methods that read a request |
| `Merlin.Replies` | `Reply`, `Problem` |
| `Merlin.Domain` | `Status`, `HttpKind`, `Hook` and the standard hooks, `Handler`, `HandlerAsync` |
| `Merlin.Plume` | `Html`, `H`, `[Template]` |
| `Wrap` | `Result`, `Maybe`, `R`, `M` |
| `Wrap.Linq` | `from … select` |
| `Wrap.Extensions` | `Map`, `Bind`, `UnwrapOr` and others |

## Routes

`Map(template, name)` starts a route. Follow it with `Get`, `Post`, `Put`, `Patch`, `Delete`, `Head` or `Trace`.

| Template | Matches |
| --- | --- |
| `/posts/{slug}` | One part of the path, as a `string` |
| `/posts/{id:int}` | One part that is an `int`. Anything else is a 404 |
| `/posts/{page:int?}` | With or without it. An optional parameter must be last and have a type |
| `/files/{path:*}` | Everything that is left, as a `string`. It must be last |

The types are `string`, `int`, `long`, `decimal`, `double`, `bool`, `guid`, `dateonly`, `timeonly` and `datetime` (a `DateTimeOffset`). There are no other constraints, such as `min` or `regex`: check the value in the handler.

Groups share a path and hooks, and can have groups of their own:

```csharp
var admin = app.Router.Group("/admin").Use(Hook.NoStore());

admin.Map("/users/{page:int?}")
    .Get(req => from page in req.RouteOrNone<int>("page")
                from reply in Reply.Text($"Users, page {page.UnwrapOr(1)}")
                select reply);
```

Build links with `req.Url("post", ("id", 1))`, using the route's name, or `app.Router.Url` outside a handler. Don't join strings. For an app in a folder of its site, call `app.Router.Base("/blog")` once, before any route.

The build checks that handlers read what their route has. `MERLIN001` is the wrong type, `MERLIN002` a name that isn't in the template, and `MERLIN003` is `Route<T>` on an optional parameter, which needs `RouteOrNone<T>`.

## Reading a request

| Method | Reads | If it is missing or wrong |
| --- | --- | --- |
| `req.Route<T>(name)` | A parameter in the path | 500, as it is a mistake in the app |
| `req.Query<T>(name)` | The query string | 400 |
| `req.Header<T>(name)`, `req.Cookie<T>(name)` | A header or a cookie | 400 |
| `req.Form<T>(name)` | One form field | 400, but a missing `bool` is `false` |
| `req.Claim<T>(name)` | A claim of the signed-in user | 401 if nobody is signed in, otherwise 500 |
| `req.Json<T>()` | The whole JSON body | 400, or 415 if it isn't sent as JSON |
| `req.Form<T>()` | A whole form, as a type in the `JsonSerializerContext` | 400 |
| `req.Form()` | Every field as text, and uploaded files in `Files` | Doesn't check the values |

- Each method with a name has an `OrNone` form. A value of the wrong type is still a failure.
- `req.QueryAll<T>(name)` returns an array, not a `Result`, so use it with `let`. `req.FormAll<T>(name)` and `req.ClaimAll<T>(name)` return a `Result` of one.
- **Mark a property `required` if the body must have it.** Without that, or in a record's parameters, a missing `string` is `null` with no error.
- To show a form again with its mistakes, use `req.Form()` and check the values yourself: `req.Form<T>()` stops at the first one.
- Pass `req.Cancellation` to anything slow. `req.User` and `req.Logger` are there too.

```csharp
app.Router
    .Map("/search")
        .Get(req => from term in req.Query<string>("q")
                    from page in req.QueryOrNone<int>("page")
                    let tags = req.QueryAll<string>("tag")
                    from reply in Reply.Text($"{term}, page {page.UnwrapOr(1)}, {tags.Length} tags")
                    select reply);
```

```bash
curl "localhost:5000/search?q=tea&tag=hot&tag=green"
# tea, page 1, 2 tags

curl localhost:5000/search
# {"title":"Bad Request","status":400,"detail":"Query value q is missing."}
```

## Replies

`Reply.Text`, `Reply.Html`, `Reply.Json`, `Reply.File`, `Reply.Redirect`, `Reply.NoContent`, `Reply.NotFound` and `Reply.Problem` each return a `Result<Reply>`.

- **A reply is a record.** Change it with `reply with { Status = Status.Created }`, and headers with `reply.Headers.SetItem(name, value)`.
- **`Reply.Html($"<p>{name}</p>")` encodes the values.** `Reply.RawHtml` doesn't: only use it for HTML you trust.
- **`Reply.File("files", path)`** keeps the path inside the folder, so it can come from the request.
- **Use `Status.SeeOther`** for a redirect after a form is posted. Don't redirect to an address from the request without checking it.

## Failures

The kind decides the status: `HttpKind.BadRequest`, `Unauthorised`, `Forbidden`, `NotFound`, `Conflict`, `UnprocessableEntity`, `TooManyRequests`, `ServiceUnavailable` and others. Below 500, the client sees the message. From 500 up, it is only in the log.

Declare a failure that you use more than once:

```csharp
internal static partial class Failures
{
    [Failure("User {Id} was not found.", Kind = HttpKind.NotFoundName)]
    internal static partial Failure UserNotFound(int id);
}
```

Merlin logs a failure that a handler returns. For an outcome that isn't a mistake, return a reply.

To do something different for each case, use a `switch`, which the compiler checks: `Ok<T>(var x)` and `Failure f` for a `Result<T>`, or `Some<T>(var x)` and `None` for a `Maybe<T>`.

## Hooks and middleware

A hook runs around handlers. Add one with `Use` to the router, a group, or a route (after `Map`, before `Get`). The standard ones are `Hook.Timer()`, `Hook.Header(name, value)`, `Hook.NoStore()`, `Hook.NoSniff()`, `Hook.CacheControl(value)`, `Hook.ErrorPages(problem => …)` and `Hook.Csrf()`. Add `Hook.Csrf()` if browsers sign users in with a cookie.

To write one, take the next handler and return a handler:

```csharp
app.Router.Group("/private")
    .Use(RequireUser())
    .Map("/news")
        .Get(_ => Reply.Text("News for members"));

static Hook RequireUser() =>
    next => req => req.User.Identity is { IsAuthenticated: true }
        ? next(req)
        : Reply.Error(R.Fail("Please sign in.").WithKind(HttpKind.Unauthorised)).AsTask();
```

```bash
curl localhost:5000/private/news
# {"title":"Unauthorized","status":401,"detail":"Please sign in."}
```

To change the reply, use `next(req).MapAsync(reply => reply with { … })`. For a hook that needs a service, use `.Use<TService>(service => …)`. A hook that turns a `Failure` into a reply must log it with `req.Logger.TryLog(failure)`, or nothing will.

ASP.NET Core middleware goes in `app.Use`, with the services it needs first, if any. It runs before Merlin's routes and hooks:

```csharp
app.Use(
    services => services.AddCors(o => o.AddDefaultPolicy(p => p.WithOrigins("https://example.com"))),
    b => b.UseCors()
);

app.Use(b => b.UseStaticFiles());
```

This needs `using Microsoft.AspNetCore.Builder;` and `using Microsoft.Extensions.DependencyInjection;`.

Refuse requests in a hook, not in middleware, unless static files have to be covered too. Middleware can send `Reply.Html` or `Reply.Text` with `reply.WriteAsync(ctx.Response, new(), ctx.RequestAborted)`, but JSON and error replies arrive with no body.

Authentication middleware only sets `req.User`. Refuse people with `req.Claim<T>` or a hook: `[Authorize]` and `UseAuthorization` have no effect on Merlin's routes.

## Services

- `app.Register<T>()` and `app.Register<TInterface, T>()` add singletons. Use `app.Builder.Services` for anything else.
- A handler gets its service from an endpoint class, as `Posts` above, or from a method that takes the service and returns the handler: `.Get<PostStore>(GetTitle)`, where `GetTitle` is `static Handler GetTitle(PostStore store) => req => …`.
- A scoped or transient service stops the app starting. For a database, register something that makes connections, such as `NpgsqlDataSource` or `IDbContextFactory<T>`, and make one in each handler.
- Settings are in `app.Builder.Configuration`.
- Requests aren't logged unless the setting `Logging:LogLevel:Microsoft.AspNetCore.Hosting.Diagnostics` is `Information`. It needs that whole name: `Default` and `Microsoft.AspNetCore` don't turn it on there, but `Information` under a provider, such as `Logging:Console:LogLevel:Default`, does. For trace IDs, passed on by `HttpClient` too, without a line for each request, use `Warning`.

## HTML templates

Put the HTML in a `.plume` file beside the C# file that declares it.

`Views/posts.plume`:

```html
<h1>{~ title ~}</h1>
<ul>
  {~@ each post in posts ~}
  <li>{~ post.Title ~}</li>
  {~@ /each ~}
</ul>
```

`Views/Views.cs`:

```csharp
using Merlin.Plume;

namespace MyApp;

internal static partial class Views
{
    [Template("posts")]
    internal static partial Html Posts(string title, Post[] posts);
}
```

Reply with the method's result:

```csharp
app.Router
    .Map("/page/{title}")
        .Get(req => from title in req.Route<string>("title")
                    let page = Views.Posts(title, [new Post(1, "Tea & cake")])
                    from reply in Reply.Html(page)
                    select reply);
```

This needs `using MyApp;`.

```bash
curl localhost:5000/page/Posts
# <h1>Posts</h1>
# <ul>
#   <li>Tea &amp; cake</li>
# </ul>
```

| Tag | Meaning |
| --- | --- |
| `{~ post.Title ~}`, `{~ post.Date:yyyy-MM-dd ~}` | Write a value, encoded. It is plain C#, with an optional format |
| `{~ Item(post) ~}` | Write `Html`, such as another template |
| `{~@ if x ~}`, `{~@ else if y ~}`, `{~@ else ~}`, `{~@ /if ~}` | Choose what to write |
| `{~@ each x in items ~}`, `{~@ /each ~}` | Repeat |
| `{~@ if subtitle is Some text ~}` | Test a `Maybe<T>` and name its value. Writing a `Maybe<T>` directly is a build error |
| `{~# note ~}` | A comment |

- For a layout, declare a template with an `Html body` parameter, and pass it another template's result. Do that in one method per page, such as `PostsPage`, not in the handler.
- For an attribute that is only there sometimes, write `<option{~ H.Attr("selected", isChosen) ~}>`, with no space before the tag.
- For a small piece of HTML in C#, use ``H.Of($"<b>{text}</b>")``, which encodes its values. `H.Raw` doesn't.
- Encoding doesn't make a link safe: check a `href` that comes from a user. Don't write values inside `<script>` or `<style>`.

## Testing

A handler is a function, so call it with a `Req` and check the result. Put handlers in a class, not in lambdas in `Program.cs`, so that tests can reach them. If they are `internal`, add this to `MyApp/MyApp.csproj`:

```xml
<ItemGroup>
  <InternalsVisibleTo Include="MyApp.Tests" />
</ItemGroup>
```

Create the test project beside `MyApp`. It has no `Program.cs`, as xunit v3 makes its own:

```bash
dotnet new console -o MyApp.Tests
cd MyApp.Tests
rm Program.cs
dotnet add package xunit.v3
dotnet add package Wrap.Testing --prerelease
dotnet add reference ../MyApp
```

`MyApp.Tests/PostsTests.cs`:

```csharp
using System.Text.Json;
using Merlin;
using Merlin.Domain;
using Merlin.Replies;
using Merlin.Routes;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Wrap.Testing;
using Xunit;

namespace MyApp.Tests;

public class PostsTests
{
    [Fact]
    public void Get_Replies_With_The_Post()
    {
        var result = new Posts(new PostStore()).Get(Request(1));

        var reply = Assert.IsType<JsonReply<Post>>(result.AssertOk());
        Assert.Equal("First post", reply.Content.Title);
    }

    [Fact]
    public void Get_Fails_When_There_Is_No_Post()
    {
        var result = new Posts(new PostStore()).Get(Request(9));

        result.AssertFailure().AssertKind(HttpKind.NotFound);
    }

    // the route value has the type in the template, so 1, not "1"
    private static Req Request(int id) =>
        new(
            new DefaultHttpContext(),
            NullLogger.Instance,
            new Router(),
            RouteValuesDictionary.Empty.Add("id", id),
            new JsonSerializerOptions()
        );
}
```

Run it with `dotnet run` in `MyApp.Tests`. For a handler that reads a query, header or body, set it on the `DefaultHttpContext`'s `Request`. For `req.Json<T>()` and `req.Form<T>()`, the options are `new(JsonSerializerDefaults.Web) { TypeInfoResolver = AppJson.Default }`.

To test the whole app over HTTP, create it with the args `--urls http://127.0.0.1:0`, start it with `await using var running = await app.StartAsync();`, and send requests to `running.Address`. `StartAsync` is only for tests: in `Program.cs` the app would stop straight away, so use `RunAsync` there. The build warns with `MERLIN004` if what `StartAsync` returns is not kept.

## When the build or the app fails

| Message | Fix |
| --- | --- |
| `Could not find an implementation of the query pattern` | Add `using Wrap.Linq;` |
| `'Req' does not contain a definition for 'Route'` | Add `using Merlin;` |
| `JsonTypeInfo metadata for type … was not provided` | Add `[JsonSerializable(typeof(…))]` to the context, and pass the context to `new App` |
| `… is not registered` | Register the service or endpoint class above `RunAsync` |
| A 404 for a route you added | List the app's routes with `dotnet run -- --Logging:LogLevel:Merlin.Routes=Debug` |

## Finding more

Don't guess at a method that isn't here. Find the version of Merlin the project uses with `dotnet list package`, then look in:

1. **The package's own reference**, which has every public member: `~/.nuget/packages/merlin/<version>/lib/net11.0/Merlin.xml`. Search it for a name, such as `Merlin.Replies.Reply.File`. If it isn't there, `dotnet nuget locals global-packages --list` shows the folder.
2. **The docs**, at `https://raw.githubusercontent.com/bfren/merlin/v<version>/docs/<page>.md`:

| Page | Read it for |
| --- | --- |
| `wrap` | `Result`, `Maybe` and chains |
| `routing` | Which route wins, your own parameter types, base paths, URLs |
| `requests` | Forms, showing a form again, uploads |
| `replies` | Files, cookies, your own problems, every common `HttpKind` |
| `hooks` | Error pages, CSRF, CORS, API keys, JWT, refusing requests for static files |
| `services` | Services, configuration and logging |
| `templates` | Layouts, `Maybe` values, attributes, where templates live |
| `testing` | Testing the whole app |
| `running` | Settings, native AOT, Docker, Caddy |
