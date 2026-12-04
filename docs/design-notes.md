# Merlin — design

Nov 23, 2026 · @Ben Green

One document for Merlin's design, the decisions settled while building and testing it, and the questions still open. Each topic has a short overview of its design, then its **Decisions** (settled, with dates and the tests that pin them) and any open questions.

The doc keeps only what the code can't say: the design, the reasons for decisions, and what is still open. Signatures and step-by-step behaviour are in the source, whose XML docs and tests are the reference; where the doc points to a file, read it there. Code sketches are kept only for designs not yet built.

**Decisions are a log that is only added to.** A changed decision gets a new dated entry that names the one it replaces; old entries are not rewritten.

Merged on 2026-11-28 from `design-notes.md`, `decisions.md` (decisions from writing the tests) and `audit-plan.md` (the 2026-11-28 audit, now complete; see "Audit (2026-11-28)" at the end).

## Goals and principles

Merlin is a small, Hono-like web framework for .NET where a handler is a function from a request to a `Result<Reply>`. It owns routing, binding, replies and failure handling; Kestrel owns HTTP.

- **Result-native.** Handlers, binders and reply writes all return Wrap's `Result<T>`, so a request composes as one `from … select` chain.
- **Functional.** Immutable records for `Req`, `Reply` and templates; binders are extension methods; no hidden state in handlers.
- **AOT-safe, no reflection.** Route and query values parse through static abstract parse methods; JSON and forms go through source-generated type information. `IsAotCompatible` is on in the library, `PublishAot` in apps.
- **Kestrel underneath, isolated.** `HttpContext` appears in one adapter; everything else talks to `Req` and `Reply`, so the engine stays swappable.
- **Own the interesting parts.** Routing and binding are written by hand, for learning; the security-critical HTTP layer is not.
- **Fail at startup, not at runtime.** Bad templates and duplicate routes throw during registration; runtime problems are `Failure`s.

## Architecture overview

A request passes through one adapter, which matches a route, builds a `Req`, runs the handler and writes the `Reply`. `HttpContext` never reaches handler code: the request's HTTP context is internal, and handlers use `Req` and the binders.

&#91;embedded content: request flow · Kestrel to reply\]

Not-found and method-not-allowed are ordinary replies from the router; only a `Failure` anywhere in the handler or write chain goes to logging and the error reply.

## Hosting: App and the Kestrel adapter

`App` builds a slim `WebApplication`, owns the router and the app's one set of JSON options, and runs one adapter that turns an `HttpContext` into a `Req`, runs the matched handler and writes the `Reply`. Handler factories are resolved after the service provider is built and before Kestrel starts, and no route can be added after that. An app passes its own source-generated JSON contexts when it creates the `App`; they list types only, and Merlin's own context is added to them. See `App.cs` and `App.Adapter.cs`, and `apps/AppBasic` for a whole app.

**Project setup**

- Library (`Merlin.csproj`): plain `Microsoft.NET.Sdk`, `<FrameworkReference Include="Microsoft.AspNetCore.App" />`, `<IsAotCompatible>true</IsAotCompatible>`. No `Microsoft.AspNetCore.*` NuGet packages: those are frozen at 2.x.
- Apps: `<PublishAot>true</PublishAot>`; publish early, because AOT warnings only show in the publish build.
- Docker: framework-dependent deploys need the `aspnet` runtime image; AOT builds need neither.

### Decisions

