# Merlin: a small web framework for .NET

![GitHub release (latest by date including pre-releases)](https://img.shields.io/github/v/release/bfren/merlin?include_prereleases&label=Release) [![Nuget](https://img.shields.io/nuget/dt/Merlin?label=Downloads)](https://www.nuget.org/packages/Merlin/) [![GitHub](https://img.shields.io/github/license/bfren/merlin?label=Licence)](https://mit.bfren.dev/2022)<br/>[![Test](https://github.com/bfren/merlin/actions/workflows/test.yml/badge.svg)](https://github.com/bfren/merlin/actions/workflows/test.yml) [![AOT Smoke](https://github.com/bfren/merlin/actions/workflows/aot-smoke.yml/badge.svg)](https://github.com/bfren/merlin/actions/workflows/aot-smoke.yml)

Merlin is a small web framework for .NET, in the style of [Hono](https://hono.dev). A handler is a function from a request to a `Result<Reply>`, so a request is one chain of steps, and anything that goes wrong is a `Failure`, not an exception. It is built on [Wrap](https://github.com/bfren/wrap)'s `Maybe<T>` and `Result<T>`, and works with native AOT.

Kestrel handles HTTP. Merlin handles routing, reading the request, replies and failures.

## Example

```csharp
using Merlin;
using Merlin.Extensions;
using Merlin.Replies;
using Wrap;
using Wrap.Linq;

var app = new App(args);

app.Router
    .Map("/")
        .Get(_ => Reply.Text("Hello, world!"))
    .Map("/hello/{name}")
        .Get(req => from name in req.Route<string>("name")
                    from reply in Reply.Text($"Hello, {name}!")
                    select reply)
    .Map("/double/{n:int}")
        .Get(req => from n in req.Route<int>("n")
                    from reply in Reply.Text((n * 2).ToString())
                    select reply);

await app.StartAsync();
```

`/double/21` replies `42`. `/double/abc` doesn't match the route, so it is a 404, and a `POST` to `/hello/ben` is a 405.

## What it does

- **Typed routes.** `{id:int}`, `{day:dateonly}`, optional `{page:int?}` and catch-all `{path:*}` parameters, groups, a base path, and URLs built from named routes. A handler that reads a route value its template doesn't have is a build error.
- **Typed request values.** Route, query, header, cookie, claim and form values, and JSON and form bodies, each read as a `Result`.
- **Replies** for text, HTML, JSON, files, streams, redirects and RFC 9457 problems. A `Failure` becomes a problem reply, with the status its kind gives.
- **Hooks** around handlers, for auth, caching headers, timing and error pages.
- **HTML templates** (`.plume` files), compiled to C# when the app builds and checked by the compiler.
- **Native AOT.** No reflection in the request path: JSON uses your source-generated context.
- **ASP.NET Core middleware** still works, for static files, CORS, authentication and the rest.

## Install

Merlin needs the .NET 11 SDK. Start with a console app and add the package:

```bash
dotnet new console -o MyApp
cd MyApp
dotnet add package Merlin --prerelease
```

Merlin brings [Wrap](https://www.nuget.org/packages/wrap/) with it. Then follow [Getting started](https://github.com/bfren/merlin/blob/main/docs/getting-started.md).

## Documentation

- [Getting started](https://github.com/bfren/merlin/blob/main/docs/getting-started.md): a first app, step by step
- [Routing](https://github.com/bfren/merlin/blob/main/docs/routing.md): templates, parameter types, groups and URLs
- [Reading requests](https://github.com/bfren/merlin/blob/main/docs/requests.md): route, query, header and form values, and JSON bodies
- [Replies and failures](https://github.com/bfren/merlin/blob/main/docs/replies.md)
- [Hooks and middleware](https://github.com/bfren/merlin/blob/main/docs/hooks.md)
- [Services](https://github.com/bfren/merlin/blob/main/docs/services.md): giving handlers their dependencies
- [HTML templates](https://github.com/bfren/merlin/blob/main/docs/templates.md)
- [Running and deploying](https://github.com/bfren/merlin/blob/main/docs/running.md): configuration, native AOT, Docker and Caddy

The XML docs on each type and method hold the detail. How Merlin is built, and why, is in the [design docs](https://github.com/bfren/merlin/blob/main/docs/design/README.md).

## Licence

> [MIT](https://mit.bfren.dev/2022)

## Copyright

> Copyright (c) 2022-2026 [bfren](https://bfren.dev) (unless otherwise stated)
