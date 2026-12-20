# Merlin: design

How Merlin fits together, one file per topic. Read the file for the topic you're working on.

The docs keep only what the code can't say. The reason for a piece of code is in a comment on the test that pins it, or beside the code. **Decisions** here are those with no code to put them beside: things left out or ruled out, and choices across the whole project. Signatures and step-by-step behaviour are in the source, whose XML docs and tests are the reference. Designs not yet built, with their sketches, are in their issues. Open questions and planned work are GitHub issues, and each topic points to its own.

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
- **Absence is `Maybe<T>`, not null.** `default(Maybe<T>)` is `None` and a null converts to `None`, so `Maybe<string> name = default` is a safe optional parameter.
- **AOT-safe: no reflection unless necessary, and even then only if it is AOT-safe.** Route and query values parse through static abstract parse methods; JSON and forms go through source-generated type information. `IsAotCompatible` is on in the library, `PublishAot` in apps.
- **Kestrel underneath, isolated.** `HttpContext` appears in one adapter; everything else talks to `Req` and `Reply`, so the engine stays swappable.
- **Own the interesting parts.** Routing and binding are written by hand, for learning; the security-critical HTTP layer is not.
- **Fail at startup, not at runtime.** Bad templates and duplicate routes throw during registration; runtime problems are `Failure`s.

## Architecture overview

A request passes through one adapter, which matches a route, builds a `Req`, runs the handler and writes the `Reply`. `HttpContext` never reaches handler code: the request's HTTP context is private to `Req`, and handlers use `Req` and the binders.

```mermaid
flowchart TD
  kestrel["Kestrel"] --> middleware["Middleware from App.Use"]
  middleware --> match["Adapter: Router.Match"]
  match -->|"matched"| handler["Build a Req, run the handler<br>(inside its route's hooks)"]
  match -->|"no match"| unmatched["404 or 405<br>(inside the router's hooks)"]
  handler -->|"Reply"| write["Reply.WriteAsync"]
  unmatched -->|"Reply"| write
  write -->|"written"| response["Response"]
  match -->|"exception"| log["Log the Failure"]
  handler -->|"Failure or exception"| log
  unmatched -->|"Failure or exception"| log
  write -->|"Failure"| log
  log --> replace{"Can the response still be replaced?"}
  replace -->|"yes"| error["Write Reply.Error"]
  error --> response
  replace -->|"no"| stop["Abort, or keep what the handler sent"]
```

If the client has gone, before or during the write, the request ends there: nothing is logged and no error reply is sent.

Not-found and method-not-allowed are ordinary replies from the router; only a `Failure` from matching, the handler, a hook or the write goes to logging and the error reply. Hooks (see [Routing](routing.md)) are composed into a matched route's handler at startup, so the adapter runs them as part of the handler; the router's hooks are also composed around its not-found and method-not-allowed replies.

## Culture

**URLs use the invariant culture, with ISO dates and times; `F.DisplayCulture` is only for text shown to people**, such as the values in a 4xx `detail` ([#85](https://github.com/bfren/merlin/issues/85)). Route params, query values and `Url` follow this, as forms and JSON bodies do. Clients write URLs this way whatever the user's locale (`<input type="number">` sends `1.5`), so following the app's culture was a hidden switch: an app set to de-DE read `price=1.5` as 15. What each type reads and writes is in the XML docs of `ParamTypes` and `Query<T>`.