- **A cancelled request is not an error** (2026-11-26). A write to a cancelled token returns a Failure at level Error holding a `TaskCanceledException` (checked on 2026-11-26), so a client that disconnects would otherwise be logged as an error. The adapter stops if the reply is a `Cancelled` Failure or `ctx.RequestAborted.IsCancellationRequested` is set: nothing is logged as an error and no error reply is written. This covers a cancelled write and a handler whose work is cancelled. Tests: `App/StartAsync_Tests.Cancellation` (`Cancelled_Kind_Is_Not_Logged_As_Error_And_Writes_No_Reply`, `Aborted_Request_Is_Not_Logged_As_Error`).
- **The adapter catches anything thrown while handling a request** (2026-12-03, [issue #5](https://github.com/bfren/merlin/issues/5); replaces "handlers don't throw, so the adapter doesn't catch", 2026-11-28). Handlers still shouldn't throw: under Wrap's contract anything that returns a `Result<T>` has already turned its exceptions into Failures. But a handler or a param parser can throw anyway (a bug, or a type that fails to load, as Wrap's `F` did under `InvariantGlobalization`), and Kestrel then sent an empty 500 with no `Server: Merlin` and outside Merlin's logging. Now `App.Adapter` catches both, separately: `GetRoute` turns an exception thrown while matching into `MatchError` ("An exception occurred while matching the route."), and `GetReply` turns one thrown by the handler into `HandlerError` ("An exception occurred while handling the request."), so the log says which failed. Building the `Req` is also inside `GetReply`'s `try`, but only the handler can throw there, so `HandlerError` is the right name for anything it catches (decided 2026-12-03 in #32, after a review suggested moving `new Req(...)` out). Either way the Failure is logged with its exception and replaced with an error reply, like any other. A thrown `OperationCanceledException` on an aborted request is still a cancelled request, not logged as an error. A parser that throws does not count as a non-match, so a sibling `{slug}` is not tried and a broken parser can't quietly send requests to another route. Tests: `App/StartAsync_Tests.Throwing_Handler` (sync, async before its first `await`, and async after), `App/StartAsync_Tests.Throwing_Parser`, `Cancellation.Aborted_Request_With_Thrown_Cancellation_Is_Not_Logged_As_Error`. Without the catches, every test fails except `Reply_Does_Not_Include_Exception_Message` and `Throwing_Parser.Is_Not_Treated_As_No_Match`, because Kestrel already sends a 500. Those two guard against a fix that leaks the exception message or treats the throw as a non-match. `Logs_The_Exception` also checks the failure's message, so it fails if a parser exception is logged as a handler one, or the other way round.
- **Tests reach the adapter through the public API, with no change to `App`.** `App_Tests.TestHost` runs a real `App` on Kestrel at `127.0.0.1:0`. Before `StartAsync` it adds a hosted service (reads the bound address once the app has started, and keeps `IHostApplicationLifetime` to stop it), an `IStartupFilter` (counts the body bytes the adapter writes, and reports each request when the adapter returns or throws) and a logger provider. No new packages. `TestHost.StartAsync` takes an optional `Action<IServiceCollection>`, run before `map`, so tests can register services. Tests: `App/StartAsync_Tests`.

## Replies

A reply is an immutable record holding a status and headers. The base record sets them and each reply type only writes its body, straight to the response's body pipe, so nothing is buffered into a `byte[]`. Status and headers change with `with`, and headers are set (not appended) onto the response, so nothing duplicates. "Result" always means Wrap's type; Merlin's type is `Reply`, in `Merlin.Replies`.

Merlin has text, HTML and JSON replies. An HTML reply writes its content as given, so the content must already be encoded. Every static helper returns a Result, so each is a step in a Result chain. 404, 405 and error replies are RFC 9457 problems whose title is the standard reason phrase; a 405 also lists the allowed methods in `Allow` and in its detail. HEAD has no reply of its own: the adapter writes the headers and leaves out the body. See `Replies/Reply.cs`, `Replies/Reply.Helpers.cs` and the other files in `Replies/`.
**Still to add**

- An empty-body reply for 204.
- Later: `FileReply`, `RedirectReply`.

### Decisions

- **`Allow` joins the methods with a comma and a space, in the order given** (`GET, HEAD, PUT`; 2026-11-26). `Router.Match` sorts the methods it returns, so the header is the same on every request; the tries are a `Dictionary`, whose order isn't guaranteed. Tests: `Reply/MethodNotAllowed_Tests`; `App/StartAsync_Tests.Unmatched.Method_Not_Allowed_Writes_405_Problem_With_Allow_Header` checks the order end to end (the `Match_Tests` compare `Allowed` after sorting).
- **404, 405 and error replies are RFC 9457 problems** (`application/problem+json`), each with its status in `status`. Tests: `Reply/NotFound_Tests`, `MethodNotAllowed_Tests`, `Error_Tests`; `App/StartAsync_Tests.Unmatched`, `Failures`.
- **`Problem` fixes its own JSON format, and `MerlinJson` is part of `App.Json`** (2026-11-26). Each member has `[JsonPropertyName]` (`title`, `status`, `type`, `detail`, `instance`), and the optional ones have `[JsonIgnore(Condition = WhenWritingNull)]`, so the format is the same whatever options are used (checked under Web defaults, no naming policy and snake_case). `MerlinJson` has no options of its own and is added to `App.Json`'s resolver (`Combine([.. json, MerlinJson.Default])`). `Reply.Problem` takes its status from `Problem.Status`, sets the problem content type and keeps the default headers; unset members are left out. Tests: `Reply/Problem_Tests`, `App/Json_Tests`.
- **`Reply.Error` takes its status from the failure's `FailureKind`** (Wrap 2.0.0-beta.5). `Invalid` 400, `Unauthenticated` 401, `Forbidden` 403, `NotFound` 404, `Conflict` 409, `Cancelled` 499 (2026-11-27), `Unavailable` 503, `Timeout` 504; `Unexpected`, `Unspecified` and any custom kind 500. A Failure created from an exception gets its kind from it (`Timeout` for a `TimeoutException`, `Cancelled` for any other `OperationCanceledException`, `Unexpected` otherwise). `Cancelled` writes no reply (see "A cancelled request is not an error" in Hosting), so 499 is only seen when `Reply.Error` is called directly. It has no `detail` although it is a 4xx: nobody is there to read it, and its message may be an exception's. Tests: `Reply/Error_Tests.Status` (`Maps_Kind_To_Status`, `Defaults_To_500`, `Custom_Kind_Is_500`, `Uses_Kind_Chosen_From_Exception`, `Writes_Status`).
- **A 4xx error reply's `detail` is the failure's message with its args filled in; a 5xx has no `detail`** (2026-11-26). 4xx kinds (`Invalid`, `Unauthenticated`, `Forbidden`, `NotFound`, `Conflict`) carry messages written for the client, such as "Form field views is not valid.". A 5xx's message (including an exception's) may hold internal details, so it is left out. Wrap's messages are logging templates with named placeholders filled from `Args` in order (`"Value {Name} is not {Number}."`), so `string.Format` can't render them. The failure's context is never written. Tests: `Reply/Error_Tests.Body` (`Client_Error_Writes_Message_As_Detail`, `Client_Error_Detail_Fills_Named_Placeholders_From_Args_In_Order`, `Server_Error_Leaves_Out_Detail`, `Cancelled_Leaves_Out_Detail`, `Custom_Kind_Leaves_Out_Detail`, `Exception_Failure_Leaves_Out_Exception_Message`, `Does_Not_Write_Context`); `App/StartAsync_Tests.Failures` (`Client_Error_Reply_Includes_Failure_Message_As_Detail`, `Server_Error_Reply_Does_Not_Include_Failure_Message`).
- **Replies get the JSON options when they are written, not when they are created** (2026-11-26). `App.Json` is not static (each `App` has its own resolvers), so the adapter passes it in: `reply.WriteAsync(ctx.Response, Json, ctx.RequestAborted)`, which passes it on to `WriteBodyAsync`. `JsonReply<T>` holds only the value, and a reply stays a plain value that can be built anywhere. Every reply takes the options and the others ignore them (an unused parameter on an override is normal). If a second need appears (e.g. a `FileReply` wanting a file provider), replace the parameter with a small record such as `WriteContext(JsonSerializerOptions Json, ...)`. Tests: `Reply/*/WriteBodyAsync_Tests`, `JsonReply/WriteBodyAsync_Tests.Uses_The_Options_Passed_In`.
- **`WriteAsync` returns a Failure for anything that throws, `SetHeaders` included, and shares one task when the body finishes synchronously** (2026-11-30, issue #4). It is not `async`. When `WriteBodyAsync` has already finished, it returns the static `Written` task, so a request with a small body allocates nothing here. Only a body still being written gets an async state machine. Before this change `SetHeaders` ran outside `R.TryAsync` and its exceptions escaped the adapter; now the adapter logs them and writes an error reply. Tests: `Reply/WriteAsync_Tests.Paths` (`Body_Completed_Synchronously_Returns_Shared_Task`, `Body_Completed_Later_Returns_True`, `Body_Failed_Later_Returns_Failure`, `Body_Failed_Synchronously_Returns_Failure`, `WriteBodyAsync_Throws_Before_Returning_Task_Returns_Failure`, `SetHeaders_Throws_Returns_Failure`).
- **Default headers are shared only for Merlin's own content types** (2026-11-30, issue #4). `Reply` builds them once for `text/plain`, `text/html` and `application/json` (a `FrozenDictionary`), and builds them per reply for any other content type. A cache keyed by any content type would grow without limit for a subclass whose content type changes per reply, such as a multipart boundary. A new reply type with a fixed content type should add it to the set. Tests: `Reply/Headers_Tests` (`Known_Content_Type_Shares_Headers`, `Other_Content_Type_Has_Default_Headers`, `Other_Content_Type_Is_Not_Cached`).
- **A reply writes its body through `response.BodyWriter`, and `WriteBodyAsync` is given the `HttpResponse`** (2026-11-30, issue #4; Ben chose `HttpResponse` over a bare `PipeWriter`). Text and HTML are encoded straight into the pipe with `Reply.WriteTextAsync`, so no `byte[]` is made, and then flushed; JSON uses `JsonSerializer.SerializeAsync(PipeWriter, …)`. A flush that finishes at once returns `Task.CompletedTask`, so the shared `Written` path still allocates nothing. Passing the whole response leaves room for `FileReply` (`SendFileAsync`) and `RedirectReply`, at the cost that a reply could change headers after `SetHeaders`: don't. HEAD still writes no body (the adapter swaps `Body` for `Stream.Null`, and `BodyWriter` follows it), and a failed write or flush is still a Failure. Saved 40 B on `/plaintext` and 56 B on `/json` and a 404, measured with `Benchmark.Allocations`. Tests: `Reply/WriteAsync_Tests.Body.Writes_Through_Body_Writer` (a response whose `Body` stream throws), `Reply/WriteAsync_Tests.Paths`, `App/StartAsync_Tests.Head`.

### Open questions

- [ ] **Extra problem members.** Anything beyond `title`, `status`, `type`, `detail` and `instance` (e.g. a trace id)?
- [x] **`title` is untested.** Tested 2026-12-03: `Error_Tests.Body.Writes_Reason_Phrase_As_Title` (every kind, including 499 `Client Closed Request`), `NotFound_Tests.Writes_Reason_Phrase_As_Title` and `MethodNotAllowed_Tests.Writes_Reason_Phrase_As_Title`.

## Failures and logging

Expected outcomes are replies; a `Failure` means something went wrong. Every Failure is logged, and if the response hasn't started, it becomes an error reply.

- **Not found / method not allowed** are produced by the router as replies (404 / 405 with `Allow`), never Failures.
- **Status from kind:** an error reply takes its status from the failure's kind, and a 4xx problem's detail is the failure's message (see Replies). Context and exceptions go to the log, never to the client. Apps could later supply their own mapping from a Failure to a reply.
- **Cancellation is not an error**, and **anything thrown while handling a request becomes a Failure** (see Hosting).
- **`result is Failure f`** works: Wrap v2 hooks into C# union pattern matching through `HasValue` / `Value` / `TryGetValue`.

**Logging extension.** It goes on the logger, not the Failure, so it works as a method group in a Result chain. The Failure's level, exception, message template, args and context all reach the log. Wrap's log levels are bit flags and Microsoft's are sequential, so they are mapped, never cast. It is internal to Merlin for now; later it moves to a small `Wrap.Extensions.Logging` package, so Wrap itself stays free of the `Microsoft.Extensions.Logging` dependency. See `Extensions/LoggerExtensions/`.

## Routing

Routes are registered fluently: map a template, then add a handler for each method, and chain the next template (see `apps/AppBasic`). Each template is parsed once into segments and stored in one trie per HTTP method, and matching walks the method's trie one path segment at a time. See `Routing/Router.cs` and the other files in `Routing/`.

**Templates.** Every parameter has the same shape, `{name}` or `{name:type}`: the name comes first, and what follows the colon says what it matches. An untyped parameter is a `string`. A catch-all is the special type `*` (`{path:*}`), allowed only as the last segment, and it captures the rest of the path as a string. A template is literals, parameters and at most one catch-all (see `Routing/Template.cs` and `Routing/Segment.cs`).

**Typed parameters.** Each parameter's type is resolved when the route is registered, to a parser built from the type's static span-parsing method, so a segment is parsed in place, without a substring, and without reflection (generic calls are resolved at compile time, so this is AOT-safe). Values are parsed once, while matching, and stored typed. `string` can be parsed the same way, so untyped parameters need no special case. Merlin has a set of built-in types, each with a priority, and an app can register its own the same way; lower priorities are tried first. The name `*` is reserved: it marks a catch-all. See `Routing/ParamType.cs` and `Routing/ParamTypes.cs`.
**Trie and nodes.** A trie is a tree where each step down is one path segment; shared prefixes are stored once. One root per method means the walk only ever sees routes for that method.

&#91;embedded content: GET trie for /posts, /posts/{id}, /posts/{id}/comments, /about\]

Matching `/posts/42/comments` takes the literal `posts`, finds no literal `42` so takes the param child (capturing `id`), then the literal `comments`.

**Matching.** At each node the walk tries the literal child, then each parameter child in priority order (a parameter matches only if its value parses, and the parsed value is what is captured), then the catch-all, and backtracks when a branch dead-ends. When no route matches, the router looks for the path in the other methods' tries, so it can answer 405 with the methods that are allowed rather than 404. HEAD falls back to GET. The rules and their reasons are in the Decisions below; see `Routing/Router.Match.cs` and `Routing/RouteMatch.cs`.

**Rules**

- Precedence is structural: literal, then typed parameters by priority, then `string`, then catch-all. Registration order matters only to break a tie between sibling params whose types have the same priority (see Decisions).
- A value that doesn't parse means the route doesn't match: `/posts/abc` against `{id:int}` is a 404, not a 400. A path that doesn't parse isn't a resource.
- Parameters of different types can be siblings at one node (`{id:int}` beside `{slug}`); the same type with different names at one node is a conflict.
- Registration errors throw at startup: unbalanced braces, an unknown type, duplicate param names, a catch-all that isn't last, a duplicate method on a template, a sibling conflict, a reused route name, or a route added after the router is locked.
- Literal matching is case-insensitive; captured values are parsed with `F.DefaultCulture` (see Culture).
- Route names are kept with their parsed template for URL generation later (`/posts/42` from the name `post` and `id` 42).

### Decisions

- **Trailing slashes are ignored** (2026-11-26). `/posts/` matches `/posts`, as templates already treat them as the same route. Tests: `Match_Tests.Literals.Ignores_Trailing_Slash`, `Add_Tests.Duplicates`.
- **Empty path parts are dropped** (2026-11-26), so `//posts` matches `/posts`. Tests: `Match_Tests.Literals.Ignores_Empty_Segments`.
- **Request paths are not trimmed** (2026-11-28). Kestrel has already decoded `%20`, so a space is part of the value: `/hello/ben%20` gives `ben `, `/files/notes%20/a.txt` keeps `notes /a.txt`, and `/posts/%20` does not match `/posts`. Templates are still trimmed. Tests: `Match_Tests.Whitespace`.
- **`Match` does not decode** (2026-11-26). Kestrel's `Request.Path` is already decoded except `%2F` (checked against Kestrel), so `Match` matches the path as given. Decoding again would decode twice (`100%2525` would become `100%`). `%2F` stays encoded in every value, so it never splits a segment, and a catch-all can't be turned into `../../secret` by `..%2F..%2Fsecret`, which would get past Kestrel's own `..` handling. Tests: `Match_Tests.Params.Does_Not_Decode_Value`, `Encoded_Slash_Does_Not_Split_Segment`, `Catch_All.Keeps_Encoded_Slash`.
- **The path is walked as spans** (2026-11-30, issue #4). `Router.Walk` reads each segment of the path in place, looks literals up with `Node.Literals.GetAlternateLookup<ReadOnlySpan<char>>()` (still `OrdinalIgnoreCase`), and parses typed params from the span (`ISpanParsable<T>`, which Ben chose over `IParsable<T>` so no substring is made just to try a parser; `TryParseValue` takes a `ReadOnlySpan<char>` and moved to `Merlin.Domain`). Only a captured value becomes a string. A catch-all value is the rest of the path with empty segments dropped (`/files/a//b/` gives `a/b`); the usual path with none is one substring. Behaviour is otherwise unchanged. `Router.Match` went from 144 to 32 B on `/plaintext` and from 336 to 184 B on `/posts/42`. Tests: all of `Match_Tests`, plus `Catch_All.Drops_Empty_Segments_From_Value`, `Catch_All.Empty_Segments_Are_Not_A_Segment`, `Whitespace.Catch_All_Keeps_Leading_And_Trailing_Spaces`, `ParamType/Create_Tests.TryParse_Parses_The_Span`.
- **A typed param follows its parser's rules about whitespace** (2026-11-30). Request paths are not trimmed, but `int.TryParse` and the other number types allow leading and trailing spaces, so `/posts/%2042%20` matches `{id:int}` with `42`, while `{slug}` would keep ` 42 `. Ben chose to keep this rather than reject spaces around a typed value. Tests: `Match_Tests.Whitespace.Typed_Param_Parses_As_Its_Type_Does`.
- **Route value names are case-insensitive** (2026-11-26). The values dictionary uses `StringComparer.OrdinalIgnoreCase`; templates already reject names that differ only in case. Tests: `Match_Tests.Params.Values_Are_Found_By_Name_Ignoring_Case`.
- **Methods are case-sensitive** (2026-11-27). RFC 9110 §9.1 says the method token is case-sensitive, so `get` is a different, unmapped method, not GET. Methods are `Merlin.Domain.Method`, compared ordinally; it isn't called `HttpMethod` because `System.Net.Http.HttpMethod` comes in with the SDK's implicit usings, which would make the name ambiguous in apps and tests. A path mapped for GET answers `get` with 405 and `Allow: GET, HEAD`. This replaces an earlier rule that methods were case-insensitive. Tests: `Match_Tests.Methods.Method_Is_Case_Sensitive`, `Add_Tests.Duplicates.Method_Is_Case_Sensitive`.
- **Ties in param priority go to the param added first** (2026-11-26). `NodeParam` carries an `Order`, and `Router.Add` sorts by priority, then by order. This is the one case where registration order matters. Tests: `Match_Tests.Precedence.Equal_Priority_Tie_Goes_To_Param_Added_First`.
- **HEAD** (2026-11-26). A route with GET answers HEAD automatically, by running the GET handler (the adapter then leaves out the body). An explicit HEAD mapping wins over the fallback, so a route can answer HEAD without doing the GET work (`RouteBuilder.Head`). A route without GET or HEAD gives 405 for HEAD, and an explicit HEAD alone does not make GET allowed. `Allow` lists HEAD once whenever GET or HEAD is mapped. Tests: `Match_Tests.Methods` (`Head_*`, `Explicit_Head_Beats_Get_Fallback`, `Returns_MethodNotAllowed_With_Allowed_Methods`, `Allowed_Methods_*`); `RouteBuilder/Head_Tests`.
- **A catch-all needs at least one segment** (2026-11-26). `/files/{path:*}` does not match `/files`, and a root catch-all `/{path:*}` does not match `/`, so a site that wants both maps `/` itself. Tests: `Match_Tests.Catch_All` (`Requires_At_Least_One_Segment`, `Root_Catch_All_Does_Not_Match_Root`, `Root_Catch_All_Matches_Any_Other_Path`, `Root_Route_Can_Sit_Beside_Root_Catch_All`).
- **Absence is `Maybe<T>`, not null** (2026-11-29). A route name is a `Maybe<string>`: `None` means the route has no name, and only a `Some` name is registered and checked for duplicates. `Node.Route` and `Node.CatchAll` are `Maybe` too. `default(Maybe<T>)` is `None` and a null `string` converts to `None` (checked against Wrap 2.0.0-rc.2), so `Maybe<string> name = default` is a safe optional parameter. Tests: `Router/Map_Tests.Names` (`Duplicate_Name_Throws`, `Unnamed_Routes_Do_Not_Conflict`), `RouteBuilder/Map_Tests`.
- **Overlapping param types are allowed** (2026-12-04). Siblings whose types accept the same value (`42` parses as `int`, `long` and `string`) are not rejected: priority decides, and registration order breaks a tie. So with `int` (10) and `long` (20) siblings, the `long` route only sees values too big for `int`. Tests: `Match_Tests.Precedence` (`Typed_Param_Beats_String_Param`, `Equal_Priority_Tie_Goes_To_Param_Added_First`, `Int_Beats_Long_And_Long_Gets_Values_Too_Big_For_Int`).
- **Backtracking is linear in the routes, not exponential in the path** (2026-12-04, [issue #56](https://github.com/bfren/merlin/issues/56)). Each trie node is reached by one path only, always at the same segment, so one walk tries each param node at most once. The worst case is a path whose every segment parses as every sibling type, which visits the whole trie before giving up. Siblings are limited to one per param type, so the fan-out at a node is at most the number of types that accept the segment: of the built-ins, `int`, `long` and `string` all accept `1`, and `dateonly`, `datetime` and `string` all accept `2026-12-04`. A miss walks the method's trie once: when `Match` looks for the allowed methods for a 405, it skips the methods it has already tried (`Method.Matches`: the method itself, and GET for a HEAD request, which has already fallen back to GET). Before, it walked that trie a second time. Measured before the skip with a scratch console app (Release, unlocked router, so every path is a miss). With `int`, `long` and `string` siblings at every level, a miss cost 1.3 µs at depth 1 (3 routes), 12 µs at depth 3 (27 routes) and 166 µs at depth 5 (243 routes). With all eight built-ins at every level it cost 17 µs at depth 3 (512 routes) and 184 µs at depth 5 (32,768 routes), because only three of the eight accept `1`. A realistic table of 20 routes cost 0.8 µs. That is about 200-300 ns for each param node visited, counting both walks. With the skip, a miss took about half as long: 72 µs instead of 166, 90 µs instead of 184, and 0.4 µs instead of 0.8 for the realistic table. Only a route table built to overlap at every level gets slow, and the cost stays bounded by its size. Tests: `Match_Tests.Backtracking` (`Last_Branch_Match_Tries_Each_Param_Node_Once`, `Not_Found_Walks_Trie_Once`, `Head_Not_Found_Walks_Get_Trie_Once`), `Domain/Method/Matches_Tests`, which count parser calls.

### Open questions

- [x] **Overlapping param types.** Decided 2026-12-04: allowed, with priority winning (see Decisions).
- [ ] **Default param types.** Is `int`, `long`, `guid`, `bool`, `dateonly`, `timeonly`, `datetime`, `string` the right built-in set? Add `decimal`, `double`?
- [ ] **Optional parameters.** Support `{id:int?}`, or require two `Map` calls?
- [ ] **Route name scope.** Names unique per router, or per template plus method?
- [ ] **Registration errors.** Throw (current choice), or collect them and fail `StartAsync` with a list?
- [x] **A param parser that throws.** Decided 2026-12-03: the adapter catches it, with anything a handler throws, and it becomes a Failure (see Hosting's Decisions). Found 2026-11-29: a `ParamType` parser that throws escapes `Router.Match`, outside the handler, and Kestrel logs it and sends an empty 500 without `Server: Merlin`. It happened with Wrap 2.0.0-rc.2 under `InvariantGlobalization`, where `F`'s static constructor threw on first use (fixed in Wrap); a custom `ISpanParsable<T>` whose `TryParse` throws would do the same. Does "handlers don't throw, so the adapter doesn't catch" cover parsers too, or should a throwing parser count as no match? Needs further thought (2026-11-29): [issue #5](https://github.com/bfren/merlin/issues/5).
- [ ] **Compile-time typed handlers.** Handler and template agree only at runtime. A typed `Map`, e.g. `.Get<int>((req, id) => …)`, would let the compiler check it, at the cost of more API. Stage 2 of handler dependencies (attribute routes) would also answer this.
- [x] **Lower-case methods through Kestrel.** Checked 2026-12-04 ([issue #55](https://github.com/bfren/merlin/issues/55)): Kestrel passes `get` through unchanged, so it reaches the router as a method that isn't `GET` and a GET-only route answers 405 with `Allow: GET, HEAD`. Case-sensitive methods hold end to end. Tests: `StartAsync_Tests.Methods.Lower_Case_Method_Reaches_Router_Unchanged` (a raw request, so `HttpClient` can't change the case).
- [x] **Worst-case backtracking.** Checked 2026-12-04: linear in the routes, not exponential (see Decisions).

## Req and binders

A request (`Req`) is plain immutable data: what a handler is allowed to see. That is its method, path and query, the route values (already parsed and typed by the router), a logger, the app's JSON options and the request's cancellation. Its HTTP context is internal, so handlers reach it only through binders (tests reach it through `InternalsVisibleTo`). Binders are extension methods that each return a Result (or a Maybe when absence is normal), so a handler composes as one chain with Wrap's async LINQ. See `Req.cs`, `Extensions/ReqExtensions/` and `apps/AppBasic`.

**Route values** are already typed, so the binder only checks the type. A failure here means the handler and its template disagree (asking for `long` when the template says `int`): a programming error, not bad input. **Query values** are still strings, so they parse through the type's static parse method (static abstract, no reflection), and bad input is a client error.

**JSON bodies** have one path: the type is looked up in the app's JSON options, so the JSON binder, the form binder and the JSON reply all read and write a type the same way. There is no public overload that takes type information: information taken straight from an app's context carries that context's plain defaults, not the app's options. Looking a type up is AOT-safe because it only searches registered resolvers; a missing registration is an `Unexpected` Failure (a logged 500) at runtime. Bad input is `Invalid` (400).

- The binder peeks the body pipe to tell an empty body from a full one, so a chunked request (no `Content-Length`) works, then deserialises from the same pipe.
- Any other exception goes to Wrap's default exception handler, so a cancelled read becomes a `Cancelled` Failure.

**Forms** are turned into a `JsonObject` shaped by the type's own JSON metadata, then deserialised with the same type information. Naming policy, `[JsonPropertyName]`, init-only properties and constructors all behave as for JSON, and a field that is left out keeps the property's default. Dotted names (`address.street`) build nested objects. See `ReqExtensions.Form.cs`; a source-generated alternative is in "Form binding with a source generator" below.

- A collection becomes an array of strings (one per repeated key); anything else is a JSON string, so numbers are read as strings through the app's options and a value can never add JSON of its own.
- A JSON path names the failed field, so a failure says which form field was not valid.

Later binders follow the same pattern: headers, cookies and claims.

### Decisions: JSON options (2026-11-26)

Checked on 2026-11-26: when a source-generated context is used as the resolver for other options (as `App.Json` does), those options apply and the context's own `[JsonSourceGenerationOptions]` are ignored. A camelCase, ignore-nulls context wrote `{"firstName":"Ben"}` through its own type info, but `{"FirstName":"Ben","Age":null}` through App-style options. So two routes to the same type could read and write it differently.

- **`App.Json` holds the only options.** camelCase names, case-insensitive reads and numbers read from strings (the same as `JsonSerializerDefaults.Web`). Nulls are written; add `DefaultIgnoreCondition = WhenWritingNull` to leave them out. App contexts and `MerlinJson` only list types, with no `[JsonSourceGenerationOptions]`. Tests: `App/Json_Tests.Options`.
- **One path: all JSON goes through `App.Json`.** Type information is registered once, at startup, by the contexts passed to `new App(args, AppJson.Default)`. Binders and replies look types up there instead of taking a `JsonTypeInfo<T>`. An unregistered type can only be found when the body is read or written (handlers are plain functions, so Merlin can't know their types at startup): "Type {Type} is not registered for JSON." (`Unexpected`). The `info` overloads are private (2026-11-28). Tests: `Json_Tests` and `Form_Tests` use a real `App.Json` (`Helpers.AppJson`); `Json_Tests.Options`, `Json_Tests.Failures.Unregistered_Type_Is_Unexpected`.

### Decisions: binders (2026-11-26, unless dated)

- **Binder failures have a `FailureKind`.** Bad client input is `Invalid` (400): a query value that is missing or doesn't parse, the wrong content type, an empty body, invalid JSON, or a form field that can't be converted. `Invalid` is used for the wrong content type too, rather than 415, because Wrap has no kind for it and custom kinds map to 500. A `Route<T>` failure means the handler and its template disagree, which is a programming error, so it is `Unexpected` (500; set in code 2026-11-28); so is an unregistered type. Tests: `Route_Tests`, `Query_Tests`, `Json_Tests`, `Form_Tests` (`*_Has_Kind_*`).
- **Failure messages.** Route: "Route value {Name} is not a {Type}.". Query: "Query value {Name} is missing or not a valid {Type}.". JSON: "Request body is not JSON.", "Request body is empty." (also for a body of `null`, and for an empty body with no `Content-Length`), "Request body is not valid JSON at {Path}." and "Type {Type} is not registered for JSON.". Form: "Request body is not a form." and "Form field {Name} is not valid.", where the name comes from the JSON path (`$.views` gives `views`). Tests: `Route_Tests`, `Query_Tests`, `Json_Tests`, `Form_Tests`.
- **A repeated query key uses the first value**, as ASP.NET's own binding does: `?page=1&page=2` gives 1, and `?tag=a&tag=b` gives `"a"` for `Query<string>`. A `QueryAll<T>` returning every value can come later. Tests: `Query_Tests.Valid.Repeated_Key_Uses_First_Value`, `QueryOrNone_Tests.Repeated_Key_Uses_First_Value`.
- **A form field that is left out keeps the property's default**, as in JSON: `null` for an array unless the type sets one (e.g. `= []`), `false` for a checkbox. Tests: `Form_Tests.Arrays.Absent_Is_Default`, `Checkboxes.Absent_Is_False`.
- **Checkboxes:** `on`, `true` and `1` are true; `off`, `false` and `0` are false; case is ignored. Anything else is an `Invalid` failure rather than false. Tests: `Form_Tests.Checkboxes`.
- **Numbers in forms come from `App.Json`**, which reads numbers from strings (part of the one-path decision). Tests: `Form_Tests.Numbers`.
- **Form field names follow `App.Json`**, so they ignore case (`Title=x` binds `title`). Tests: `Form_Tests.Strings.Ignores_Field_Name_Case`, `Uses_JsonPropertyName`.
- **Dotted form names bind nested objects** (2026-11-28). `address.street` and `address.geo.lat` bind onto nested objects at any depth, each part matched like a top-level name (JSON name, case ignored when `App.Json` ignores it). Repeated keys still give simple arrays, also when nested (`address.lines=a&address.lines=b`). A nested object with no fields stays at its default (`null`). Unknown nested fields and dots on a plain field (`name.first`) are ignored, like unknown fields. A failure names the full dotted field (`address.geo.lat`), and a plain value for an object field (`address=x`) is an `Invalid` field. Lists of objects (`items[0].name`) are not supported yet. Tests: `Form_Tests.Nested`.
- **Cancellation while reading a body becomes a `Cancelled` Failure**, so the adapter's cancellation rule applies (no error log, no reply). Tests: `Json_Tests.Failures.Cancelled_Read_Has_Kind_Cancelled`, `Form_Tests.Content_Types.Cancelled_Read_Has_Kind_Cancelled`.

## Culture

**All parsing and formatting uses Wrap's `F.DefaultCulture`** (settled 2026-11-28): en-GB unless an app changes it, never `CultureInfo.InvariantCulture` or the server's current culture. This covers route param types (including `datetime`), query values, and the args filled into a 4xx `detail`. Tests: `Reply/Error_Tests.Body.Client_Error_Detail_Formats_Args_With_Default_Culture`, `Router/Match_Tests.Types.DateOnly.Uses_Default_Culture`, `ParamType/Create_Tests.TryParse_Uses_Default_Culture`, `ReqExtensions/Query_Tests.Valid.Uses_Default_Culture`. Each sets the current culture to en-US (via `TestCulture.SetCurrent`) and uses a value only en-GB can read, such as `25/11/2026`, or `25-11-2026` in a route segment.

## Handler dependencies (stage 1 decided; stage 2 later)

Handlers that need several services shouldn't be littered with `sp.GetRequiredService<T>()` calls at route registration. Approach, in two stages:

### Stage 1: endpoint classes (decided 2026-11-29; done)

Related handlers live in a class whose constructor takes its dependencies. The class is a singleton, resolved once when the router is locked, and the selected method becomes the route's handler.

See `apps/AppBasic` for an endpoint class mapped to a route, and `Routing/RouteBuilder.Get.cs` (and the other methods) for the overloads.

#### Decisions (2026-11-29)

- **Endpoint classes are singletons, resolved at `Lock`, not per request** (option 2 of the two considered). This reuses the handler factory design in "Dependencies" below: no resolver per route, no request scope, nothing new in the adapter. A missing registration, or a scoped or transient one, fails `StartAsync`, so `StartAsync` needs no separate check for endpoint registrations. Per-request needs follow the same rule as factories: inject a singleton that creates them (`DbDataSource`, `IDbContextFactory<T>`, `Func<T>`). Option 1 (resolve from `RequestServices` on every request) was dropped: it would bring back the scoped lifetimes the factories rule out, move registration errors to the first request, and cost a scope and a resolve on every request.
- **Two generic overloads per method on `RouteBuilder`**, one sync and one async (2026-11-30; async only until then): `Get<T>(Func<T, Handler> select)` and `Get<T>(Func<T, HandlerAsync> select)`, both `where T : notnull`. The type argument is explicit, so they don't clash with the `Handler` and `HandlerAsync` overloads. A method group picks the overload by its return type: `e => e.Get` is sync when `Get` returns `Result<Reply>` and async when it returns `Task<Result<Reply>>`. The selector is not called at `Map`, only at `Lock`.
- **Endpoint classes need no new API to register.** `app.Register<T>()` or `Builder.Services.AddSingleton<T>()` will do.
- **`RouteBuilder` is split into partial files**: `RouteBuilder.cs` (the class, `On` and `Map`) and one file per method (`RouteBuilder.Get.cs`, `RouteBuilder.Post.cs`, and so on).

Tests: `RouteBuilder/*_Tests` (`Adds_Endpoint_Handler_For_*`, `Endpoint_Overload_Returns_Same_Builder`, `Does_Not_Call_Endpoint_Selector`, `Lock_Passes_Endpoint_From_Provider_To_Selector`, `Lock_Throws_When_Endpoint_Is_Not_Singleton`, and the sync versions: `Adds_Sync_Endpoint_Handler_For_*`, `Sync_Endpoint_Overload_Returns_Same_Builder`, `Does_Not_Call_Sync_Endpoint_Selector`, `Lock_Passes_Endpoint_From_Provider_To_Sync_Selector`, `Sync_Method_Group_Is_Matched_As_Sync_Handler`, `Async_Method_Group_Is_Matched_As_Async_Handler`), `App/StartAsync_Tests.Dependencies` (`Singleton_Endpoint_Class_Methods_Reach_Routes_Through_Generic_Overloads`, `Sync_Endpoint_Class_Method_Reaches_Route`, `Endpoint_Class_Is_Resolved_Once_Across_Routes_And_Requests`, `Unregistered_Endpoint_Class_Fails_StartAsync`, `Scoped_Endpoint_Class_Fails_StartAsync`). 
### Stage 2: attribute routes with a source generator (later)

Static methods marked with route attributes; a generator gathers them and emits ordinary calls to the fluent API.

```csharp
public static partial class PostRoutes
{
    [Get("/posts/{id:int}")]
    public static Task<Result<Reply>> GetPost(int id, IPostRepo posts, Req req) => ...;
}

// generated
public static Router MapPostRoutes(this Router router)
{
    router.Map("/posts/{id:int}")
        .Get(req =>
            from id in req.Route<int>("id")
            from reply in PostRoutes.GetPost(id, posts, req)      // posts resolved once at Lock, as in stage 1
            select reply);
    return router;
}
```

Parameter binding rules:

- A parameter whose name matches a template parameter binds to that route value; its type must match the template's type (`{id:int}` → `int`), checked at compile time.
- A `Req` parameter receives the request.
- Any other parameter is a singleton service, resolved once at `Lock`, as in stage 1.

Benefits:

- Generated code calls the same fluent API, so `Router` stays the single registry and hand-written routes still work beside generated ones.
- Templates are parsed and validated at compile time, and the generator reports mismatches as diagnostics.
- It answers the open question about compile-time typed handlers.

Costs:

- A separate generator project (netstandard2.0, incremental generator) and its tests.
- Routes are spread across files rather than kept in one route table.

### Open questions

- [x] Stage 1: resolve endpoint classes per request (scoped), or allow singletons for stateless ones? Singletons, resolved at `Lock` (decided 2026-11-29, see Stage 1).
- [ ] Stage 2: should the generator also bind query, JSON and form parameters (e.g. attributes like `[FromQuery]`), or only route values, `Req` and services?
- [ ] Stage 2: one generated `MapRoutes(Router)` per assembly, or one per class?

## Dependencies

Handlers get their dependencies by closure, resolved once at startup. `Req` has no service provider, so a handler's dependencies are visible in its signature and tests can pass fakes directly.

Handlers get their dependencies by closure, resolved once at startup. A request has no service provider, so a handler's dependencies are visible in its signature and tests can pass fakes directly.

A route takes a sync handler, an async handler, or a selector on an endpoint class for either. A selector is stored as an internal factory and called once when the router is locked, after the service provider is built and before Kestrel starts, so a missing service fails `StartAsync`, not the first request; after that only resolved handlers are matched. Factories can resolve registered singletons only. Per-request things such as a DB connection are injected as a singleton that creates them (`DbDataSource`, `IDbContextFactory<T>`, `Func<T>`) and opened inside the handler. See `Routing/Router.cs`, `Container.cs` and the files in `Domain/`.

### Decisions (2026-11-28, unless dated)

- **Handlers take one argument, `Req`** (2026-11-26). The separate `CancellationToken` parameter was dropped: cancellation is `req.Cancellation`.
- **Two public handler shapes; factories are internal** (2026-11-30, replacing three public shapes and "async factories only"). `Handler` is sync (`Req` → `Result<Reply>`) and `HandlerAsync` is async (→ `Task<Result<Reply>>`). The public `Get(HandlerFactory)` overloads (and the same for every method) are gone: endpoint classes (`Get<T>(e => e.Get)`) cover what they did, with the dependency visible in the type argument. `HandlerFactory` (`Container` → `RequestHandler`, so it returns either shape) is internal, and is how `Get<T>` defers resolving `T` until `Lock`; `Container` can be internal too. The trie stores the internal `MappedHandler` union of `Handler`, `HandlerAsync` and `HandlerFactory` (until 2026-12-03 this was the public `RequestHandler`, see below). Lambdas and method groups don't convert to a union (checked on 2026-11-28), so `RouteBuilder` has one private `On(Method, HandlerFactory)` overload to give `c => select(c.Get<T>())` a delegate type, rather than a private factory overload per method. `Router.Add` takes `MappedHandler`. Tests: `RouteBuilder/*_Tests` (the sync endpoint tests above); `Router/Lock_Tests` adds factories with `router.Add`.
- **Factories are stored in the nodes and resolved at `Lock`, and sync handlers stay sync** (2026-11-30; until then `Lock` wrapped each sync `Handler` in a completed task). Duplicate, conflict and catch-all errors still throw at `Map` time. `App.StartAsync` calls `Builder.Build()`, then `Router.Lock(app.Services, Builder.Services)`, then `Run`. `Lock` calls each factory once and keeps whichever handler it returns. `Matched` carries a `Handler` or a `HandlerAsync`, and the adapter calls a sync handler without a `Task` or an `await`, which saves the `Task.FromResult` (128 B) on every request to a sync route. `Match` only sees resolved handlers, so `Match_Tests` lock first. Tests: `Router/Lock_Tests.Factories`, `Lock_Tests.Resolved` (`Sync_Handler_Is_Matched_Unchanged`, `Sync_Handler_From_Factory_Is_Matched_Unchanged`, `Async_Handler_Is_Matched_Unchanged`), `App/StartAsync_Tests.Dependencies.Endpoint_Selector_Runs_Once_Across_Requests`.
- **`Matched.Handler` holds only resolved handlers** (2026-12-03, #28). `RequestHandler` is the public union of `Handler` and `HandlerAsync`, and the trie stores the internal `MappedHandler`, which can also be a `HandlerFactory`. `MappedHandler.Resolved` turns one into the other and gives `None` for a factory, so before `Lock` a factory route counts as no route (`NotFound`, and not one of the methods a `MethodNotAllowed` allows). The adapter's `switch` on the handler then covers both cases without a fallback, and its `InvalidHandler` and `MatchFailure` failures are gone. `HandlerFactory` returns a `RequestHandler`. Tests: `Lock_Tests.Resolved.*_Before_Lock` (including `Catch_All_Factory_Route_Is_Not_Matched_Before_Lock` and `Get_Factory_Route_Does_Not_Allow_Head_Before_Lock`), `Lock_Tests.Errors.*Returning_No_Handler_*`.
- **A factory that throws makes `Lock`, and so `StartAsync`, throw an `InvalidOperationException`** naming the method and template, with the original exception as `InnerException`. Tests: `Lock_Tests.Errors.Factory_Throwing_*`, `Catch_All_Factory_Throwing_Names_Route`, `StartAsync_Tests.Dependencies.Missing_Service_Fails_StartAsync`.
- **Locking twice throws** and does not call the factories again. Tests: `Lock_Tests.Errors.Locking_Twice_*`.
- **`App` turns on `ValidateScopes` and `ValidateOnBuild`** (`Builder.Host.UseDefaultServiceProvider`). A registration with a missing dependency fails `StartAsync`. Tests: `StartAsync_Tests.Dependencies.Scoped_Service_Fails_StartAsync`, `Registration_With_Missing_Dependency_Fails_StartAsync`.
- **Handler factories can only resolve singletons, through `Container`** (`Container` replaced `SingletonProvider` on 2026-11-29). `Lock` passes every factory one `Container`, which wraps the root provider and `Builder.Services`. It has a single method, `Get<T>()`, and does not implement `IServiceProvider`, so the root provider never reaches handler code. `Get<T>()` is an allow-list: it resolves a type only if the type's last registration is a singleton. It looks for the exact type first, then for a closed generic's open definition, so `ILogger<T>` resolves through `ILogger<>`. A scoped or transient registration throws, naming the type and lifetime. This catches transients too, which would otherwise resolve once and live for good, and registrations made by library `AddX()` methods. A type with no registration throws as "not registered", and that also closes the ways round the check: `IServiceProvider`, `IServiceScopeFactory` (a scope from it would hand out scoped services), `IKeyedServiceProvider` and `IServiceProviderIsService` are provided by the DI container itself and are never in `Builder.Services`. Before the allow-list, `IServiceScopeFactory` got through (found by a probe, 2026-11-29). Either way `StartAsync` fails with the route named. `IEnumerable<T>` is not supported, even for singletons, because it has no registration of its own. Keyed services are not supported either. Per-request things are injected as a singleton that creates them (`DbDataSource`, `IDbContextFactory<T>`, `Func<T>`). Tests: `Lock_Tests.Singletons` (`Other_Lifetime_Throws_Naming_Type_And_Lifetime`, `Last_Registration_Decides_Lifetime`, `Unregistered_Type_Throws_Naming_Type_Without_Asking_Provider`, `Container_Service_Throws_Not_Registered`, `Open_Generic_Singleton_Is_Resolved`, `Open_Generic_With_Other_Lifetime_Throws_Naming_Lifetime`, `Closed_Registration_Beats_Open_Generic`, `Collection_Of_Singletons_Throws_Not_Registered`), `Lock_Tests.Factories.Factory_Resolves_Services_From_Given_Provider`, `StartAsync_Tests.Dependencies` (`Transient_Service_Fails_StartAsync`, `Singleton_Registered_By_Extension_Method_Reaches_Endpoint_Selector`, `Scope_Factory_Fails_StartAsync`, `Service_Provider_Fails_StartAsync`, `Logger_Reaches_Endpoint_Selector`). With the old pass-through put back, 8 of these fail.

## Static files and later work

Static files come from Kestrel's middleware or from Caddy, not from Merlin. A hand-written file server has to get path traversal, MIME types, `ETag` / `304`, `Range` / `206` and `HEAD` right, and none of that is the learning goal.

- **In-app:** `app.UseStaticFiles()` before the router runs; unmatched requests fall through to Merlin.
- **Deployed:** let Caddy serve the files, so Merlin only sees dynamic requests.
- **Kestrel stays.** It handles HTTP parsing, TLS, HTTP/2 and 3, and the limits that stop slow-client and smuggling attacks. A hand-written HTTP engine could be a second adapter beside it someday, never a replacement on the internet.

**Later, in rough order**

- `router.Group("/api")` for prefixes.
- URL generation from route names.
- `FileReply` and `RedirectReply`.
- Middleware or hooks around handlers (auth, timing); the old `Lifecycle` stubs are deleted until this is designed.
- `Wrap.Extensions.Logging` as its own package.
- Form binding with a source generator (see below).

## Form binding with a source generator (under consideration)

`req.Form<T>()` works today by turning the form into a `JsonObject` and deserialising it (see "Req and binders"). It's correct and fast enough, but the mapping is runtime metadata walking that is hard to read or step through. A source generator could emit plain, typed mapping code for each form type instead.

**Why, and why not speed.** Timed on a 13-field form with two levels of nesting (Release, `Stopwatch`, 200,000 runs; 2026-11-28), per request including ASP.NET's own `ReadFormAsync`:

| | Mapping only | With `ReadFormAsync` |
| --- | --- | --- |
| `ReadFormAsync` alone | – | 4.0 µs |
| `JsonObject` (current) | 11.2 µs | 10.3 µs |
| `Utf8JsonWriter` | 5.7 µs | 9.4 µs |
| Hand-written (stands in for generated code) | 0.5 µs | 4.0 µs |

The current binder costs about 6 µs per form post over the minimum: about 0.6% of a core at 1,000 posts a second. So speed is not the reason. The reasons are readable, debuggable mapping and compile-time errors for types that can't be bound. (Both JSON versions also search the form's keys once per property, which grows with properties × fields; a dictionary of keys would fix that if a form ever got large.)

### What the generator can see

- **Yes:** every `JsonSerializerContext` in the app and its `[JsonSerializable(typeof(T))]` attributes; each type's properties, constructors and attributes such as `[JsonPropertyName]`; calls to `req.Form<T>()`.
- **No:** the output of the `System.Text.Json` generator (generators all run on the same source and can't see each other's output), and `App.Json`'s options, which only exist at runtime (contexts list types only, with no `[JsonSourceGenerationOptions]`; see "Decisions: JSON options" in Req and binders).

So names are worked out at runtime from the request's options, and the generated code needs no options of its own:

```csharp
// generated for OrderDto (sketch)
internal static Result<OrderDto> FromForm(IFormCollection form, string prefix, JsonSerializerOptions options) =>
    from name in FormField.Value<string>(form, prefix + FormField.Name(options, "Name"), options)
    from address in FormField.Object(form, prefix + FormField.Name(options, "Address") + ".", options, AddressDtoForm.FromForm)
    select new OrderDto(name, address);

// AddressDto.Postcode has [JsonPropertyName("post_code")], known at compile time:
//     from postcode in FormField.Value<string>(form, prefix + "post_code", options)

// runtime helpers in Merlin
// Name: options.PropertyNamingPolicy?.ConvertName(clrName) ?? clrName
// matching ignores case when options.PropertyNameCaseInsensitive is set
```

### Its own rules, not a copy of System.Text.Json

The generator would not try to bind exactly as `System.Text.Json` does; that is what would make it costly to keep up to date. It has a small, fixed set of rules, and anything outside them is a compile error, never a quiet difference at runtime:

- **Names:** as JSON. `[JsonPropertyName]` if set, otherwise the app's naming policy at runtime.
- **Values:** as the query string. `IParsable<T>` with `F.DefaultCulture` (form values are strings, like query values); `string` as it is; checkboxes and repeated keys as decided for the current binder.
- **Shapes:** a primary or single public constructor, or settable and init-only properties; nested types that are bindable themselves (dotted names); arrays of values.
- **Not supported (compile error):** custom `JsonConverter`s, polymorphism, extension data, lists of objects (`items[0].name`).

This changes the "one path" decision for forms: names would still match JSON, but values would parse like the query string rather than through JSON. That should be recorded under "Decisions: JSON options" if the generator goes ahead.

### Which types get binders

No new attribute is needed in either option.

1. **Every type registered in a JSON context.** Simplest to build. It also makes binders for types only ever used as replies; unused ones are trimmed. A registered type with an unsupported shape can't be a compile error (it may never be a form), so it just gets no binder and `req.Form<T>()` fails at runtime.
2. **Every `T` in a `req.Form<T>()` call (leaning).** The generator finds the calls and emits binders for exactly those types, so an unsupported shape is a compile error at the call. Microsoft's configuration binding generator works the same way with `Bind`/`Get<T>`. The generic `Form<T>()` has to reach the generated code, either through C# interceptors (as the configuration binder does; check their status in .NET 11 first) or through a generated table that `Form<T>()` looks up.

### Cost

Mostly once: a `netstandard2.0` incremental generator project packaged inside Merlin's NuGet package, snapshot tests of the generated code, and the `Form_Tests` (32 tests, 48 cases) run against generated binders as its specification. Upkeep is similar to Wrap's `[Failure]` generator: changes when a supported shape is added. Stage 2 of handler dependencies (attribute routes) would need a generator project too, so the two could share one.

### Open questions

- [ ] Option 1 or option 2 for choosing types? If option 2, interceptors or a generated table?
- [ ] Keep the `JsonObject` binder as a fallback for types without a generated binder, or replace it?
- [ ] Values parsed like the query string (`IParsable<T>`) rather than JSON: accept the change to the one-path decision?
- [ ] One generator project for forms and attribute routes (stage 2), or one each?

## HTML rendering (under consideration)

Merlin needs HTML rendering that is AOT-safe and strongly typed, without the size or full syntax of Razor. The features needed are: echo (with automatic encoding), if, each, partials and layouts.

**Constraint: templates must be compiled, not interpreted.** A runtime Handlebars-style engine resolves `{{user.name}}` by name at runtime. That needs reflection (which AOT trimming breaks) or hand-registered accessors, and typos only surface when a page renders. So every viable option compiles templates to C#.

### Options

| Option | Autocomplete in templates | Errors caught | Cost |
| --- | --- | --- | --- |
| 1. RazorSlices (Damian Edwards; NuGet `RazorSlices`, 0.12.x) | Full (existing Razor editor support) | Build time | The whole Razor syntax and compiler; still pre-1.0 |
| 2. C# templates with an HTML-encoding interpolated string handler | Full (it's just C#) | Build time | Templates live in `.cs` files |
| 3. Own Handlebars-style syntax, compiled by a source generator | None, unless a language server is written | Build time (via generator diagnostics and `#line` mapping) | Parser, incremental generator, error mapping; a language server for autocomplete would be a large project of its own |

1. **RazorSlices:** `.cshtml` files compiled to strongly typed slices; trimming and AOT compatible; partials and layouts supported; built on ASP.NET Core's `IResult`, so Merlin would need an adapter. You can't restrict it to a subset of Razor.
2. **C# string handler:** templates are plain functions. if → ternary or `switch`; each → a helper over LINQ; partials → functions returning `Html`; layouts → functions taking the page's `Html`. Fits Merlin's functional style; no dependencies.
3. **Own syntax:** `.html` templates with `{{#if}}`, `{{#each}}`, `{{> partial}}`, `{{model.Title}}`, compiled to the same code option 2 would be written as. The IDE gives no completion, go-to-definition or rename inside templates; renaming a model property breaks the build at the template instead of updating it.

### Leaning: option 2 first

It's small, typed, AOT-safe, and it's the code option 3 would generate, so nothing is wasted if separate template files are wanted later. A `Reply.Html(Html)` helper would fit the existing replies.

Sketch (not yet compiled):

```csharp
public readonly record struct Html(string Value)
{
    public static readonly Html Empty = new("");
    public static Html Each<T>(IEnumerable<T> items, Func<T, Html> render) =>
        new(string.Concat(items.Select(i => render(i).Value)));
}

[InterpolatedStringHandler]
public ref struct HtmlHandler(int literalLength, int formattedCount)
{
    private DefaultInterpolatedStringHandler inner = new(literalLength, formattedCount);

    public void AppendLiteral(string s) => inner.AppendLiteral(s);          // template text: trusted
    public void AppendFormatted(Html h) => inner.AppendLiteral(h.Value);    // already-safe HTML
    public void AppendFormatted<T>(T value) =>                              // everything else: encoded
        inner.AppendLiteral(HtmlEncoder.Default.Encode(value?.ToString() ?? ""));

    public Html ToHtml() => new(inner.ToStringAndClear());
}

public static class H
{
    public static Html Of(ref HtmlHandler html) => html.ToHtml();
}

// usage
static Html PostList(IEnumerable<Post> posts, User? user) => H.Of($"""
    <h1>Posts</h1>
    {(user is { } u ? H.Of($"<p>Hello, {u.Name}</p>") : Html.Empty)}
    <ul>
        {Html.Each(posts, p => H.Of($"<li><a href=\"/posts/{p.Id}\">{p.Title}</a></li>"))}
    </ul>
    """);
```

Notes:

- Use `$$"""` for templates containing literal braces (inline CSS or JS); the holes are then `{{value}}`.
- Encoding covers text and quoted attribute values, but not URL safety: `href="{userInput}"` still allows `javascript:` links, so user-supplied URLs need their own check or helper.
- Overload trap: passing a `List<Html>` directly to the handler binds to the generic `AppendFormatted<T>` and encodes the list's `ToString()`. That's why `Each` returns a single `Html` instead of the handler accepting collections.

### Open questions

- [ ] Option 2, or RazorSlices if separate template files with editor support matter more?
- [ ] Is option 3 worth it later, given it has no autocomplete without a language server?
- [ ] Render to a string, or stream to the response (e.g. via `IBufferWriter<byte>`) for large pages?
- [ ] Where do `Html`, `HtmlHandler` and `H` live: in Merlin, or in a separate package?

## Other open questions

Questions about one topic are listed in that topic's section (Replies, Routing, Handler dependencies, the form binding generator, HTML rendering). These are the rest.

- [x] **Kestrel's `Server` header.** Settled 2026-11-29: `App` sets `KestrelServerOptions.AddServerHeader = false`. Every reply Merlin writes (matched, 404, 405, Failure) carries only `Server: Merlin`. Kestrel's own rejections never reach Merlin (for example a 400 for a request with no `Host`, or a 405 with `Allow: CONNECT` for a bad request target), and they now send no `Server` header at all. Before the change they sent `Server: Kestrel`. Tests: `StartAsync_Tests.Headers` (`Kestrel_Rejection_Has_No_Server_Header` fails without the change).
- [x] **A real AOT-published run.** Checked 2026-11-29: AppBasic published for `osx-arm64` as a native binary (Mach-O, 8.1 MB, no managed DLLs). `/`, `/hello/Ben`, `/age/25-11-2026`, a 404 and a POST all answer correctly. Publish warnings: `IL2104` from Wrap.Common. A `CA1852` on the sample's `AppJson` was fixed by sealing it. With `TrimmerSingleWarn=false`, the IL2104 is a single `IL2090` in Wrap's `F.Format` (`PropertyCache<T>` calls `Type.GetProperty` without trimming annotations). Merlin never calls `F.Format` (it fills 4xx details with its own `Fill`), so this is a Wrap issue, not a Merlin one.
- [ ] **GC defaults for Merlin apps.** Found 2026-11-29 with `apps/Benchmark`: `Microsoft.NET.Sdk.Web` turns on the server GC, and DATAS (`GarbageCollectionAdaptationMode=1`) for AOT builds. A Merlin app on `Microsoft.NET.Sdk`, as AppBasic is, gets the workstation GC. Published AOT, it committed 256 MB under load for a 2 MB live heap (36 MB with both settings), and it ignores the `DOTNET_gcServer` environment variable, so this has to be set at build time. Should Merlin document both settings, or set them in a `buildTransitive` props file when the app hasn't?
- [x] **Allocations per request.** Closed 2026-11-30 ([issue #4](https://github.com/bfren/merlin/issues/4)). Measured 2026-11-29: Merlin added 1.6-2.1 KB per request on top of the 1.56 KB that ASP.NET Core hosting allocates, where ASP.NET Minimal APIs add 50-340 B. Eight changes cut Merlin's own allocations on `/plaintext` from 1,656 B to 120 B and on a 404 from 2,064 B to 136 B: Merlin is now 72-120 B above ASP.NET on a matched route and 104 B below it on a 404. Throughput is level with ASP.NET within noise. What is left (`new Req`, the reply, `Matched`, and a route value's own string or box) is part of the request model; smaller options, such as an array-backed `RouteValuesDictionary`, are listed in [performance-report.md](performance-report.md).

## Build order and test plan

Build from the inside out: pure pieces first, so each can be tested without a server. You write the code and settle each API; Claude writes the xUnit v3 tests against it.

| Step | You build | Tests cover |
| --- | --- | --- |
| 1 | Tidy-up: delete `HttpServer.cs` and the `Lifecycle` stubs; `App` builds and runs | Smoke test: app starts, responds |
| 2 | `Reply`, `TextReply`, `JsonReply<T>`, static helpers | Status, headers set once, body bytes, JSON shape, `with` doesn't share headers |
| 3 | `LoggerExtensions` + level mapping | Every Wrap level maps correctly; exception and args passed; disabled levels skipped |
| 4 | `ParamType` + `ParamTypes` | Each built-in type parses valid and rejects invalid input; default culture; custom `Add<T>`; duplicate names throw; unknown type throws |
| 5 | `Template.Parse` | Literals, typed and untyped params, catch-all; every invalid template throws |
| 6 | `Node` + `Router.Add` | Tries built per method; params sorted by priority; each duplicate/conflict case throws; `Lock` blocks `Map` |
| 7 | `Router.Match` | Literal beats param; typed beats `string`; failed parse falls through or 404s; backtracking; typed captures; no second decoding; empty and trailing segments; 404 vs 405 + `Allow`; `HEAD` falls back to `GET` |
| 8 | `Req` + route/query binders | Route type match and mismatch; query `IParsable` success/failure; `Maybe` for optional |
| 9 | JSON binder | Wrong content type, empty body, invalid JSON, unregistered type, success |
| 10 | Form binder | Strings, numbers from strings, checkbox on/absent, multi-select arrays, bad value |
| 11 | Adapter, with Failure mapping | Through `StartAsync` on Kestrel at a free loopback port (`App_Tests.TestHost`): replies written with `App.Json`; 404 / 405; `HEAD` without a body; Failure → logged + error reply by kind; nothing written after `HasStarted`; cancellation not logged as an error |
| 12 | End to end | Covered by step 11's tests, which run the whole pipeline on a real port |

**Testing approach**

- Steps 2 to 9 need no server: replies write to a `DefaultHttpContext` with a `MemoryStream` body; `Req` is built from a `DefaultHttpContext` too.
- Router tests are table-driven (`[Theory]` with `[InlineData]` rows of method, path, expected match), so new edge cases are one line each.
- Results are checked with Wrap.Testing (`AssertOk`, `AssertFailure` and friends; see "Decisions: testing").
- After each step, run `dotnet publish` on AppBasic so AOT warnings surface while the change is small.

### Decisions: testing

- **Wrap.Testing is used for assertions.** It is in `Directory.Packages.props` and `tests/Directory.Build.props`. Tests use `AssertOk`, `AssertTrue`, `AssertFailure`, `AssertSome` and `AssertNone`.
- **Logging tests use a fake `ILogger`, not NSubstitute.** `ILogger.Log<TState>` is called with an internal state type that is awkward to match with NSubstitute. The fake (`Log_Tests.TestLogger`) records each entry's level, exception, message, structured values and open scopes.
- **Tests use the real `App.Json`.** Reply tests (`Replies/Helpers.Json`) and binder tests (`ReqExtensions/Helpers.AppJson`) take the options from `new App([], …).Json`, so a change to `App.Json` is seen everywhere.
- **Culture tests set the current culture** with `TestCulture.SetCurrent(...)` and use values only `F.DefaultCulture` can read, so they fail if the code uses the invariant or current culture.
- **Adapter tests run a real app** on Kestrel (`App_Tests.TestHost`; see Hosting).

## Audit (2026-11-28)

A whole-repo audit of `src/Merlin` and `apps/AppBasic`, assuming a web server's load: many requests at once, against routes set up at startup that never change. All nine findings are closed; each outcome is recorded in its topic above.

| # | Finding | Outcome |
| --- | --- | --- |
| 1 | Every request got an empty 200: the adapter dropped the reply | Fixed: the adapter writes the reply, error replies and HEAD (Hosting) |
| 2 | Request paths were trimmed, which could change a value | Fixed: request paths are not trimmed (Routing) |
| 3 | The sample's POST route used an anonymous type, which a source-generated context can't hold | Fixed in AppBasic: a `Greeting` record in `AppJson` |
| 4 | A handler that throws skipped Merlin's error handling | Not a bug at the time: handlers don't throw. Changed 2026-12-03: the adapter catches (Hosting) |
| 5 | The `JsonTypeInfo` overloads went against the one-path decision | Fixed: the overloads are private (Req and binders) |
| 6 | `HtmlReply` wasn't used anywhere | Fixed: `Reply.Html(string)` added, with tests (Replies) |
| 7 | `Query` and `QueryOrNone` repeated the same parsing | Fixed: `Query` is written from `QueryOrNone` |
| 8 | An empty chunked body got the wrong message | Fixed: the JSON binder peeks the body pipe (Req and binders) |
| 9 | Handler factories could get around the singleton check | Fixed: `IServiceProvider` resolves to the `SingletonProvider` (Dependencies). Superseded on 2026-11-29: `Container` allows registered singletons only, which also closes `IServiceScopeFactory` |

**Not checked in the audit, and what happened since:**

- Whether the tests assert what their names say: checked on 2026-11-28. Five tests were tightened (culture, catch-all precedence, `App.Json` options) and a route failure kind was corrected (`Unexpected`).
- `docs/`: merged into this file on 2026-11-28.
- Kestrel's own `Server` header and a real AOT-published run: still open (see the open questions).
- Worst-case backtracking in `Walk`: checked on 2026-12-04. Linear in the routes (Routing).

