# Dependencies

Handlers get their dependencies by closure, resolved once at startup. A request has no service provider, so a handler's dependencies are visible in its signature and tests can pass fakes directly.

A route takes a sync handler, an async handler, or a selector on an endpoint class for either. An endpoint class holds related handlers, and its constructor takes their dependencies. It is a singleton: the selector is stored as an internal factory and called once when the router is locked, after the service provider is built and before Kestrel starts, so a missing service fails `StartAsync`, not the first request. After that only resolved handlers are matched.

Factories can resolve registered singletons only. Per-request things such as a DB connection are injected as a singleton that creates them (`DbDataSource`, `IDbContextFactory<T>`, `Func<T>`) and opened inside the handler. See `Routes/Router.cs`, `Container.cs`, `Routes/Building/RouteBuilder.Get.cs` and the files in `Domain/`, and `apps/AppBasic` for an endpoint class mapped to a route.

Planned: attribute routes with a source generator (#47, which holds the design). Open: #57, #58.

## Decisions

- **Endpoint classes aren't resolved for each request** (2026-11-29). Resolving them from `RequestServices` would bring back the scoped lifetimes that factories rule out, move registration errors to the first request, and cost a scope and a resolve on every request.
