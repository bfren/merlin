# Replies and failures

A handler returns a reply when it works, and a failure when it doesn't. The examples on this page add to this `Program.cs` (see [Using the examples](README.md#using-the-examples)):

```csharp
using System.Text.Json;
using System.Text.Json.Serialization;
using Merlin;
using Merlin.Domain;
using Merlin.Extensions;
using Merlin.Plume.Extensions;
using Merlin.Replies;
using Wrap;
using Wrap.Linq;

var app = new App(args, AppJson.Default);

await app.StartAsync();

internal sealed record class Post(int Id, string Title);

[JsonSerializable(typeof(Post))]
[JsonSerializable(typeof(int))]
internal sealed partial class AppJson : JsonSerializerContext;
```

## Replies

Make a reply with one of these. Each returns a `Result<Reply>`, so it can be the last step of a handler:

| Method | Sends |
| --- | --- |
| `Reply.Text("Hello")` | Plain text |
| `Reply.Html($"<p>{name}</p>")` | HTML. The values in the string are encoded, so they can't add HTML of their own |
| `Reply.Html(page)` | HTML from a [template](templates.md) |
| `Reply.RawHtml(html)` | A string of HTML, exactly as it is. Only use it for HTML you trust |
| `Reply.Json(value)` | JSON. The value's type must be in your `JsonSerializerContext` |
| `Reply.File("files", path)` | A file in the folder `files` |
| `Reply.File(stream, "image/png")` | The contents of a stream, which is then closed |
| `Reply.Redirect(url)` | A redirect, with the status 302 |
| `Reply.NoContent()` | Nothing, with the status 204 |
| `Reply.NotFound()` | A 404 problem |
| `Reply.Problem(problem)` | An error that you describe: see [Your own problems](#your-own-problems) |

`Reply.Html` needs `using Merlin.Plume.Extensions;`.

### Files

`Reply.File` takes a folder and a path inside it. A path that leaves the folder, such as `../secrets.txt`, is a 404, so the path can come from the request:

```csharp
app.Router
    .Map("/files/{path:*}")
        .Get(req => from path in req.Route<string>("path")
                    from reply in Reply.File("files", path)
                    select reply)
    .Map("/report")
        .Get(_ => Reply.File("files", "report.pdf", downloadName: "Report 2026.pdf"));
```

The file's extension gives the `Content-Type`. With `downloadName`, a browser saves the file under that name instead of showing it.

To serve a whole folder of styles, scripts and images, use [static files middleware](hooks.md#static-files) instead, which also handles caching.

### Redirects

A redirect is a 302 unless you give another status:

```csharp
app.Router
    .Map("/old")
        .Get(_ => Reply.Redirect("/new", Status.MovedPermanently))
    .Map("/new")
        .Get(_ => Reply.Text("The new page"))
        .Post(_ => Reply.Redirect("/new", Status.SeeOther));
```

Use `SeeOther` (303) after a form is posted, so that refreshing the page doesn't post it again.

**Don't redirect to an address taken from the request** without checking it first, or a link to your site could send people to someone else's. To link to your own routes, [build the URL](routing.md#building-urls).

## Status, headers and cookies

A reply is a record that can't be changed, so use `with` to make a copy with a different status or headers:

```csharp
app.Router
    .Map("/posts/{id:int}", "post")
        .Get(req => from id in req.Route<int>("id")
                    from post in FindPost(id)
                    from reply in Reply.Json(post)
                    select reply)
    .Map("/posts")
        .Post(req => from post in req.Json<Post>()
                     from url in req.Url("post", ("id", post.Id))
                     from reply in Reply.Json(post)
                     select reply with
                     {
                         Status = Status.Created,
                         Headers = reply.Headers.SetItem("Location", url)
                     });

static Result<Post> FindPost(int id) =>
    id == 1
        ? new Post(1, "First post")
        : R.Fail("Post {Id} was not found.", id).WithKind(HttpKind.NotFound);
```

`Status` has a name for each HTTP status. `SetItem` adds a header, or replaces it if the reply already has it.

Set a cookie with the `Set-Cookie` header:

```csharp
app.Router
    .Map("/theme/{name}")
        .Post(req => from name in req.Route<string>("name")
                     from reply in Reply.NoContent()
                     select reply with
                     {
                         Headers = reply.Headers.SetItem("Set-Cookie", $"theme={Uri.EscapeDataString(name)}; Path=/; Max-Age=31536000; Secure; HttpOnly; SameSite=Lax")
                     });
```

Read it back with `req.Cookie<string>("theme")`. A reply holds one value for each header, so it can set one cookie.

To set the same header on many replies, use a [hook](hooks.md#standard-hooks).

## Failures

When a handler returns a failure, Merlin logs it and sends an error reply. `FindPost` above fails for a post that doesn't exist:

```bash
curl localhost:5000/posts/2
# {"title":"Not Found","status":404,"detail":"Post 2 was not found."}
```

This is a **problem**: JSON in a standard format, [RFC 9457](https://www.rfc-editor.org/rfc/rfc9457). The failure's kind decides its status:

| Kind | Status | Use it when |
| --- | --- | --- |
| `HttpKind.BadRequest` | 400 | The request is wrong |
| `HttpKind.Unauthorised` | 401 | You don't know who is asking |
| `HttpKind.Forbidden` | 403 | You know who is asking, and they aren't allowed |
| `HttpKind.NotFound` | 404 | What they asked for doesn't exist |
| `HttpKind.Conflict` | 409 | It already exists, or has changed |
| `HttpKind.UnprocessableEntity` | 422 | The request can be read, but breaks one of the app's rules |
| `HttpKind.TooManyRequests` | 429 | They have asked too often |
| `HttpKind.ServiceUnavailable` | 503 | Something the app needs isn't working |
| none, or `HttpKind.InternalServerError` | 500 | Something went wrong in the app |

These are the common ones: `HttpKind` has others.

- **Below 500**, the failure's message is sent to the client as `detail`, so write it for them to read.
- **From 500 up**, the client gets no `detail`, because the message may hold something private. It is in the log.
- **An exception** in a handler becomes a failure too, and is a 500 with no `detail`. The whole exception is in the log.

`HttpKind.NotFound` is the same as Wrap's `FailureKind.NotFound`, and so on for each kind that Wrap has. Use Wrap's names in code that shouldn't know about HTTP.

### Failures you use more than once

Describe the failure once with Wrap's `[Failure]`, on a `partial` method in a `partial` class. The names in the message must match the method's parameters, and the kind is a name ending in `Name`:

```csharp
internal static partial class Failures
{
    [Failure("User {Id} was not found.", Kind = HttpKind.NotFoundName)]
    internal static partial Failure UserNotFound(int id);
}
```

Then return it like any other failure:

```csharp
app.Router
    .Map("/users/{id:int}")
        .Get(req => from id in req.Route<int>("id")
                    from name in FindUser(id)
                    from reply in Reply.Text(name)
                    select reply);

static Result<string> FindUser(int id) =>
    id == 1
        ? "Ben"
        : Failures.UserNotFound(id);
```

### Failure or reply?

Return a failure when something has gone wrong, as it is also logged. For an outcome you expect, return a reply.

### Your own problems

To send more than a title and a message, make the problem yourself. Add fields of your own with a dictionary:

```csharp
app.Router
    .Map("/buy")
        .Post(_ => Reply.Problem(
            new Problem { Title = "Not enough stock", Status = 409, Detail = "Only 2 are left." },
            new Dictionary<string, JsonElement>
            {
                ["available"] = JsonSerializer.SerializeToElement(2, AppJson.Default.Int32)
            }));
```

```bash
curl -X POST localhost:5000/buy
# {"title":"Not enough stock","status":409,"detail":"Only 2 are left.","available":2}
```

`AppJson.Default` has a property for each type in the context. The property for `int` is named after the .NET type, `Int32`.

### Error pages

A person using a browser should see a page, not JSON. See [Error pages](hooks.md#error-pages).

Next: [Hooks and middleware](hooks.md).
