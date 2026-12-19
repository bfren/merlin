# Running and deploying

## Running locally

```bash
dotnet run
```

The app listens on `http://localhost:5000`. To use another address, pass `--urls`, or set `ASPNETCORE_URLS`:

```bash
dotnet run -- --urls http://localhost:8080
```

Other settings come from ASP.NET Core as usual: `appsettings.json`, `appsettings.{Environment}.json`, environment variables and the command line. Set `ASPNETCORE_ENVIRONMENT=Development` on your own machine.

The project uses `Microsoft.NET.Sdk`, which doesn't copy `appsettings.json` or `wwwroot` to the output, so add them to the project file:

```xml
<ItemGroup>
  <Content Include="appsettings*.json" CopyToOutputDirectory="PreserveNewest" />
  <Content Include="wwwroot/**" CopyToPublishDirectory="PreserveNewest" />
</ItemGroup>
```

Files are found from the folder the app runs in, so run it from the folder that holds them.

## Publishing with native AOT

With `<PublishAot>true</PublishAot>` in the project file, publishing makes one native executable, which starts quickly and needs no .NET runtime:

```bash
dotnet publish -c Release -o publish
./publish/MyApp
```

- **Prerequisites.** Native AOT needs a C toolchain: on Linux, `clang` and `zlib1g-dev` (Debian and Ubuntu) or their equivalents; on macOS, the Xcode command line tools; on Windows, Visual Studio's *Desktop development with C++* workload. See [Microsoft's native AOT page](https://learn.microsoft.com/dotnet/core/deploying/native-aot/).
- **Build for the OS it runs on.** Native AOT can't build for another OS, so build a Linux server's executable on Linux or in Docker.
- **Publish early and often.** AOT warnings only show when you publish. Treat them as errors: a warning means the app may fail at runtime.
- **JSON.** Every type read or written as JSON must be in the context passed to `App`.

Without `PublishAot`, `dotnet publish` makes an ordinary .NET app, which needs the ASP.NET Core runtime where it runs.

## Docker

Build the executable in the SDK image, then copy it into `runtime-deps`, which has no .NET in it:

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

Add a `.dockerignore` with `bin/` and `obj/` in it. The .NET images listen on port 8080:

```bash
docker build -t myapp .
docker run -p 8080:8080 myapp
```

An app published without native AOT uses `mcr.microsoft.com/dotnet/aspnet:11.0` instead, with `ENTRYPOINT ["dotnet", "MyApp.dll"]`.

## Behind Caddy

Kestrel can face the internet, but a server in front of it can deal with HTTPS certificates and static files. With [Caddy](https://caddyserver.com), files that exist are served from `wwwroot` and everything else goes to Merlin:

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

Merlin then needs no static files middleware, and only sees requests for pages.

## Garbage collection

An app that references Merlin gets server GC, as `Microsoft.NET.Sdk.Web` gives it, unless the app sets `ServerGarbageCollection` itself. On .NET 11 server GC also turns on DATAS, which keeps the heap small when the app is quiet. To leave the GC as the SDK sets it, add `<MerlinGcDefaults>false</MerlinGcDefaults>` to the app's project. Test projects that reference Merlin get server GC too.

## Which version is running

`App.Version` gives the version of Merlin, such as `1.0.0-beta.26121901`. Showing it publicly also tells people which known bugs a site may have.
