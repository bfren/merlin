# Hosting: App and the Kestrel adapter

`App` builds a slim `WebApplication`, owns the router and the app's one set of JSON options, and runs one adapter that turns an `HttpContext` into a `Req`, runs the matched handler and writes the `Reply`. Handler factories are resolved after the service provider is built and before Kestrel starts, and no route can be added after that. An app passes its own source-generated JSON contexts when it creates the `App`; they list types only, and Merlin's own context is added to them. See `App.cs` and `App.Adapter.cs`, and `apps/AppBasic` for a whole app.

**Project setup**

- Library (`Merlin.csproj`): plain `Microsoft.NET.Sdk`, `<FrameworkReference Include="Microsoft.AspNetCore.App" />`, `<IsAotCompatible>true</IsAotCompatible>`. No `Microsoft.AspNetCore.*` NuGet packages: those are frozen at 2.x.
- Apps: `<PublishAot>true</PublishAot>`; publish early, because AOT warnings only show in the publish build.
- Docker: framework-dependent deploys need the `aspnet` runtime image; AOT builds need neither.

**The builder**

- **`App` keeps `CreateSlimBuilder`** ([#203](https://github.com/bfren/merlin/issues/203)). `CreateEmptyBuilder` with everything the docs promise added back allocates the same per request and starts no faster, and saves only about 0.5 MB of a 9 MB AOT executable, for a list Merlin would have to maintain. With nothing added back it starts about 5 ms sooner, but has no settings or logging.
- **ASP.NET Core's request log is off unless an app turns it on**: it was nearly everything a request allocated ([figures](../performance-report.md#aspnet-cores-request-log)). Trace IDs aren't passed between services without it, which was accepted because one setting brings that back. See the constructor in `App.cs`, and `RunAsync_Tests.Request_Log.cs`.
- **Merlin keeps Kestrel's default limits and protocols** ([#204](https://github.com/bfren/merlin/issues/204)). None is wrong for most Merlin apps, ASP.NET Core's documentation applies as it is, and an app can change them with `ConfigureKestrel`. HTTP/1.1, the default without HTTPS, is enough behind a proxy, which can still use HTTP/2 and 3 with browsers.

## Failures and logging

Expected outcomes are replies; a `Failure` means something went wrong. Every Failure is logged, and if the response hasn't started, it becomes an error reply.

- **Not found / method not allowed** are produced by the router as replies (404 / 405 with `Allow`), never Failures.
- **Status from kind:** an error reply takes its status from the failure's kind, and a 4xx problem's detail is the failure's message (see [Replies](replies.md)). Context and exceptions go to the log, never to the client.
- **A client that has gone is not an error**, and **anything thrown while handling a request becomes a Failure**: see `App.Adapter.cs`.
- **A 5xx's message stays out of the reply**, and there is no option to show it. An app whose only users are the people who run it can show it with a hook of its own, which [Hooks](../hooks.md#showing-what-went-wrong-on-the-server) shows ([#195](https://github.com/bfren/merlin/issues/195)).
- **Logging a Failure** uses Wrap's `logger.Log` and `logger.TryLog`, which moved there from Merlin ([#42](https://github.com/bfren/merlin/issues/42)).

- **Repeated slashes in a path become one before middleware runs** ([#253](https://github.com/bfren/merlin/issues/253)), so that middleware, static files and the router see the same path. See `App.Run.cs`.

## Static files

Static files come from Kestrel's middleware or from Caddy, not from Merlin. A hand-written file server has to get path traversal, MIME types, `ETag` / `304`, `Range` / `206` and `HEAD` right, and none of that is the learning goal.

- **In-app:** `app.Use(b => b.UseStaticFiles())`; unmatched requests fall through to Merlin (`Use_Tests.Static_Files`).
- **`App.Json` stays internal.** Middleware that refuses a request for a static file sends HTML or text, which need no JSON options. Making them public would only help there, and can be done later without breaking anyone ([#195](https://github.com/bfren/merlin/issues/195)).
- **Deployed:** let Caddy serve the files, so Merlin only sees dynamic requests.
- **Kestrel stays.** It handles HTTP parsing, TLS, HTTP/2 and 3, and the limits that stop slow-client and smuggling attacks. A hand-written HTTP engine could be a second adapter beside it someday, never a replacement on the internet.
