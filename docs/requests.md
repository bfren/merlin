# Reading requests

A handler gets a `Req`: the method, path and query, the route values, the user, a logger and the request's cancellation token. Everything else is read with an extension method from `Merlin.Extensions`, and each returns a `Result`, so it is one more step in the chain:

```csharp
app.Router
    .Map("/search/{category}")
        .Get(req => from category in req.Route<string>("category")
                    from term in req.Query<string>("q")
                    from page in req.QueryOrNone<int>("page")
                    from reply in Reply.Text($"{term} in {category}, page {page.UnwrapOr(1)}")
                    select reply);
```

## Values

| Read | Missing | Not valid |
| --- | --- | --- |
| `req.Route<T>(name)` | 500 | 500 |
| `req.Query<T>(name)` | 400 | 400 |
| `req.Header<T>(name)` | 400 | 400 |
| `req.Cookie<T>(name)` | 400 | 400 |
| `await req.Form<T>(name)` | 400 | 400 |
| `req.Claim<T>(name)` | 500, or 401 if nobody is signed in | 500 |

- **Optional values.** Each has an `OrNone` form, such as `QueryOrNone<T>`, which gives a `Maybe<T>`: `None` when the value is missing, and still a failure when it is there but isn't a `T`. Use `RouteOrNone<T>` for an optional parameter (`{page:int?}`).
- **Repeated values.** `QueryAll<T>`, `FormAll<T>` and `ClaimAll<T>` read every value, such as `?tag=a&tag=b` or a user's roles.
- **Route values** were parsed when the route matched, so a failure there means the handler and its template disagree. The build catches most of these: see [Routing](routing.md#routes-are-checked-when-the-app-builds).
- **Types.** `T` is any type that implements `IParsable<T>`: `string`, the numbers, `bool` (read as a checkbox: `on`, `true` or `1`), `Guid`, dates and times (ISO 8601), and your own. Route values can be any type the template gives them.
- **Culture.** Values are read with the invariant culture, so `1.5` is one and a half for every user. A failed value's message goes to the client, so a 400 says which value was wrong.

## JSON bodies

```csharp
app.Router
    .Map("/posts")
        .Post(req => from post in req.Json<Post>()
                     from saved in Save(post)
                     from reply in Reply.Json(saved)
                     select reply);
```

`Post` must be listed in the `JsonSerializerContext` passed to `App` (see [Getting started](getting-started.md#a-first-app)). Names are camelCase and matched ignoring case, and numbers can be sent as strings. A body that isn't JSON is a 415, and one that doesn't fit the type is a 400 naming where it went wrong.

## Forms

`req.Form<T>()` reads a whole form into a type, by the same rules as JSON, so the type is listed in the JSON context too:

```csharp
internal sealed record class Signup(string Name, string Email, bool Subscribe);

app.Router
    .Map("/signup")
        .Post(req => from signup in req.Form<Signup>()
                     from reply in Reply.Text($"Thanks, {signup.Name}.")
                     select reply);
```

A field that is left out keeps the type's default. A name with a dot, such as `address.street`, fills a nested object. To read one field, use `req.Form<T>(name)`, which doesn't need the JSON context.

## Everything else

- `req.User` is the signed-in user, set by authentication middleware or a hook.
- `req.Logger` logs with the app's logger.
- `req.Cancellation` is cancelled when the client goes away: pass it to database calls and the like.
- `req.Url(name, values)` builds the URL of a named route: see [Routing](routing.md#building-urls).

Next: [Replies and failures](replies.md).
