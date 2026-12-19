# Routing

## Routes

`app.Router.Map(template)` adds a route, then a method adds its handler: `Get`, `Post`, `Put`, `Patch`, `Delete`, `Head` and `Trace`. One template can have several methods, and the next `Map` starts a new route:

```csharp
app.Router
    .Map("/posts")
        .Get(ListPosts)
        .Post(AddPost)
    .Map("/posts/{id:int}")
        .Get(GetPost)
        .Delete(DeletePost);
```

A handler is either sync or async:

```csharp
static Result<Reply> GetPost(Req req) => ...;          // a Handler
static Task<Result<Reply>> AddPost(Req req) => ...;    // a HandlerAsync
```

A `HEAD` request uses the `GET` handler when there is no `HEAD` one, and gets no body. A path that matches a route but not the method is a 405, with the allowed methods in `Allow`. Any other path is a 404.

Mistakes in routes throw when they are added, so the app fails as it starts, not when a request arrives: a bad template, an unknown type, the same method twice on one template, or two routes that would clash.

## Templates

| Template | Matches |
| --- | --- |
| `/about` | `/about`, in any case |
| `/posts/{slug}` | any one segment, as a `string` |
| `/posts/{id:int}` | a segment that parses as an `int` |
| `/posts/{page:int?}` | `/posts` or `/posts/2`. Only the last segment can be optional, and it needs a type |
| `/files/{path:*}` | the rest of the path, slashes and all, as a `string`. Only the last segment can be a catch-all |

A value that doesn't parse means the route doesn't match: `/posts/abc` against `{id:int}` is a 404, not a 400.

Built-in types, which ignore case:

| Type | Value | Reads |
| --- | --- | --- |
| `string` | `string` | anything; the default for `{name}` |
| `int`, `long` | `int`, `long` | digits, with an optional sign |
| `decimal`, `double` | `decimal`, `double` | also a `.` and an exponent, never a `,` |
| `bool` | `bool` | `true`/`false`, `on`/`off`, `1`/`0` |
| `guid` | `Guid` | with hyphens |
| `dateonly` | `DateOnly` | `2026-12-19` |
| `timeonly` | `TimeOnly` | `14:30` or `14:30:15` |
| `datetime` | `DateTimeOffset` | `2026-12-19T14:30`, with optional seconds and a `Z` or offset |

URLs don't follow the app's culture: they are read the same way whatever the user's language, as browsers send them.

### Which route wins

A literal beats a typed parameter, which beats `string`, which beats a catch-all. So with all of these mapped, `/posts/new` goes to the first, `/posts/42` to the second and `/posts/hello` to the third:

```csharp
app.Router
    .Map("/posts/new").Get(NewPost)
    .Map("/posts/{id:int}").Get(GetPost)
    .Map("/posts/{slug}").Get(GetPostBySlug);
```

### Your own types

Any type with a static span parser (`ISpanParsable<T>`) can be a parameter type. Add it before mapping the routes that use it:

```csharp
app.Router.Types.Add<ulong>("ulong");

app.Router
    .Map("/big/{n:ulong}")
        .Get(req => from n in req.Route<ulong>("n")
                    from reply in Reply.Text(n.ToString())
                    select reply);
```

The priority (default 50) orders sibling parameters: lower is tried first.

## Groups and the base path

A group shares a path and its hooks with the routes in it. Groups can nest:

```csharp
var api = app.Router.Group("/api");

api.Map("/status").Get(GetStatus);

api.Group("/admin")
    .Use(RequireAdmin)
    .Map("/users").Get(ListUsers);  // /api/admin/users
```

`Base` puts a path in front of every route, for an app that lives under a folder of a site. Call it once, before mapping any route:

```csharp
app.Router.Base("/blog");
```

It can't have parameters. For a value in front of every route, such as `/{tenant}`, use a group.

## Building URLs

Name a route when you map it, and build its URL from values instead of writing it by hand:

```csharp
app.Router
    .Map("/posts/{id:int}", "post")
        .Get(GetPost)
    .Map("/latest")
        .Get(req => from url in req.Url("post", ("id", 42), ("page", 2))
                    from reply in Reply.Redirect(url)
                    select reply);
```

`url` is `/posts/42?page=2`: values that don't fill a parameter go in the query string. The URL includes the base path and groups. `app.Router.Url(...)` does the same outside a handler.

## Routes are checked when the app builds

A handler reads a route value by name and type, so it can disagree with its template. Merlin makes that a build error:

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

It checks handlers that are lambdas, methods or endpoint classes in the same project as the route, and includes the parameters of groups chained before `Map`. One handler can serve several routes: it is checked against each, but `RouteOrNone<T>` only needs the name to be in one of them.

Where it can't be sure, it reports nothing, so test your routes as well. It doesn't check:

- a template or a name that isn't a constant
- a name that a group might have, when the group is in a variable
- the type of a param type you added yourself, such as `{id:postid}`
- a handler in a variable, or code in another method that the handler passes `req` to
- a handler that a derived class can override
- a name in `RouteOrNone<T>`, when the handler may have a route the analyzer can't see: it is also called from a lambda, say, or is public in a library
- route values read in a hook

Next: [Reading requests](requests.md).
