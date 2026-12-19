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
- **Absence is `Maybe<T>`, not null.** `default(Maybe<T>)` is `None` and a null converts to `None`, so `Maybe<string> name = default` is a safe optional parameter.
- **AOT-safe: no reflection unless necessary, and even then only if it is AOT-safe.** Route and query values parse through static abstract parse methods; JSON and forms go through source-generated type information. `IsAotCompatible` is on in the library, `PublishAot` in apps.
- **Kestrel underneath, isolated.** `HttpContext` appears in one adapter; everything else talks to `Req` and `Reply`, so the engine stays swappable.
- **Own the interesting parts.** Routing and binding are written by hand, for learning; the security-critical HTTP layer is not.
- **Fail at startup, not at runtime.** Bad templates and duplicate routes throw during registration; runtime problems are `Failure`s.

## Architecture overview

A request passes through one adapter, which matches a route, builds a `Req`, runs the handler and writes the `Reply`. `HttpContext` never reaches handler code: the request's HTTP context is internal, and handlers use `Req` and the binders.

&#91;embedded content: request flow · Kestrel to reply\]

Not-found and method-not-allowed are ordinary replies from the router; only a `Failure` anywhere in the handler or write chain goes to logging and the error reply. Hooks (see [Routing](routing.md)) are composed into a matched route's handler at startup, so the adapter runs them as part of the handler; the router's hooks are also composed around its not-found and method-not-allowed replies.


## Culture

**URLs use the invariant culture, with ISO dates and times; `F.DisplayCulture` is only for text shown to people** (2026-12-08, [issue #85](https://github.com/bfren/merlin/issues/85)). Route params, query values and `Url` read and write invariantly, as forms and JSON bodies already do through System.Text.Json; `dateonly` is `yyyy-MM-dd`, `timeonly` `HH:mm:ss` with optional fractions, and `datetime` the round-trip `O` form; a query or catch-all value has no param type, so its dates and times are written in the same forms, except that a `DateTime` is a clock time with no zone (with one, `req.Query<DateTime>` would convert it to UTC). All three read exact forms, with no spaces around them. `dateonly` reads only `yyyy-MM-dd`, `timeonly` reads `10:30` too (what `<input type="time">` sends), and `datetime` reads `yyyy-MM-ddTHH:mm` with optional seconds, fraction and offset (what `<input type="datetime-local">` sends), but not a space for `T`, a plain date or a time on its own, which would mean a different moment each day. A `{x:datetime}` param refuses a `DateTime` in `Url` (a "not valid" Failure): it does not say which instant it means, and written with no zone it would be read as UTC, so a Local value would point hours away. Pass a `DateTimeOffset`. A query value has no param type, so `Url` cannot know how it will be read: it round-trips when read as the type it was written as (a `DateTime` with `Query<DateTime>` keeps its clock time, a `DateTimeOffset` with `Query<DateTimeOffset>` its instant and offset), and Merlin makes no promise when it is read as the other. The args filled into a 4xx `detail` still use `F.DisplayCulture`. Clients write URLs invariantly whatever the user's locale (`<input type="number">` sends `1.5`, `<input type="date">` sends `2026-11-25`), so following the display culture (then `F.DefaultCulture`) was a hidden switch: an app set to de-DE read `price=1.5` as 15. This replaces the 2026-11-28 rule that all parsing and formatting used `F.DefaultCulture` (now `F.DisplayCulture`). Tests: `Reply/Error_Tests.Body.Client_Error_Detail_Formats_Args_With_Default_Culture`, `Templates/ParamType/Create_Tests.Culture`, `Templates/ParamTypes/Get_Tests` (`Built_In_Type_Formats_Value`, `Built_In_Type_Parses_What_It_Formats`, `DateOnly_Parses_Only_Iso_Dates`, `Culture`), `Templates/ParamType/Create_Tests.FormatValue_Without_Formatter_Writes_Dates_As_Iso_And_Parses_Them`, `Router/Match_Tests.Types` (`Ignores_Default_Culture`, `DateOnly`, `TimeOnly`, `DateTime`), `Router/Match_Tests.Whitespace.Date_And_Time_Params_Do_Not_Allow_Spaces`, `ReqExtensions/Url_Tests` (`Query_DateTime_Reaches_Handler_With_The_Same_Clock_Time`, `Query_DateTimeOffset_Reaches_Handler_With_The_Same_Instant_And_Offset`), `Router/Url_Tests.Formats` (`Formats_Query_Date_And_Time_As_Iso`, `Formats_Catch_All_Date_And_Time_As_Iso`, `Formats_DateTimeOffset_With_Its_Offset`, `DateTime_Value_For_DateTime_Param_Returns_Failure`, `DateTime_Value_For_Optional_DateTime_Param_Returns_Failure`, `Text_Value_For_DateTime_Param_Is_Used_As_Written`), `Router/Url_Tests.Culture`, `ReqExtensions/Query_Tests.Culture`.

