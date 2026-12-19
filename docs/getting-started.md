# Getting started

## Install

Merlin needs the .NET 11 SDK. Make a console app and add the package:

```bash
dotnet new console -o MyApp
cd MyApp
dotnet add package Merlin --prerelease
```

The project stays on `Microsoft.NET.Sdk`: Merlin brings in ASP.NET Core itself. Turn on native AOT now, because its warnings only show when you publish:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net11.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <PublishAot>true</PublishAot>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Merlin" Version="1.0.0-beta.26121901" />
  </ItemGroup>
</Project>
```

## Usings

```csharp
using Merlin;                 // App and Req
using Merlin.Domain;          // Handler, Hook, Status and HttpKind
using Merlin.Extensions;      // reading the request (req.Route, req.Query, ...) and the standard hooks
using Merlin.Replies;         // Reply
using Merlin.Plume;           // HTML templates
using Merlin.Plume.Extensions; // Reply.Html
using Wrap;                   // Result, Maybe, R and M
using Wrap.Extensions;        // Map, Bind and Wrap's other methods
using Wrap.Linq;              // from … select
```

Add only the ones a file needs.

## A first app

Replace `Program.cs`:

```csharp
using System.Text.Json.Serialization;
using Merlin;
using Merlin.Domain;
using Merlin.Extensions;
using Merlin.Replies;
using Wrap;
using Wrap.Linq;

var app = new App(args, AppJson.Default);

app.Router
    .Map("/")
        .Get(_ => Reply.Text("Hello, world!"))
    .Map("/posts/{id:int}")
        .Get(req => from id in req.Route<int>("id")
                    from post in FindPost(id)
                    from reply in Reply.Json(post)
                    select reply)
    .Map("/posts")
        .Post(req => from post in req.Json<Post>()
                     from reply in Reply.Json(post)
                     select reply);

await app.StartAsync();

static Result<Post> FindPost(int id) =>
    id == 1
        ? new Post(1, "First post")
        : R.Fail("Post {Id} was not found.", id).WithKind(HttpKind.NotFound);

internal sealed record class Post(int Id, string Title);

[JsonSerializable(typeof(Post))]
internal sealed partial class AppJson : JsonSerializerContext;
```

Run it:

```bash
dotnet run
```

It listens on `http://localhost:5000`:

```bash
curl localhost:5000/posts/1
# {"id":1,"title":"First post"}

curl localhost:5000/posts/2
# {"title":"Not Found","status":404,"detail":"Post 2 was not found."}

curl -X POST localhost:5000/posts -H "Content-Type: application/json" -d '{"id":3,"title":"New"}'
# {"id":3,"title":"New"}
```

What happened:

- `Map` adds a route, and `Get` and `Post` give it a handler for each method. The next `Map` starts the next route.
- A handler is one `from … select` chain. Each step returns a `Result`, and the first `Failure` stops the chain.
- `FindPost` fails with the `NotFound` kind, so the client gets a 404 [problem reply](https://www.rfc-editor.org/rfc/rfc9457) with the failure's message. A failure with no kind is a 500, and its message stays in the log.
- Every type read or written as JSON is listed in a `JsonSerializerContext`, passed to `App`. That is what lets the app run under native AOT. A type that isn't listed fails when it is used.
- `StartAsync` checks the routes and services, then runs until the app is stopped. Add every route before it.

## A whole app

[`apps/AppBasic`](../apps/AppBasic/Program.cs) has most of Merlin in one small app: a base path, groups, hooks, a service, JSON and a template.

Next: [Routing](routing.md).
