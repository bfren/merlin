# Merlin

![Merlin: a small web framework for .NET](https://raw.githubusercontent.com/bfren/merlin/main/artwork/banner.png)

![GitHub release (latest by date including pre-releases)](https://img.shields.io/github/v/release/bfren/merlin?include_prereleases&label=Release) [![Nuget](https://img.shields.io/nuget/dt/Merlin?label=Downloads)](https://www.nuget.org/packages/Merlin/) [![GitHub](https://img.shields.io/github/license/bfren/merlin?label=Licence)](https://mit.bfren.dev/2022)<br/>[![Test](https://github.com/bfren/merlin/actions/workflows/test.yml/badge.svg)](https://github.com/bfren/merlin/actions/workflows/test.yml) [![AOT Smoke](https://github.com/bfren/merlin/actions/workflows/aot-smoke.yml/badge.svg)](https://github.com/bfren/merlin/actions/workflows/aot-smoke.yml)

[NuGet](https://www.nuget.org/packages/Merlin/) - [Documentation](https://github.com/bfren/merlin/blob/main/docs/README.md) - [Changelog](https://github.com/bfren/merlin/blob/main/CHANGELOG.md)

## Introduction

A small web framework for .NET, in the style of [Hono](https://hono.dev). You map a route to a handler, and a handler is a function that takes a request and returns a reply or a failure.

It is built on [Wrap](https://github.com/bfren/wrap), and adds:

- a router with typed parameters, such as `{id:int}`
- methods that read the request: route, query, form and header values, and JSON bodies
- replies for text, HTML, JSON, files and redirects
- failures that become error replies with the right status, so handlers don't throw exceptions
- HTML templates that the compiler checks

Kestrel, ASP.NET Core's web server, handles HTTP underneath. Merlin works with native AOT, so an app can be published as one small executable.

## Quickstart

You need the [.NET 11 SDK](https://dotnet.microsoft.com/download). Create a console app and add Merlin:

```bash
dotnet new console -o MyApp
cd MyApp
dotnet add package Merlin --prerelease
```

Replace everything in `Program.cs` with:

```csharp
using System.Text.Json.Serialization;
using Merlin;
using Merlin.Domain;
using Merlin.Replies;
using Wrap;
using Wrap.Linq;

var app = new App(args, AppJson.Default);

app.Router
    .Use(Hook.Timer())
    .Map("/")
        .Get(_ => Reply.Text("Hello, world!"))
    .Map("/hello/{name}")
        .Get(req => from name in req.Route<string>("name")
                    from reply in Reply.Html($"<h1>Hello, {name}!</h1>")
                    select reply)
    .Map("/posts/{id:int}")
        .Get(req => from id in req.Route<int>("id")
                    from post in FindPost(id)
                    from reply in Reply.Json(post)
                    select reply)
    .Map("/posts")
        .Post(req => from post in req.Json<Post>()
                     from reply in Reply.Json(post)
                     select reply with { Status = Status.Created });

await app.RunAsync();

static Result<Post> FindPost(int id) =>
    id == 1
        ? new Post(1, "First post")
        : R.Fail("Post {Id} was not found.", id).WithKind(HttpKind.NotFound);

internal sealed record class Post(int Id, string Title);

[JsonSerializable(typeof(Post))]
internal sealed partial class AppJson : JsonSerializerContext;
```

Run it with `dotnet run`, then try it from another terminal:

```bash
curl localhost:5000/
# Hello, world!

curl localhost:5000/hello/Ben
# <h1>Hello, Ben!</h1>

curl localhost:5000/posts/1
# {"id":1,"title":"First post"}

curl localhost:5000/posts/2
# {"title":"Not Found","status":404,"detail":"Post 2 was not found."}

curl localhost:5000/posts -H "Content-Type: application/json" -d '{"id":3,"title":"New post"}'
# {"id":3,"title":"New post"}
```

What each part does:

1. `Map` adds a route, and `Get` or `Post` gives it a handler. `{id:int}` only matches a whole number, so `/posts/abc` is a 404.
2. Each `from` line is one step. If a step fails, the rest are skipped and Merlin sends an error reply. Here, `FindPost` fails with the kind `NotFound`, so the reply is a 404.
3. `Reply.Html` encodes the values in the string, so a name can't add HTML of its own to the page.
4. `AppJson` lists the types the app reads and writes as JSON. Every one must be in the list.
5. `Hook.Timer()` is a hook: it runs around every handler. This one adds a `Server-Timing` header, which browsers show in their developer tools.

Next, read [Getting started](https://github.com/bfren/merlin/blob/main/docs/getting-started.md), which builds an app one step at a time.

## Features

- 🧭 [Typed routes](https://github.com/bfren/merlin/blob/main/docs/routing.md), with optional and catch-all parameters, groups, and URLs built from route names
- ✅ [Routes checked when you build](https://github.com/bfren/merlin/blob/main/docs/routing.md#routes-are-checked-when-the-app-builds): reading `{id:int}` as a `Guid` is a build error
- 📥 [Typed request values](https://github.com/bfren/merlin/blob/main/docs/requests.md) from the route, query, headers, cookies, claims and forms, and JSON bodies
- 📤 [Replies](https://github.com/bfren/merlin/blob/main/docs/replies.md) for text, HTML, JSON, files, streams and redirects
- 🚦 [Failures become error replies](https://github.com/bfren/merlin/blob/main/docs/replies.md#failures) in the standard [RFC 9457](https://www.rfc-editor.org/rfc/rfc9457) format, and are logged
- 🪝 [Hooks](https://github.com/bfren/merlin/blob/main/docs/hooks.md) around handlers, for API keys, caching headers, timing and error pages
- 🧩 [ASP.NET Core middleware](https://github.com/bfren/merlin/blob/main/docs/hooks.md#aspnet-core-middleware) still works, for static files, CORS and authentication
- 📄 [HTML templates](https://github.com/bfren/merlin/blob/main/docs/templates.md), compiled to C# and encoded by default
- 🧪 [Handlers are plain functions](https://github.com/bfren/merlin/blob/main/docs/testing.md), so you can test them without a server
- 🚀 [Native AOT](https://github.com/bfren/merlin/blob/main/docs/running.md#publishing-with-native-aot), as Merlin uses no reflection to handle a request

## Documentation

| Page | Covers |
| --- | --- |
| [Getting started](https://github.com/bfren/merlin/blob/main/docs/getting-started.md) | A first app, one step at a time |
| [Results and failures](https://github.com/bfren/merlin/blob/main/docs/wrap.md) | `Result`, `Maybe` and `from … select`, for anyone new to Wrap |
| [Routing](https://github.com/bfren/merlin/blob/main/docs/routing.md) | Templates, parameter types, groups and URLs |
| [Reading requests](https://github.com/bfren/merlin/blob/main/docs/requests.md) | Route, query, header and form values, and JSON bodies |
| [Replies and failures](https://github.com/bfren/merlin/blob/main/docs/replies.md) | Each kind of reply, headers, cookies and error replies |
| [Hooks and middleware](https://github.com/bfren/merlin/blob/main/docs/hooks.md) | Code that runs around handlers, and authentication |
| [Services](https://github.com/bfren/merlin/blob/main/docs/services.md) | Giving handlers a database or other dependency, and configuration |
| [HTML templates](https://github.com/bfren/merlin/blob/main/docs/templates.md) | `.plume` files |
| [Testing](https://github.com/bfren/merlin/blob/main/docs/testing.md) | Testing handlers, and the whole app |
| [Running and deploying](https://github.com/bfren/merlin/blob/main/docs/running.md) | Settings, native AOT, Docker and Caddy |

The [design docs](https://github.com/bfren/merlin/blob/main/docs/design/README.md) explain how Merlin works inside, and why.

## Agent skill

Merlin has a skill for coding agents, such as Claude Code, so that they write apps the way these docs do. To add it to Claude Code:

```text
/plugin marketplace add bfren/merlin
/plugin install merlin@bfren-merlin
```

For other agents, use [skills.sh](https://skills.sh):

```text
npx skills add bfren/merlin
```

The agent loads the skill when it works on a Merlin app. This skill is short: it sends the agent to the full one, which is inside the NuGet package, so that it matches the version of Merlin your app uses. The agent may ask to read your NuGet packages folder, which is outside your project. Versions up to 1.0.0-rc.2 don't have the full skill, so for those the agent reads the docs for that version.

You can read the full skill in [`SKILL.md`](https://github.com/bfren/merlin/blob/main/src/Merlin/skills/merlin/SKILL.md).

## Versions

This is a release candidate for Merlin 1.0, so a new version can still change how the API works. Before you update, read the [changelog](https://github.com/bfren/merlin/blob/main/CHANGELOG.md), where each breaking change is marked **Breaking**.

## Troubleshooting

### The compiler says "Could not find an implementation of the query pattern"

Add `using Wrap.Linq;`, which makes `from … select` work with Merlin's types.

### The compiler says "'Req' does not contain a definition for 'Route'"

Add `using Merlin;`. The methods that read the request are all in it.

### A JSON reply is a 500, and the log says "JsonTypeInfo metadata for type … was not provided"

The type isn't in your `JsonSerializerContext`. Add `[JsonSerializable(typeof(YourType))]` to it, and check the context is passed to `new App(args, AppJson.Default)`.

### On a Mac, `localhost:5000` gives an empty 403

Your app isn't running. macOS uses port 5000 for AirPlay Receiver, which answers when your app doesn't.

## FAQs

### Why is a wrong route value a 404, not a 400?

`/posts/{id:int}` only matches when `id` is a whole number. `/posts/abc` matches no route, so there is nothing at that address.

### Can I use .NET 10?

No. Merlin needs .NET 11, because it uses features of C# 15.

### Does Merlin handle HTTPS?

Kestrel can, if you call `app.Builder.WebHost.UseKestrelHttpsConfiguration()` before starting the app, but it is simpler to put a server such as Caddy in front, which gets the certificates for you. See [Behind Caddy](https://github.com/bfren/merlin/blob/main/docs/running.md#behind-caddy).

## Licence

> [MIT](https://mit.bfren.dev/2022)

## Copyright

> Copyright (c) 2022-2026 [bfren](https://bfren.dev) (unless otherwise stated)
