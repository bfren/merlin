# Hooks and middleware

A **hook** is code that runs around your handlers, such as a check that must pass first, or a header to add to each reply. The examples on this page add to this `Program.cs` (see [Using the examples](README.md#using-the-examples)):

```csharp
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Merlin;
using Merlin.Domain;
using Merlin.Replies;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Wrap;
using Wrap.Extensions;
using Wrap.Linq;

var app = new App(args);

await app.RunAsync();
```

## Using hooks

Add a hook with `Use`, to the whole app, a group or one route:

```csharp
app.Router.Use(Hook.Timer());           // every request

app.Router.Group("/reports")
    .Use(Hook.NoStore())                // every route in the group
    .Map("/sales")
        .Use(Hook.Header("X-Robots-Tag", "noindex")) // this route
        .Get(_ => Reply.Text("Sales"));
```

They run from the outside in: the app's hooks, then the group's, then the route's, then the handler. Hooks in the same place run in the order you add them.

The app's hooks also run for a 404 or 405, when no route matches. The others don't.

## Standard hooks

| Hook | Does |
| --- | --- |
| `Hook.Timer()` | Adds a `Server-Timing` header, which browsers show in their developer tools |
| `Hook.Header(name, value)` | Sets a header |
| `Hook.NoStore()` | Tells browsers not to keep a copy, with `Cache-Control: no-store` |
| `Hook.NoSniff()` | Stops browsers guessing a reply's type from its content, with `X-Content-Type-Options: nosniff`. To cover static files too, [use middleware](#adding-a-header-to-every-response) |
| `Hook.CacheControl(value)` | Sets `Cache-Control` to a value of your own. Error replies are left alone, so that they aren't cached |
| `Hook.ErrorPages(page)` | Shows browsers a page when something goes wrong: see below |
| `Hook.Csrf()` | Refuses changes that another site makes as one of your users: see below |

### Error pages

By default, an error is sent as JSON. `Hook.ErrorPages` sends a page instead, if the client is a browser:

```csharp
app.Router
    .Use(Hook.Header("X-Frame-Options", "SAMEORIGIN"))
    .Use(Hook.ErrorPages(problem => Reply.Html($"<h1>{problem.Status}: {problem.Title}</h1>")));
```

```bash
curl -H "Accept: text/html" localhost:5000/nowhere
# <h1>404: Not Found</h1>

curl localhost:5000/nowhere
# {"title":"Not Found","status":404}
```

- **Add it to the app**, as here, so it covers 404s and 405s as well.
- **Add `Timer`, `Header` and `NoSniff` before it**, if you want their headers on error pages too.
- **Only clients that ask for `text/html` get the page.** Browsers do when someone opens a page. `curl` and JavaScript's `fetch` don't, unless you tell them to.
- **Only problems are replaced.** Any other reply is sent as the handler made it.

#### Showing what went wrong on the server

The message of a 5xx is in the log, but not in the reply, because it can give away how your app works. If the only people who use the app are the ones who run it, they may need to see it. This hook puts it in the problem's `detail`:

```csharp
app.Router.Group("/dns")
    .Use(ShowDetail())
    .Map("/status")
        .Get(_ => R.Fail("{Server} is not answering.", "BIND").WithKind(HttpKind.ServiceUnavailable));

static Hook ShowDetail() =>
    next => async req =>
    {
        var result = await next(req);
        if (result is not Failure f)
        {
            return result;
        }

        req.Logger.TryLog(f);
        return Reply.Error(f).Bind(reply => reply is ProblemReply p
            ? Reply.Problem(p.Content with { Detail = f.ToString() })
            : R.Wrap(reply));
    };
```

```bash
curl localhost:5000/dns/status
# {"title":"Service Unavailable","status":503,"detail":"BIND is not answering."}
```

- **To cover every route, add it to the app after `Hook.ErrorPages`.** The page can then show `problem.Detail`.
- **Keep the `TryLog`.** Merlin logs a failure that reaches it, but this hook replaces the failure with a reply, so nothing else will log it.
- **An exception isn't a failure yet when it gets here**, so its message stays in the log.

### Requests from other sites

If a browser signs your users in by itself, with a cookie or through a proxy, a form on another site can make changes as them. This is called cross-site request forgery, or CSRF. `Hook.Csrf` refuses those requests with a 403:

```csharp
app.Router.Group("/settings")
    .Use(Hook.Csrf())
    .Map("/name")
        .Post(_ => Reply.Text("Saved"));
```

```bash
curl -X POST -H "Sec-Fetch-Site: same-origin" localhost:5000/settings/name
# Saved

curl -X POST -H "Sec-Fetch-Site: cross-site" localhost:5000/settings/name
# {"title":"Forbidden","status":403,"detail":"Requests from other sites are not allowed."}
```

Browsers say where a request came from in the `Sec-Fetch-Site` header, or `Origin` in older ones. The hook uses [ASP.NET Core's check](https://learn.microsoft.com/aspnet/core/security/anti-request-forgery) of those headers, so your pages and forms don't need a token.

- **A GET is never refused**, so a GET handler must not change anything.
- **A subdomain is another site.** To let another origin in, allow it with credentials in your default [CORS policy](#aspnet-core-middleware), using `WithOrigins` and `AllowCredentials`.
- **A request with neither header is allowed**, such as one from `curl`.

If [a proxy handles HTTPS](running.md#behind-caddy), the app sees plain HTTP, so older browsers get a 403. To fix that, let the proxy say that the request came over HTTPS:

```csharp
app.Use(b => b.UseForwardedHeaders(new() { ForwardedHeaders = ForwardedHeaders.XForwardedProto }));
```

This needs `using Microsoft.AspNetCore.HttpOverrides;`. It only trusts a proxy on the same machine: for any other, [add its address](https://learn.microsoft.com/aspnet/core/host-and-deploy/proxy-load-balancer).

## Writing a hook

A hook is a function. It takes the next thing to run, and returns a handler to run in its place. This one checks for a key before it lets a request through:

```csharp
app.Router.Group("/keys")
    .Use(RequireKey("let-me-in"))
    .Map("/secret")
        .Get(_ => Reply.Text("The secret"));

static Hook RequireKey(string key) =>
    next => req => req.HeaderOrNone<string>("X-Api-Key") switch
    {
        Ok<Maybe<string>>(Some<string>(var sent))
            when CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(sent), Encoding.UTF8.GetBytes(key)) =>
            next(req),

        _ =>
            Reply.Error(R.Fail("A valid X-Api-Key header is required.").WithKind(HttpKind.Unauthorised)).AsTask()
    };
```

```bash
curl localhost:5000/keys/secret
# {"title":"Unauthorized","status":401,"detail":"A valid X-Api-Key header is required."}

curl -H "X-Api-Key: let-me-in" localhost:5000/keys/secret
# The secret
```

- `next(req)` runs the rest of the request. If you don't call it, the handler never runs.
- `Reply.Error` turns a failure into an error reply without logging it. Return the failure itself if you want it in the log.
- `AsTask()` is needed because a hook always returns a `Task`.
- `FixedTimeEquals` takes the same time wherever the keys differ. `==` can stop at the first difference, so someone could work out the key from how long replies take. Only the length of the key can still show.
- Keep a real key out of your code: read it from [configuration](services.md#configuration).

To change the reply, change the result of `next`:

```csharp
app.Router.Group("/about")
    .Use(PoweredBy("Merlin"))
    .Map("/us")
        .Get(_ => Reply.Text("About us"));

static Hook PoweredBy(string name) =>
    next => req =>
        next(req).MapAsync(reply => reply with
        {
            Headers = reply.Headers.SetItem("X-Powered-By", name)
        });
```

A hook is set up once for each route, when the app starts. Only the part after `req =>` runs for each request.

A hook can also use a service, such as a database: see [Hooks that need a service](services.md#hooks-that-need-a-service).

## ASP.NET Core middleware

Merlin runs on ASP.NET Core, so its middleware works too. Add it with `app.Use`:

```csharp
app.Use(
    services => services.AddCors(o => o.AddDefaultPolicy(p => p.WithOrigins("https://example.com"))),
    b => b.UseCors()
);
```

The first function adds the services the middleware needs, and the second adds the middleware. If it needs no services, leave the first one out.

Middleware runs on every request, before Merlin and its hooks. If middleware sends the reply itself, as it does for a static file, no hooks run.

### Adding a header to every response

Hooks don't run for static files, and a failure that no hook turns into a reply doesn't get their headers. To set a header on those as well, use middleware, and add it before `UseStaticFiles`:

```csharp
app.Use(b => b.Use((ctx, next) =>
{
    ctx.Response.Headers.XContentTypeOptions = "nosniff";
    return next(ctx);
}));
```

`nosniff` tells browsers to keep to the `Content-Type` you send. Without it, they can run a file as a script even if you send it as plain text, which matters most if you serve files that people upload. With it, a script or stylesheet sent with the wrong type stops working.

It doesn't make an uploaded `.html` or `.svg` file safe to open, because those can contain scripts. Keep uploads outside `wwwroot`, and send them as downloads, with a `downloadName` in [`Reply.File`](replies.md). If the name is empty, the browser may open the file instead.

If [Caddy serves your static files](running.md#behind-caddy), they never reach the app. Set the header there too, by adding `header X-Content-Type-Options nosniff` inside `handle @static`.

### Refusing a request in middleware

Refuse requests in a hook if you can. Hooks don't run for static files though, so to protect those as well, use middleware, and add it before `UseStaticFiles`:

```csharp
app.Use(b =>
{
    var logger = b.ApplicationServices.GetRequiredService<ILogger<App>>();

    b.Use(async (ctx, next) =>
    {
        if (!ctx.Request.Path.StartsWithSegments("/private") || ctx.User.Identity is { IsAuthenticated: true })
        {
            await next(ctx);
            return;
        }

        var written = await Reply.Html($"<h1>Please sign in</h1>")
            .Map(reply => reply with { Status = Status.Unauthorised })
            .BindAsync(reply => reply.WriteAsync(ctx.Response, new(), ctx.RequestAborted));

        if (written is Failure f)
        {
            logger.TryLog(f);
        }
    });
});
```

This needs `using Microsoft.Extensions.Logging;`.

```bash
curl localhost:5000/private/report.pdf
# <h1>Please sign in</h1>
```

- **Extra slashes don't get past the check.** Merlin turns `//private` into `/private` before your middleware runs.
- **On Windows, don't rely on this to protect files.** Windows reads `\` as a slash and ignores a dot at the end of a folder's name, so a file has paths that this check doesn't match. Keep private files outside `wwwroot`, and send them with [`Reply.File`](replies.md) from a route with a hook.
- **Send HTML or text.** `new()` is an empty set of JSON options, as middleware can't get the app's. `Reply.Json`, `Reply.Error` and `Reply.Problem` need those, so from here they send their status with an empty body.
- **Check what `WriteAsync` returns.** If the reply can't be written, it returns a failure and doesn't throw, and Merlin doesn't log it.

### Static files

Put the files in a folder called `wwwroot`, beside `Program.cs`:

```csharp
app.Use(b => b.UseStaticFiles());
```

`wwwroot/styles.css` is then at `/styles.css`. Any request that doesn't match a file goes on to your routes. To include the folder when you publish, see [Settings and static files](running.md#settings-and-static-files).

## Authentication

Merlin doesn't sign people in itself. Middleware or a hook works out who the user is, and handlers read it from `req.User`, or with `req.Claim<T>`.

### With a hook

This hook gives a request a user if it has the right key, and the handler reads the user's name:

```csharp
app.Router.Group("/account")
    .Use(SignInWithKey("bens-key", "Ben"))
    .Map("/name")
        .Get(req => from name in req.Claim<string>("name")
                    from reply in Reply.Text($"You are {name}")
                    select reply);

static Hook SignInWithKey(string key, string name) =>
    next => req => req.HeaderOrNone<string>("X-Api-Key") switch
    {
        Ok<Maybe<string>>(Some<string>(var sent))
            when CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(sent), Encoding.UTF8.GetBytes(key)) =>
            next(req with { User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("name", name)], "ApiKey")) }),

        _ =>
            next(req)
    };
```

```bash
curl -H "X-Api-Key: bens-key" localhost:5000/account/name
# You are Ben

curl localhost:5000/account/name
# {"title":"Unauthorized","status":401,"detail":"Claim name is missing because the user is not authenticated."}
```

`req.Claim<T>` is a 401 when nobody is signed in. For handlers that don't read a claim, add a hook that checks:

```csharp
app.Router.Group("/members")
    .Use(RequireUser())
    .Map("/news")
        .Get(_ => Reply.Text("News for members"));

static Hook RequireUser() =>
    next => req => req.User.Identity is { IsAuthenticated: true }
        ? next(req)
        : Reply.Error(R.Fail("Please sign in.").WithKind(HttpKind.Unauthorised)).AsTask();
```

### With JWT bearer tokens

This is a separate app, which uses ASP.NET Core's own middleware to read the user from a token:

```bash
dotnet add package Microsoft.AspNetCore.Authentication.JwtBearer
dotnet add package Microsoft.Bcl.Cryptography
```

The second package is there for security. Version 11.0.1 of the first one brings in an old `Microsoft.Bcl.Cryptography` with a [known vulnerability](https://github.com/advisories/GHSA-jhxf-6qff-p2jg), which the build reports as `NU1903`. Adding it yourself gets a fixed version.

```csharp
using Merlin;
using Merlin.Replies;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Wrap.Linq;

var app = new App(args);

app.Use(
    services => services.AddAuthentication().AddJwtBearer(o => o.MapInboundClaims = false),
    b => b.UseAuthentication()
);

app.Router
    .Map("/me")
        .Get(req => from user in req.Claim<string>("sub")
                    from reply in Reply.Text($"You are {user}")
                    select reply);

await app.RunAsync();
```

`MapInboundClaims = false` keeps the names that are in the token, such as `sub`. Without it, ASP.NET Core renames some of them.

To try it, make a token for your own machine with the .NET SDK, then run the app in the `Development` environment:

```bash
dotnet user-secrets init
TOKEN=$(dotnet user-jwts create --name ben --audience http://localhost:5000 --output token)
ASPNETCORE_ENVIRONMENT=Development dotnet run
```

In another terminal, with the same `TOKEN`:

```bash
curl -H "Authorization: Bearer $TOKEN" localhost:5000/me
# You are ben
```

In production, the tokens come from your sign-in service. Set its address and your app's name there in `appsettings.json`:

```json
{
  "Authentication": {
    "Schemes": {
      "Bearer": {
        "Authority": "https://login.example.com",
        "ValidAudiences": [ "my-app" ]
      }
    }
  }
}
```

`UseAuthentication` only works out who the user is. It doesn't refuse anyone: that is up to `req.Claim`, or a hook such as `RequireUser`. ASP.NET Core's `[Authorize]` and `UseAuthorization` work on its own endpoints, so they have no effect on Merlin's routes.

Next: [Services](services.md).
