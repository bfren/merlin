# Merlin

Merlin is a small, AOT-safe, Hono-like web framework for .NET, built on Ben's Wrap library. A handler is a function from a request to `Task<Result<Reply>>`; Kestrel handles HTTP underneath, and Merlin owns routing, binding, replies and failure handling.

The design docs are in `docs/design/`: an overview in `README.md`, then one file per topic (hosting, replies, routing, binders, dependencies, testing). They say how each area fits together, what was left out or ruled out, and the choices made across the whole project. The reason for a piece of code is in a comment on its test or beside it. Before making a design suggestion, read the topic file for the area you are working in, not the whole folder. Where it differs from the code, the code is current.

Open questions are GitHub issues labelled `decision`, and planned work is an issue too. A topic file points to its own with a line such as `Open: #N` or `Planned: #N`: delete the pointer when the issue closes.

## Shared rules

The shared bfren .NET rules come from the `dotnet` plugin in [bfren/dotnet](https://github.com/bfren/dotnet), turned on in `.claude/settings.json`. This file adds only what is specific to Merlin.

## How we work

- **Ben writes the production code and settles the API. Claude writes the tests.** Don't change code in `src/` unless Ben asks; if a test exposes a bug, report it with the failing test rather than fixing the code.
- Ben prefers verifying claims empirically: build and run the tests rather than reasoning about whether code works.
- Ben prefers functional, composable code over OOP patterns.

## Stack

- .NET 11 (`net11.0`), C# 15: `closed` record hierarchies, collection expression arguments (`[with(StringComparer.Ordinal)]`) and C# unions are all in use.
- Wrap 3.0.0-rc.3 (`Result<T>`, `Maybe<T>`, `Failure`, `R.Fail`, `R.TryAsync`, async LINQ via `Wrap.Linq`). `result is Failure f` works via union pattern matching.
- Tests: xUnit v3, NSubstitute, Rnd (`Rnd.Str`, `Rnd.Int`, ...), Microsoft.Testing.Platform runner (see `global.json`). Central package management in `Directory.Packages.props`.
- `GenerateDocumentationFile` is on for every build in `src`, so every build reports missing docs: every public and internal member needs XML docs.
- Failures come from Wrap's `[Failure("…")]` source generator: `Type` args are passed through as `Type`s, the context is the generated method's name, and the kind is `Unspecified` unless the attribute sets `Kind`.

## Layout

- `src/Merlin/Domain/`: generally useful types. `Method` and `Status` (Wrap `Monad`s over the method string and status code, with named values like `Method.Get` and `Status.NotFound`; not `HttpMethod`, which would clash with `System.Net.Http` from implicit usings), `HttpKind` (failure kinds under their HTTP names), `Handler`, and `RouteValuesDictionary` (immutable, case-insensitive names; start from `Empty`).
- `src/Merlin/App.cs`: builds a slim `WebApplication`, locks the router, matches each request and runs its handler.
- `src/Merlin/Routes/`: `Router` (one trie per HTTP method, keyed in `tries`), with a subfolder (and namespace) per role:
  - `Building/`: `RouteBuilder` (fluent `Map(...).Get(...).Post(...)`) and `GroupBuilder` (routes under a shared prefix, from `Router.Group`; groups nest).
  - `Matching/` (internal): `RouteMatch` (`Matched`, `MethodNotAllowed`, `NotFound`; a `closed` hierarchy).
  - `Templates/`: `Template` + `Segment` (internal; `Literal`, `Param`, `CatchAll`; a `closed` hierarchy), `ParamType`/`ParamTypes` (typed params via `IParsable<T>`).
  - `Trie/` (internal): `Node` (a point in a trie, with `NodeParam` and `NodeCatchAll` children), `NodeRoute`.
- `src/Merlin/Replies/`: `Reply` (status, headers, `WriteAsync`), `TextReply`, `JsonReply<T>`. Static helpers on `Reply` all return `Result<Reply>` for consistency.
- `src/Merlin/ReqExtensions/` and `src/Merlin/Domain/HookExtensions/`: partial static extension classes, one method (or a binder and its `OrNone` form) per file, e.g. `ReqExtensions.Route.cs`. Each is in the namespace of the type it extends (`Merlin` and `Merlin.Domain`), so its folder is not part of the namespace. `HookExtensions` adds the standard hooks to `Hook` as static members.
- `src/Merlin/Req.cs`: what a handler sees (method, path, query, user, typed route values, JSON options, cancellation). The `HttpContext` is private; `Req.HttpRequest.cs` holds the internal members binders read.
- `src/Merlin/Plume/`: HTML templates (namespace `Merlin.Plume`). `Html`, `HtmlHandler` (encodes the values of an interpolated string), `H`, `[Template]` and `[TemplateBase]`; `Reply.Html` is with the other replies. `buildTransitive/Merlin.targets` gives the app's `.plume` files to the generator.
- `src/Merlin.Analyzers/`: the analyzers (`netstandard2.0`), packed inside `Merlin`. `StartAnalyzer` warns when the result of `App.StartAsync` is thrown away (`MERLIN004`). `RouteAnalyzer` makes the build fail when a handler reads a route value its template doesn't have (`MERLIN001`-`MERLIN003`). It matches handlers to routes, `Route` reads a template from the `Map` chain, and `RouteRead` checks a `Route<T>` call against it. It has copies of Merlin's template rules (`RouteParam.TryParse`) and built-in param types (`MerlinTypes.ParamTypeNames`): when `Template.Parse` or `ParamTypes` changes, change them to match. It must never report a correct route.
- `src/Merlin.Plume.Generators/`: the source generator (`netstandard2.0`), packed inside `Merlin`. `Tokenizer` splits a template into `Token`s, `Emitter` turns them into C#, and `TemplateGenerator` writes each `[Template]` method. `Microsoft.CodeAnalysis.CSharp` is pinned to the SDK's compiler version, because a newer one doesn't load.
- `apps/AppBasic`: a sample app showing the fluent API.
- `apps/AotSmoke`: publishes the packed package with native AOT and runs xUnit tests in the executable (`apps/AotSmoke/run.sh`, not `dotnet test`). A new feature that touches reflection-sensitive code (JSON, binders, services, templates) gets a test in its `Aot_Tests.cs`.
- `tools/vscode-plume`: the VS Code extension for `.plume` files (a grammar, closing pairs, snippets and completion, in plain JavaScript with no packages). `completion.js` reads the C# as text and has the tests (`node --test`); `extension.js` connects it to VS Code. When the template syntax changes in `Tokenizer` or `Emitter`, change `plume.json`, `snippets.json` and `completion.js` to match, and when the way a template's path is found changes in `TemplatePath` or `GetPath`, change `completion.js`.
- `src/Merlin/skills/merlin/SKILL.md`: the full `merlin` skill, packed inside `Merlin` at `skills/merlin`, so that each version has the skill that matches it.
- `plugins/merlin`: a Claude Code plugin for people who write apps with Merlin. Its `merlin` skill is a short pointer to the full one, which is packed inside `Merlin`. `.claude-plugin/marketplace.json` makes this repository a marketplace, so it can be installed from GitHub. `plugin.json` has no `version` on purpose: each commit on `main` is then an update.
- `tools/check-docs.cs`: builds and runs the examples in `README.md`, `docs/*.md` and the full skill against the packed package, and compares each `curl` with the output below it (`dotnet run --file tools/check-docs.cs`, and in CI). The comment at the top says how it reads a page: follow that layout when you add an example. `running.md` has no C#, so nothing checks it.
- `tests/Tests.Merlin`, `tests/Tests.Merlin.Analyzers`, `tests/Tests.Merlin.Plume.Generators`: unit tests, one project per `src` project.

## Settled decisions

Behaviour explained in a comment on a test or the code, or in `docs/design/`, is intended: look there before reporting it as a bug.

## Current state

What is built is in the code, its XML docs, the repository's `README.md` and the user docs in `docs/` (one page per area, linked from `docs/README.md`). When the public API changes, the page that covers it changes too, and so does the skill in `src/Merlin/skills` if it mentions that part. Not started: the open `enhancement` issues. Open questions are the open `decision` issues.

## Test conventions

Follow the style of Ben's Wrap tests:

- One file per method under test: `tests/Tests.Merlin/<Folder>/<Type>/<Method>_Tests.cs`. When one grows large, make the class `partial` and move each nested scenario class to `<Method>_Tests.<Scenario>.cs`, keeping shared helpers in `<Method>_Tests.cs` (e.g. `Router/Match_Tests.Literals.cs`).
- Namespace `Merlin.<Folder>.<Type>_Tests`; class `<Method>_Tests`; nested classes group scenarios; method names describe the behaviour (`Literal_Beats_Param`).
- `// Arrange`, `// Act`, `// Assert` comments; `Rnd` for arbitrary values; `Substitute.For<Handler>()` for distinct handlers.
- Prefer testing through the public API. Internals are visible to `Tests.Merlin` when needed.

Tests for unwritten code are written first: they build and fail until the code is written. Give the reason for a decision that comes up while writing tests in a comment on the test that pins it; open a `decision` issue for one that is still open.
