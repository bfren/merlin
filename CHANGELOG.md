# Changelog

All notable changes to Merlin are listed here. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

Changes up to 1.0.0-beta.26121601 are in the [GitHub releases](https://github.com/bfren/merlin/releases).

## [Unreleased]

## [1.0.0] - 2027-01-01

The first stable release of Merlin, a small web framework for .NET in the style of [Hono](https://hono.dev). This entry lists the changes since 1.0.0-rc.7, and the ones below it cover the betas and release candidates.

### Added

- `Hook.NoSniff()` sets `X-Content-Type-Options: nosniff`, so browsers don't guess a reply's type from its content. [Hooks and middleware](docs/hooks.md#adding-a-header-to-every-response) shows how to set it on static files too (#255).

### Changed

- The package has a new icon, a falcon's head, and the README has a banner to match (#237).
- Merlin now uses Wrap [3.0.0](https://github.com/bfren/wrap/releases/tag/v3.0.0) (#243, #251).
- When a handler returns the failure from `R.Parse` or `R.ParseEnum`, the reply is a 400 with the message as its `detail`, where it was a 500: [Results and failures](docs/wrap.md#parsing-text) says when to change that (#245).
- Repeated slashes in a request's path become one before middleware runs, so middleware and `req.Path` see `/posts` for `//posts` (#253).
- `Url` returns a failure for a value of `.` or `..`, or a catch-all value with one as a segment, because a browser would open another page (#253).
- The options in `req.JsonOptions` are read-only from the start, so a handler can't change them for the whole app: changing one always throws, where it worked until the options were first used (#261).

### Fixed

- Middleware that refuses a path, such as `/private`, can't be passed by adding a slash, as in `//private`: routes and static files under it were served (#253).
- A form with fields nested too deep for the JSON options is a 400, where it was a 500 (#253).
- A form with many nested fields, for a type that holds itself, no longer takes seconds to read (#253).

## [1.0.0-rc.7] - 2026-12-30

### Changed

- Merlin now uses Wrap [3.0.0-rc.7](https://github.com/bfren/wrap/releases/tag/v3.0.0-rc.7) (#233).

## [1.0.0-rc.6] - 2026-12-24

### Changed

- Merlin now uses Wrap [3.0.0-rc.6](https://github.com/bfren/wrap/releases/tag/v3.0.0-rc.6) (#221).
- A failure's message is either numbered or named. In a named one, a number in braces is kept as text in the `detail` of an error reply, so `{Code} must match [0-9]{4}` needs no escaping (#221).

### Fixed

- A placeholder with an alignment, such as `{Total,8}`, is filled and padded in the `detail` of an error reply, where it was left in the text and the next placeholder took its value (#221).

## [1.0.0-rc.5] - 2026-12-23

### Changed

- Merlin now uses Wrap [3.0.0-rc.5](https://github.com/bfren/wrap/releases/tag/v3.0.0-rc.5) (#214).
- The `detail` of an error reply is the text of the failure's own `ToString()`, so a format such as `{Price:0.00}` is used, and a `null` value leaves its placeholder in the text (#214).
- Anything that can be looped over is written in brackets in the `detail`, including a raw form value such as `form["tag"]` passed beside another value: pass a `string` to write it as plain text (#214).
- A placeholder with an alignment, such as `{Total,8}`, or a name such as `{first-name}`, is not filled in the `detail`, because Wrap doesn't support them. The next placeholder takes the value (#214).
- If a value throws when it is formatted, the `detail` is the failure's message with no placeholders filled, where only that value's placeholder used to be left (#214).

### Fixed

- A list in a failure's message is written as its items, such as `[1, 2]`, in the `detail` of an error reply, where it was the name of the list's type (#214).

## [1.0.0-rc.4] - 2026-12-22

### Added

- The build warns (`MERLIN004`) when what `app.StartAsync()` returns is not kept, as in `await app.StartAsync();`, because then nothing can stop the app: [Testing](docs/testing.md#testing-the-whole-app) says more (#199).

### Changed

- ASP.NET Core's log of each request is off by default, which saves about 1.6 KB of memory per request. This also turns off passing trace IDs between services, and the path and IDs in log scopes: [Running](docs/running.md#logging-every-request) says how to turn them back on (#203).
- Merlin now uses Wrap [3.0.0-rc.4](https://github.com/bfren/wrap/releases/tag/v3.0.0-rc.4) (#167).
- The project link on NuGet goes to [the documentation](docs/README.md) instead of the wiki, which has no pages (#211).

## [1.0.0-rc.3] - 2026-12-20

### Added

- A skill for coding agents, such as Claude Code, so that they write Merlin apps the way the docs do: [Agent skill](README.md#agent-skill) says how to install it. The full skill is in the NuGet package, so it matches the version of Merlin that an app uses (#84, #196).
- `app.StartAsync()` starts an app and returns once it is listening, with its address, so a test can send it requests: [Testing](docs/testing.md#testing-the-whole-app) shows how. Before 1.0.0-rc.1 this was the name of `RunAsync`, so if you are moving from a beta, change `await app.StartAsync()` in `Program.cs` to `await app.RunAsync()`, or the app will stop as soon as it starts (#195).
- The app's routes are logged at debug level when it starts, in the `Merlin.Routes` category: [Routing](docs/routing.md#listing-your-routes) says how to see them (#195).

## [1.0.0-rc.2] - 2026-12-20

### Added

- `req.Form()` returns every field of a form as it was sent, with any uploaded files, so an app can [show a refused form again](docs/requests.md#showing-a-form-again) or [read an upload](docs/requests.md#uploaded-files) (#184).
- `Hook.Csrf()` refuses a request from another site that could change something, with a 403. It is opt-in, and your pages and forms need no token: [Hooks](docs/hooks.md#requests-from-other-sites) says how it works (#185).
- `H.Attr` writes an attribute in a template only when it applies, such as `selected` or `hx-get`: [HTML templates](docs/templates.md#attributes-that-are-only-there-sometimes) shows how (#186).

### Changed

- **Breaking:** `req.Form<T>()` refuses a type with no JSON properties, such as a dictionary, a list or a type with its own converter, with a 500. A dictionary used to be empty whatever was sent: use `req.Form()` to read fields whose names you don't know (#188).
- A reply that sets a cookie keeps the cookies that middleware has set, where it used to replace them (#185).

### Fixed

- A multipart form that is cut short or badly formed is a 400, not a 500 (#187).

## [1.0.0-rc.1] - 2026-12-20

### Added

- Documentation for people who use Merlin: a quickstart in the [README](README.md#quickstart), and [a page for each area](docs/README.md), from a first app to deploying one (#163, #176).

### Changed

- **Breaking:** `App.StartAsync()` is now `App.RunAsync()`, because it waits until the app stops, which is what ASP.NET Core's `RunAsync` does (#168).
- **Breaking:** the `Merlin.Extensions` namespace is gone: remove its `using`. The methods that read a request, such as `req.Route<T>`, are now in `Merlin`, and the standard hooks, such as `Hook.Timer()`, are in `Merlin.Domain` (#175).
- **Breaking:** the `Merlin.Plume.Extensions` namespace is gone: remove its `using`. `Reply.Html` is now a member of `Reply` (#168).
- **Breaking:** `App.Register` returns the `App`, so that calls chain, not the `IServiceCollection`. To add other services, use `app.Builder.Services` (#168).
- **Breaking:** `contentType` and `downloadName` in `Reply.File` are now `Maybe<string>`, not `string?`. Calls that pass a string, or leave them out, don't change (#168).
- **Breaking:** only `Reply.Problem` can create a `ProblemReply`, so its checks always run and the reply always has the problem's status. `ProblemReply` can't be deconstructed, and `with` can't change its `Content` or `Additional` (#168).
- **Breaking:** the handler parameter of `Get`, `Post` and the other route methods is called `handler`, not `h`. Only calls that name the argument change (#168).
- Merlin now uses Wrap [3.0.0-rc.3](https://github.com/bfren/wrap/releases/tag/v3.0.0-rc.3). A list in a failure's message is written as its items, such as `[1, 2]`, and `{0}` stays in the text when its value is `null`, so the `detail` of an error reply can change (#167).

### Removed

- **Breaking:** these are now internal: `Router.Match`, `RouteMatch` and its cases, `RequestHandler`, `Template`, `Segment` and its cases, `ParamType.Create`, `Method.Matches` and `Method.StandardOrWrap`. To add a parameter type, use `app.Router.Types.Add` (#168).

## [1.0.0-beta.26121901] - 2026-12-19

### Added

- A handler that doesn't match its route template is now a build error: reading a route value as the wrong type (`MERLIN001`), reading one the route doesn't have (`MERLIN002`), or using `Route<T>` for an optional one (`MERLIN003`). These used to show only when a request arrived, and an app that has one no longer builds: [Routing](docs/routing.md#routes-are-checked-when-the-app-builds) says what is checked (#156).
- `{~@ if link is Some url ~}` in a template tests a `Maybe<T>` and names its value, without giving the type. `is not Some url` and `is Some` without a name work too (#141).
- `App.Version` gives the version of Merlin an app runs on, without the commit (#142).
- `Reply.NoContent()` replies with a 204, with no body and no `Content-Type` header (#151).

### Changed

- **Breaking:** `RouteValuesDictionary` is now a class, not a record, so `with` doesn't compile on it. Adding a name twice always throws `ArgumentException`, where an equal value used to be ignored (#48).
- Route values keep the order they were added in, so `Url` writes values that don't fill a parameter to the query string in that order. It used to vary between runs (#48).
- Merlin allocates less for each request: 88 B, not 136 B, for a plain text reply, 88 B less for each route value, and nothing for a 404 (#48).

## [1.0.0-beta.26121701] - 2026-12-17

### Changed

- **Breaking:** HTML templates are now part of the `Merlin` package, and there is no separate `Merlin.Plume` package. Remove any reference to `Merlin.Plume`, which was only published to GitHub Packages, or the app will have the same types twice. The `Merlin.Plume` and `Merlin.Plume.Extensions` namespaces are the same, so no code changes. The source generator and the build targets that find an app's `.plume` files now come with `Merlin` (#136).

[Unreleased]: https://github.com/bfren/merlin/compare/v1.0.0...HEAD
[1.0.0]: https://github.com/bfren/merlin/compare/v1.0.0-rc.7...v1.0.0
[1.0.0-rc.7]: https://github.com/bfren/merlin/compare/v1.0.0-rc.6...v1.0.0-rc.7
[1.0.0-rc.6]: https://github.com/bfren/merlin/compare/v1.0.0-rc.5...v1.0.0-rc.6
[1.0.0-rc.5]: https://github.com/bfren/merlin/compare/v1.0.0-rc.4...v1.0.0-rc.5
[1.0.0-rc.4]: https://github.com/bfren/merlin/compare/v1.0.0-rc.3...v1.0.0-rc.4
[1.0.0-rc.3]: https://github.com/bfren/merlin/compare/v1.0.0-rc.2...v1.0.0-rc.3
[1.0.0-rc.2]: https://github.com/bfren/merlin/compare/v1.0.0-rc.1...v1.0.0-rc.2
[1.0.0-rc.1]: https://github.com/bfren/merlin/compare/v1.0.0-beta.26121901...v1.0.0-rc.1
[1.0.0-beta.26121901]: https://github.com/bfren/merlin/compare/v1.0.0-beta.26121701...v1.0.0-beta.26121901
[1.0.0-beta.26121701]: https://github.com/bfren/merlin/compare/v1.0.0-beta.26121601...v1.0.0-beta.26121701
