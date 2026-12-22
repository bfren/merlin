# Running and deploying

The examples on this page use an app called `MyApp`, such as the one from [Getting started](getting-started.md).

## Running on your own machine

```bash
dotnet run
```

The app listens on `http://localhost:5000`. To use another address, pass `--urls`, or set the environment variable `ASPNETCORE_URLS`:

```bash
dotnet run -- --urls http://localhost:8080
```

## Settings and static files

Settings come from these places. A later one replaces an earlier one:

1. `appsettings.json`
2. `appsettings.{Environment}.json`, such as `appsettings.Development.json`
3. environment variables
4. the command line

The environment is `Production` unless you set `ASPNETCORE_ENVIRONMENT`. Set it to `Development` on your own machine.

A console project doesn't copy these files, or the `wwwroot` folder, when you publish. If your app has them, add this to `MyApp.csproj`:

```xml
<ItemGroup>
  <Content Include="appsettings*.json" CopyToPublishDirectory="PreserveNewest" />
  <Content Include="wwwroot/**" CopyToPublishDirectory="PreserveNewest" />
</ItemGroup>
```

The app looks for them in the folder you run it **from**, which isn't always the folder it is in. Change to its folder first.

## Limits

Merlin keeps the limits of Kestrel, ASP.NET Core's web server, such as 30 MB for a request body. Change them in code, before you start the app, with `app.Builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = 1_000_000)`. A `Kestrel:Limits` section in your settings does nothing, and there is no warning. Microsoft's [Kestrel options page](https://learn.microsoft.com/aspnet/core/fundamentals/servers/kestrel/options) lists all the limits.

## Logging every request

ASP.NET Core can write a line to the log when each request starts and finishes. Merlin turns this off, because it uses about 1.6 KB of memory for every request, which is far more than Merlin itself does. To turn it on, add this to `appsettings.json`:

```json
{
  "Logging": {
    "LogLevel": {
      "Microsoft.AspNetCore.Hosting.Diagnostics": "Information"
    }
  }
}
```

- **Use the whole name.** The most specific name wins, so setting `Default` or `Microsoft.AspNetCore` here leaves it off.
- **A level set for one provider beats this section**, whatever its name. If your settings have `"Default": "Information"` under `Logging:Console:LogLevel`, for example, the console logs every request. To stop it, set the whole name to `None` there too.
- **To see it once**, use the command line instead: `dotnet run -- --Logging:LogLevel:Microsoft.AspNetCore.Hosting.Diagnostics=Information`.

Failures are logged either way, but some other things are off with it. To have them without a line for each request, use `Warning` in place of `Information`. This brings back the 1.6 KB per request, because that is what the memory is for:

- **Tracing between services.** ASP.NET Core reads the trace ID that another service sends in the `traceparent` header, and `HttpClient` passes it on to the services you call. Without it, each service starts a trace of its own.
- **The path, request ID and trace ID in log scopes**, which ASP.NET Core can add to everything logged during a request.
- **A warning when the app starts** that `ASPNETCORE_HTTP_PORTS`, which Microsoft's Docker images set, is ignored because you set the address another way.

## Publishing

```bash
dotnet publish -c Release -o publish
cd publish
./MyApp
```

This makes an ordinary .NET app, which needs the ASP.NET Core 11 runtime on the machine it runs on.

## Publishing with native AOT

Native AOT (ahead-of-time compilation) makes one executable that starts faster and doesn't need .NET on the machine. Add this to the `PropertyGroup` in `MyApp.csproj`, then publish in the same way:

```xml
<PublishAot>true</PublishAot>
```

- **You need a C compiler.** On Linux, install `clang` and `zlib1g-dev`. On macOS, install the Xcode command line tools. On Windows, install Visual Studio with *Desktop development with C++*. Microsoft's [native AOT page](https://learn.microsoft.com/dotnet/core/deploying/native-aot/) has the details.
- **On macOS, use Microsoft's .NET SDK**, not Homebrew's, which stops with `ld: library 'ssl' not found`.
- **Publish on the system you will run on.** Native AOT can't build a Linux app on Windows or macOS. Use Docker for that, as below.
- **Publish often.** Some problems with native AOT only show when you publish, as warnings with a code that starts with `IL`, such as `IL2026`. Fix them all, because the app may fail where there is one.

## Docker

This `Dockerfile` builds the app with native AOT, then copies it into a small image with no .NET in it:

```dockerfile
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
RUN apt-get update && apt-get install -y --no-install-recommends clang zlib1g-dev
WORKDIR /src
COPY . .
RUN dotnet publish -c Release -o /app

FROM mcr.microsoft.com/dotnet/runtime-deps:11.0
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
ENTRYPOINT ["./MyApp"]
```

Put it beside `MyApp.csproj`, with a `.dockerignore` so that files from your own builds aren't copied in:

```text
bin/
obj/
publish/
```

Then build and run it. In Microsoft's images, the app listens on port 8080:

```bash
docker build -t myapp .
docker run --rm -p 8080:8080 myapp
```

```bash
curl localhost:8080
# Hello, world!
```

Without native AOT, leave out the `apt-get` line, use `mcr.microsoft.com/dotnet/aspnet:11.0` for the second image, and end with `ENTRYPOINT ["dotnet", "MyApp.dll"]`.

## Behind Caddy

On the internet, put a web server in front of your app to look after HTTPS. [Caddy](https://caddyserver.com) gets and renews the certificates for you. This `Caddyfile` also serves the files in `wwwroot`, and sends everything else to the app:

```caddyfile
example.com {
	root * /srv/myapp/wwwroot
	@static file
	handle @static {
		file_server
	}
	handle {
		reverse_proxy localhost:8080
	}
}
```

The app then doesn't need `UseStaticFiles`.

The app sees every request as coming from Caddy, over HTTP. If it needs the visitor's own address, add ASP.NET Core's [forwarded headers middleware](https://learn.microsoft.com/aspnet/core/host-and-deploy/proxy-load-balancer).

## Garbage collection

The garbage collector (GC) frees memory that your app has finished with. .NET has two kinds, and Merlin turns on the one made for servers, as ASP.NET Core's own project type does. On .NET 11, it also keeps memory use low when the app is quiet.

To choose for yourself, set `ServerGarbageCollection` to `true` or `false` in the project file. To stop Merlin setting it at all, add `<MerlinGcDefaults>false</MerlinGcDefaults>`. Test projects that use Merlin get the server GC too.

## Which version is running

`App.Version` is the version of Merlin the app uses, such as `1.0.0-beta.26121901`. Think before showing it on a public page, as it also tells people which known bugs the site may have.
