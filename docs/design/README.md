# Merlin: design

Merlin's design and the decisions settled while building and testing it, one file per topic. Each topic has a short overview of its design, then its **Decisions** (settled, with dates and the tests that pin them). Read the file for the topic you're working on.

The docs keep only what the code can't say: the design and the reasons for decisions. Signatures and step-by-step behaviour are in the source, whose XML docs and tests are the reference. Designs not yet built, with their sketches, are in their issues. Open questions and planned work are GitHub issues, and each topic points to its own. How the docs are kept (each fact in one place) is in `CLAUDE.md`.

- [Hosting](hosting.md): `App`, the Kestrel adapter, failures and logging, static files
- [Replies](replies.md)
- [Routing](routing.md): templates, the tries, matching, groups and the base path
- [Req and binders](binders.md)
- [Dependencies](dependencies.md): handler dependencies, endpoint classes and registration
- [Testing](testing.md)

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

Planned: middleware or hooks around handlers, for auth and timing (#41).


## Culture

**All parsing and formatting uses Wrap's `F.DefaultCulture`** (settled 2026-11-28): en-GB unless an app changes it, never `CultureInfo.InvariantCulture` or the server's current culture. This covers route param types (including `datetime`), query values, and the args filled into a 4xx `detail`. Tests: `Reply/Error_Tests.Body.Client_Error_Detail_Formats_Args_With_Default_Culture`, `Router/Match_Tests.Types.DateOnly.Ignores_Current_Culture`, `Templates/ParamType/Create_Tests.TryParse_Uses_Default_Culture`, `ReqExtensions/Query_Tests.Valid.Uses_Default_Culture`. Each sets the current culture to en-US (via `TestCulture.SetCurrent`) and uses a value only en-GB can read, such as `25/11/2026`, or `25-11-2026` in a route segment.

