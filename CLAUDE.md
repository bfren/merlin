# Merlin

Merlin is a small, AOT-safe, Hono-like web framework for .NET, built on Ben's Wrap library. A handler is a function from a request to `Task<Result<Reply>>`; Kestrel handles HTTP underneath, and Merlin owns routing, binding, replies and failure handling.

The design overview and the decisions settled so far (with the tests that pin them) are in `docs/design/`, the design docs: an overview in `README.md`, then one file per topic (hosting, replies, routing, binders, dependencies, testing). They leave signatures and step-by-step behaviour to the code, its XML docs and the tests. Before making a design suggestion, read the topic file for the area you are working in, not the whole folder. Where it differs from the code, the code is current. Open questions are GitHub issues labelled `decision`, and planned work is an issue too.

**Each fact is in one place.** Don't repeat in the design docs what an issue, a PR, git or the code already holds.

- **The issue holds the question and its answer:** the question, options, sketches and discussion, then a closing comment "Decided: X, because Y". The PR that records it says `Closes #N`.
- **The PR holds the evidence for the change:** what changed, the tests that pin it, and any measurements.
- **The topic's design doc holds the current outcome:** one Decisions entry per decision (outcome, a sentence or two of why, the tests, the issue link), and at most a one-line `Open: #N` or `Planned: #N` pointer for each topic's open issues. When a question is settled, delete its pointer; never tick it off or add an audit or history line as well. Rewrite a changed decision in place, naming what it replaces.

Decisions settled before 2026-12-04 have no issue, so their Decisions entries keep their full reasoning.

## Shared rules

