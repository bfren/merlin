# Hooks and middleware

## Hooks

A hook wraps handlers: it gets the next handler and returns the one to run in its place. It can check the request, change the reply or reply itself. Add one to the router, a group or a route with `Use`:

```csharp
app.Router.Use(Hook.Timer());               // every request, including 404s and 405s

app.Router.Group("/admin")
    .Use(RequireKey("let-me-in"))           // every route in the group
    .Map("/users")
        .Use(Hook.NoStore())                // only this route
        .Get(ListUsers);
```

The router's hooks run first, then each group's from the outside in, then the route's. Only the router's run for a request that matches no route.

### Standard hooks

They are static members of `Hook`, from `Merlin.Extensions`:

| Hook | Does |
| --- | --- |
| `Hook.Timer()` | adds a `Server-Timing` header, which browsers show in their developer tools |
| `Hook.NoStore()` | sets `Cache-Control: no-store` |
| `Hook.CacheControl(value)` | sets `Cache-Control`, but not on error replies |
| `Hook.Header(name, value)` | sets any header |
| `Hook.ErrorPages(page)` | sends a page in place of a problem's JSON to browsers |

Use `ErrorPages` on the router, so it covers 404s and 405s too, and add `Timer` and `Header` before it to have them on error pages as well:

```csharp
app.Router
    .Use(Hook.Header("X-Frame-Options", "SAMEORIGIN"))
    .Use(Hook.ErrorPages(p => Reply.Html(Views.Error(p.Status, p.Title))));
```

Clients that don't ask for HTML, such as `fetch` and `curl`, still get the JSON.

### Writing a hook

A hook is a function `next => req => …`. This one refuses a request without the right key, and never calls the handler:

```csharp
static Hook RequireKey(string key) =>
    next => req => req.HeaderOrNone<string>("X-Api-Key") switch
    {
        Ok<Maybe<string>>(Some<string>(var k)) when k == key =>
            next(req),

        _ =>
            Reply.Error(R.Fail("A valid X-Api-Key header is required.").WithKind(HttpKind.Unauthorised)).AsTask()
    };
```

It replies with a 401 rather than returning a failure, so a wrong key isn't logged as an error.

A hook is called once for each route when the app starts, not on each request, so work done outside `req => …` is done once. A hook that needs a service is made with `Use<T>`, such as `Use<IClock>(clock => next => req => …)`, which gets the service as a handler does (see [Services](services.md)).

## ASP.NET Core middleware

Middleware runs before Merlin, on every request. Add it, and any services it needs, with `app.Use`:

```csharp
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

app.Use(
    s => s.AddCors(o => o.AddDefaultPolicy(p => p.WithOrigins("https://example.com"))),
    b => b.UseCors()
);

app.Use(b => b.UseStaticFiles());
```

- **Static files.** `UseStaticFiles` serves `wwwroot`, and requests for anything else go on to Merlin. In production, Caddy or another server can serve them instead: see [Running and deploying](running.md#behind-caddy).
- **Authentication.** Middleware sets the user, and handlers read it with `req.User` and `req.Claim<T>(name)`.
- Replies from middleware never reach a hook, so a header that every response needs is set with middleware.

Next: [Services](services.md).
