# Replies and failures

## Replies

Every helper on `Reply` returns a `Result<Reply>`, so it can end a chain:

| Helper | Sends |
| --- | --- |
| `Reply.Text(text)` | `text/plain` |
| `Reply.Html(html)` | `text/html`, from a [template](templates.md) or `H.Of($"…")`, with its values encoded |
| `Reply.Html($"<p>{name}</p>")` | `text/html`, encoding the interpolated values |
| `Reply.RawHtml(html)` | `text/html`, written as it is: only for HTML you trust |
| `Reply.Json(value)` | `application/json`. The type must be in the app's JSON context |
| `Reply.File(root, path)` | a file under `root`, or a 404 if `path` leaves it. Its type comes from its extension |
| `Reply.File(stream, contentType)` | a stream |
| `Reply.Redirect(url)` | a 302, or another status with `Reply.Redirect(url, Status.SeeOther)` |
| `Reply.NoContent()` | a 204 |
| `Reply.NotFound()` | a 404 problem |
| `Reply.Problem(problem)` | an [RFC 9457](https://www.rfc-editor.org/rfc/rfc9457) problem |
| `Reply.Error(failure)` | a problem for a failure: see below |

`Reply.Html` is in `Merlin.Plume.Extensions`.

A reply is an immutable record, so change its status or headers with `with`:

```csharp
app.Router
    .Map("/posts")
        .Post(req => from post in req.Json<Post>()
                     from saved in Save(post)
                     from url in req.Url("post", ("id", saved.Id))
                     from reply in Reply.Json(saved)
                     select reply with
                     {
                         Status = Status.Created,
                         Headers = reply.Headers.SetItem("Location", url)
                     });
```

`Status` is in `Merlin.Domain`, with a named value for each status code.

`Reply.Redirect` writes the URL as it is given, so check any part of it that comes from the request, or a link can send people to another site.

## Failures

A handler returns a `Failure` when something goes wrong, and Merlin turns it into a problem reply. The failure's kind gives the status:

```csharp
static Result<Post> FindPost(int id) =>
    id == 1
        ? new Post(1, "First post")
        : R.Fail("Post {Id} was not found.", id).WithKind(HttpKind.NotFound);
```

```json
{"title":"Not Found","status":404,"detail":"Post 2 was not found."}
```

- **4xx kinds** send the failure's message as `detail`, so write it for the person who sent the request.
- **5xx kinds** send no `detail`. A failure with no kind, or with Wrap's `Unexpected` kind, is a 500.
- **Every failure is logged**, with its message, context and any exception. Exceptions never reach the client.
- **An exception thrown by a handler** becomes a failure, so it is logged and is a 500.
- **A client that has gone** isn't logged as an error.

`HttpKind` has a kind for each status a failure can give, named after the status: `BadRequest`, `Unauthorised`, `Forbidden`, `NotFound`, `Conflict`, `UnprocessableEntity`, `TooManyRequests`, `ServiceUnavailable` and more. Where Wrap's `FailureKind` has the same kind, such as `FailureKind.NotFound`, they are the same, so code that shouldn't know about HTTP can use Wrap's names.

With Wrap's `[Failure]` generator, give the kind's name:

```csharp
[Failure("Post {Id} was not found.", Kind = HttpKind.NotFoundName)]
private static partial Failure PostNotFound(int id);
```

For a status or body that a kind doesn't give, return a `Reply` instead of a failure. Expected outcomes are replies, and only something going wrong is a failure.

Browsers can get an HTML page in place of a problem's JSON: see [`Hook.ErrorPages`](hooks.md#standard-hooks).

Next: [Hooks and middleware](hooks.md).
