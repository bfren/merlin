# Testing

A handler is a function, so a test can call it and look at what it returns, without a server. This page uses [xunit](https://xunit.net) v3.

## The app to test

Tests need handlers they can call by name, so put them in a class, not in `Program.cs`. This page tests this one.

`MyApp/Posts.cs`:

```csharp
using System.Text.Json.Serialization;
using Merlin;
using Merlin.Domain;
using Merlin.Extensions;
using Merlin.Replies;
using Wrap;
using Wrap.Linq;

namespace MyApp;

internal sealed record class Post(int Id, string Title);

internal interface IPostStore
{
    Task<Result<Post>> FindAsync(int id, CancellationToken cancellation);
}

internal sealed class Posts(IPostStore store)
{
    public Task<Result<Reply>> Get(Req req) =>
        from id in req.Route<int>("id")
        from post in store.FindAsync(id, req.Cancellation)
        from reply in Reply.Json(post)
        select reply;
}

internal sealed class PostStore : IPostStore
{
    public Task<Result<Post>> FindAsync(int id, CancellationToken cancellation) =>
        Task.FromResult<Result<Post>>(id == 1
            ? new Post(1, "First post")
            : R.Fail("Post {Id} was not found.", id).WithKind(HttpKind.NotFound));
}

[JsonSerializable(typeof(Post))]
internal sealed partial class AppJson : JsonSerializerContext;
```

`MyApp/Site.cs` sets the app up, so that tests can start the same app as `Program.cs`:

```csharp
using Merlin;

namespace MyApp;

internal static class Site
{
    internal static App Create(string[] args)
    {
        var app = new App(args, AppJson.Default);

        app.Register<IPostStore, PostStore>();
        app.Register<Posts>();

        app.Router
            .Map("/posts/{id:int}")
                .Get<Posts>(posts => posts.Get);

        return app;
    }
}
```

`MyApp/Program.cs`:

```csharp
using MyApp;

await Site.Create(args).StartAsync();
```

These types are `internal`, so let the test project see them. Add this to `MyApp/MyApp.csproj`:

```xml
<ItemGroup>
  <InternalsVisibleTo Include="MyApp.Tests" />
</ItemGroup>
```

## The test project

Run these from the folder that holds `MyApp`:

```bash
dotnet new console -o MyApp.Tests
cd MyApp.Tests
rm Program.cs
dotnet add package xunit.v3
dotnet add package Wrap.Testing --prerelease
dotnet add reference ../MyApp
```

`Wrap.Testing` adds checks for results, such as `AssertOk`. xunit v3 makes the program that runs the tests, so the project has no `Program.cs` of its own.

## Testing a handler

Make a `Req` with the values the handler reads, call the handler, and check the reply.

`MyApp.Tests/PostsTests.cs`:

```csharp
using System.Text.Json;
using Merlin;
using Merlin.Domain;
using Merlin.Replies;
using Merlin.Routes;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Wrap;
using Wrap.Testing;
using Xunit;

namespace MyApp.Tests;

public class PostsTests
{
    [Fact]
    public async Task Get_Replies_With_The_Post()
    {
        var posts = new Posts(new FakeStore(new Post(7, "Lucky")));

        var result = await posts.Get(Request(7));

        var reply = Assert.IsType<JsonReply<Post>>(result.AssertOk());
        Assert.Equal("Lucky", reply.Content.Title);
    }

    [Fact]
    public async Task Get_Fails_When_There_Is_No_Post()
    {
        var posts = new Posts(new FakeStore(R.Fail("Nothing here.").WithKind(HttpKind.NotFound)));

        var result = await posts.Get(Request(7));

        result.AssertFailure().AssertKind(HttpKind.NotFound);
    }

    private static Req Request(int id) =>
        new(
            new DefaultHttpContext(),
            NullLogger.Instance,
            new Router(),
            RouteValuesDictionary.Empty.Add("id", id),
            new JsonSerializerOptions()
        );

    private sealed class FakeStore(Result<Post> result) : IPostStore
    {
        public Task<Result<Post>> FindAsync(int id, CancellationToken cancellation) =>
            Task.FromResult(result);
    }
}
```

Run the tests from `MyApp.Tests`:

```bash
dotnet run
```

The parts of a `Req` are:

| Argument | Set it when the handler reads |
| --- | --- |
| `DefaultHttpContext` | The query, headers, cookies, a form or a body. Set them on its `Request` first, such as `http.Request.QueryString = new("?page=2")` |
| `NullLogger.Instance` | `req.Logger`, to check what is logged |
| `Router` | `req.Url`. Map the named routes on it |
| `RouteValuesDictionary` | `req.Route`. The value must have the type in the template, so `7`, not `"7"` |
| `JsonSerializerOptions` | `req.Json<T>()` or `req.Form<T>()`. Use `new(JsonSerializerDefaults.Web) { TypeInfoResolver = AppJson.Default }` |

## Testing the whole app

To test the routes, hooks and JSON as well, start the app and send it requests. This class starts it on a free port, and stops it when the test ends.

`MyApp.Tests/TestApp.cs`:

```csharp
using Merlin;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace MyApp.Tests;

internal sealed class TestApp(HttpClient client, Action stop, Task run) : IAsyncDisposable
{
    internal HttpClient Client { get; } = client;

    internal static async Task<TestApp> StartAsync()
    {
        var app = Site.Create(["--urls", "http://127.0.0.1:0"]);
        var started = new TaskCompletionSource<(string Address, Action Stop)>();

        app.Use(b =>
        {
            var lifetime = b.ApplicationServices.GetRequiredService<IHostApplicationLifetime>();
            var addresses = b.ServerFeatures.GetRequiredFeature<IServerAddressesFeature>();
            lifetime.ApplicationStarted.Register(() => started.SetResult((addresses.Addresses.First(), lifetime.StopApplication)));
        });

        var run = app.StartAsync();

        // if the app can't start, show why instead of waiting
        if (await Task.WhenAny(started.Task, run) == run)
        {
            await run;
        }

        var (address, stop) = await started.Task;
        return new(new HttpClient { BaseAddress = new(address) }, stop, run);
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        stop();
        await run;
    }
}
```

`MyApp.Tests/SiteTests.cs`:

```csharp
using System.Net;
using Xunit;

namespace MyApp.Tests;

public class SiteTests
{
    [Fact]
    public async Task Post_Is_Sent_As_Json()
    {
        await using var app = await TestApp.StartAsync();

        var body = await app.Client.GetStringAsync("/posts/1", TestContext.Current.CancellationToken);

        Assert.Equal("""{"id":1,"title":"First post"}""", body);
    }

    [Fact]
    public async Task Missing_Post_Is_A_404()
    {
        await using var app = await TestApp.StartAsync();

        var response = await app.Client.GetAsync("/posts/2", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
```

Next: [Running and deploying](running.md).