The shared bfren .NET rules come from the `dotnet` plugin in [bfren/dotnet](https://github.com/bfren/dotnet), turned on in `.claude/settings.json`. This file adds only what is specific to Merlin.

## How we work

- **Ben writes the production code and settles the API. Claude writes the tests.** Don't change code in `src/` unless Ben asks; if a test exposes a bug, report it with the failing test rather than fixing the code.
- Ben prefers verifying claims empirically: build and run the tests rather than reasoning about whether code works.
- Ben prefers functional, composable code over OOP patterns.

## Stack

- .NET 11 (`net11.0`), C# 15: `closed` record hierarchies, collection expression arguments (`[with(StringComparer.Ordinal)]`) and C# unions are all in use.
- Wrap 3.0.0-beta.1 (`Result<T>`, `Maybe<T>`, `Failure`, `R.Fail`, `R.TryAsync`, async LINQ via `Wrap.Linq`). `result is Failure f` works via union pattern matching.
- Tests: xUnit v3, NSubstitute, Rnd (`Rnd.Str`, `Rnd.Int`, ...), Microsoft.Testing.Platform runner (see `global.json`). Central package management in `Directory.Packages.props`.
- `GenerateDocumentationFile` is on for every build in `src`, so every build reports missing docs: every public and internal member needs XML docs.
- Failures come from Wrap's `[Failure("…")]` source generator: `Type` args are passed through as `Type`s, the context is the generated method's name, and the kind is `Unspecified` unless the attribute sets `Kind`.

## Layout

- `src/Merlin/Domain/`: generally useful types. `Method` and `Status` (Wrap `Monad`s over the method string and status code, with named values like `Method.Get` and `Status.NotFound`; not `HttpMethod`, which would clash with `System.Net.Http` from implicit usings), `Handler`, and `RouteValuesDictionary` (immutable, case-insensitive names; start from `Empty`).
- `src/Merlin/App.cs`: builds a slim `WebApplication`, locks the router, matches each request and runs its handler.
- `src/Merlin/Routes/`: `Router` (one trie per HTTP method, keyed in `tries`), with a subfolder (and namespace) per role:
  - `Building/`: `RouteBuilder` (fluent `Map(...).Get(...).Post(...)`) and `GroupBuilder` (routes under a shared prefix, from `Router.Group`; groups nest).
  - `Matching/`: `RouteMatch` (`Matched`, `MethodNotAllowed`, `NotFound`; a `closed` hierarchy).
  - `Templates/`: `Template` + `Segment` (`Literal`, `Param`, `CatchAll`; a `closed` hierarchy), `ParamType`/`ParamTypes` (typed params via `IParsable<T>`).
  - `Trie/` (internal): `Node` (a point in a trie, with `NodeParam` and `NodeCatchAll` children), `NodeRoute`.
- `src/Merlin/Replies/`: `Reply` (status, headers, `WriteAsync`), `TextReply`, `JsonReply<T>`. Static helpers on `Reply` all return `Result<Reply>` for consistency.
- `src/Merlin/Extensions/`: partial static extension classes, one method (or a binder and its `OrNone` form) per file in a folder, e.g. `ReqExtensions/ReqExtensions.Route.cs`.
- `src/Merlin/Req.cs`: what a handler sees (method, path, query, user, typed route values, JSON options, cancellation). The `HttpContext` is private; `Req.HttpRequest.cs` holds the internal members binders read.
- `apps/AppBasic`: a sample app showing the fluent API.
- `tests/Tests.Merlin`: unit tests.

## Settled decisions

- Route templates: `/posts/{id:int}` (typed), `/posts/{slug}` (untyped = `string`), `/files/{path:*}` (catch-all, last segment only), `/posts/{id:int?}` (optional, typed, last segment only). An optional param is added as two routes (`/posts` and `/posts/{id:int}`), so a handler factory or hook on it is called twice at `Lock`: intended, not a bug (#51, #41). `*` is a reserved param type name.
- Matching: literal, then typed params by priority (lower first), then `string`, then catch-all, with backtracking. Registration order never matters, except to break a tie between sibling params whose types have the same priority: the param added first is tried first (`NodeParam.Order`). A value that doesn't parse means no match (404), not a 400. Literals and route value names are case-insensitive; methods are case-sensitive (RFC 9110), so `get` is not `GET`. `Match` does not decode (Kestrel already has, except `%2F`). A catch-all needs at least one segment.
- URLs (route params, query values, `Url`) use the invariant culture, with ISO dates and times; `F.DisplayCulture` is only for text shown to people, such as a 4xx `detail` (#85). Number param types parse with `ParamType.Create`, so each type's own `TryParse` defaults decide what matches: `decimal` and `double` accept `,` without checking group sizes (`1,5` is 15), and `double` accepts exponents, NaN and infinity. This is intended, not a bug (#50).
- Registration errors (bad template, duplicate route or name, sibling param conflict, `Map` after start) throw at startup.
- Not found and method not allowed are replies from the router, not Failures. Failures are logged (`ILogger.Log(Failure)`) and become error replies.
- Handlers: one argument (`Req`); cancellation is `req.Cancellation`. `RouteBuilder` has sync overloads (`Func<Req, Result<Reply>>`) wrapped in `Task.FromResult`.
- URL generation (`Router.Url`, `req.Url`): a value only has to parse as its param type, not equal it, so `"42"` fills `{id:int}`; a `/` in a single-segment value is a Failure, because `Match` would hand the handler `%2F`. Each value is formatted by its param type's formatter, so dates and times are ISO and round-trip (#85); a `{x:datetime}` param refuses a `DateTime`. A query value has no param type, so it round-trips only when read as the type it was written as: a `DateTime` read with `Query<DateTimeOffset>` gets the server's offset, and a `DateTimeOffset` read with `Query<DateTime>` gets server local time. Intended, not a bug (#39, #85).
- File and redirect replies (#40): `Reply.File(root, path)` compares the resolved path with the root case-sensitively (so on macOS or Windows a path that comes back into the root in another case is a 404) and doesn't resolve symbolic links; a `StreamReply` that is never written leaves its stream open; `Reply.Redirect` refuses a tab and any other character outside printable ASCII. All intended and documented in the XML docs, not bugs.
- `OrNone` binders (#98): every one returns `Result<Maybe<T>>`, so a value that is there but doesn't parse is a failure, not `None` (`?page=abc` too). An empty query or header value is missing, for every type (`?q=` is `None`, and `Query<string>` fails), as a cookie's `name=` is.
- `QueryAll<T>` (#45) returns every valid value, or an empty list if there aren't any: empty values and values that don't parse are skipped, not failures (`?id=1&id=abc` is `[1]`), unlike `Query<T>`. Intended, not a bug.
- Claim binders (#98): they read `req.User`, an identity that isn't authenticated is still read, and a repeated claim uses its first value. A missing claim is `Unauthenticated` (401) for `Claim<T>` when the user isn't authenticated and `Unexpected` (500) when they are; `ClaimOrNone<T>` gives `None` either way. All intended, not bugs.
- Header and cookie binders (#44): a repeated header is joined with `, ` (RFC 9110), so a repeated numeric header fails; cookies follow ASP.NET's parser, so names ignore case (RFC 6265 says they don't) and `name=` is missing. All intended, not bugs.
- Middleware (#107): an exception thrown by middleware added with `App.Use` is ASP.NET Core's to handle (an empty 500, not logged by Merlin); endpoints mapped on the builder (e.g. by casting it to `WebApplication`) never run; a `StartAsync` that fails part way can't be retried; services an `add` registered before it threw stay registered. All intended, not bugs.
- The request's user (#104): a hook passes a user on with `next(req with { User = … })`, so only inner hooks and the handler see it: an outer hook keeps the user it was given, even after `next` returns, and `HttpContext.User` is never changed. `Req` has no `HttpRequest` member, because `HttpRequest.HttpContext` would lead back to the context and its stale user; binders read the narrow internal members in `Req.HttpRequest.cs`. All intended, not bugs.

## Current state

Done: templates and parsing, typed param types, registration into the tries, matching (`Router.Match`: recursive walk with backtracking, HEAD falls back to GET, sorted `Allow` methods), fluent mapping, route groups and a base path, replies (including the `Error`, `NotFound` and `MethodNotAllowed` problem replies: `FailureKind` maps to a status, `title` is the standard reason phrase), `Reply.Html`, file and stream replies (`Reply.File`, a file only from under a root), redirects (`Reply.Redirect`, an `EmptyReply` with a `Location` header), optional route params (read with `req.RouteOrNone<T>()`), route, query, header, cookie, claim, JSON and form binders (`req.Json<T>()` peeks the body pipe, so chunked requests work; `req.Form<T>()` turns the form into a `JsonObject` shaped by `T`'s JSON metadata, with dotted names for nested objects, and deserialises it with `App.Json`), handler factories (resolved once at `Lock`, singletons only), hooks around handlers (`Use` on the router, a group or a route, composed once at `Lock`; a route without hooks keeps its handler), ASP.NET middleware before Merlin (`App.Use`, applied at `StartAsync`), the request's user (`req.User`, from `HttpContext.User` or set by a hook with `with`), URL generation from route names (`Router.Url` and `req.Url`), and the adapter in `App` (writes replies with `App.Json`, HEAD without a body, Failures logged and replaced with an error reply, requests whose client has gone not logged and given no reply, a `Cancelled` Failure on a live request a 500), and server GC by default for apps (`buildTransitive/Merlin.targets`; `<MerlinGcDefaults>false</MerlinGcDefaults>` turns it off).
Not started: the open `enhancement` issues (an app's own error mapping, source generators, and more). Open questions are the open `decision` issues.

## Test conventions

Follow the style of Ben's Wrap tests:

- One file per method under test: `tests/Tests.Merlin/<Folder>/<Type>/<Method>_Tests.cs`. When one grows large, make the class `partial` and move each nested scenario class to `<Method>_Tests.<Scenario>.cs`, keeping shared helpers in `<Method>_Tests.cs` (e.g. `Router/Match_Tests.Literals.cs`).
- Namespace `Merlin.<Folder>.<Type>_Tests`; class `<Method>_Tests`; nested classes group scenarios; method names describe the behaviour (`Literal_Beats_Param`).
- `// Arrange`, `// Act`, `// Assert` comments; `Rnd` for arbitrary values; `Substitute.For<Handler>()` for distinct handlers.
- Prefer testing through the public API. Internals are visible to `Tests.Merlin` when needed.

Tests for unwritten code are written first: they build and fail until the code is written. Record a decision that comes up while writing tests under that topic's "Decisions" in its topic file in `docs/design/`, naming the tests that pin it; open a `decision` issue for one that is still open.
