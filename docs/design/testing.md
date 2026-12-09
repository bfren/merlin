# Testing

You write the code and settle each API; Claude writes the xUnit v3 tests against it.

Planned: GC defaults for Merlin apps (#67). Allocation measurements are in [performance-report.md](../performance-report.md).

## Decisions: testing

- **Wrap.Testing is used for assertions.** It is in `Directory.Packages.props` and `tests/Directory.Build.props`. Tests use `AssertOk`, `AssertTrue`, `AssertFailure`, `AssertSome` and `AssertNone`.
- **Replies, `Req` and binders are tested without a server.** Replies write to a `DefaultHttpContext` with a `MemoryStream` body, and `Req` is built from a `DefaultHttpContext` too.
- **Router tests are table-driven** (`[Theory]` with `[InlineData]` rows of method, path and expected match), so a new edge case is one line.
- **Logging tests use a fake `ILogger`, not NSubstitute.** `ILogger.Log<TState>` is called with an internal state type that is awkward to match with NSubstitute. The fake (`Log_Tests.TestLogger`) records each entry's level, exception, message, structured values and open scopes.
- **Tests use the real `App.Json`.** Reply tests (`Replies/Helpers.Json`) and binder tests (`ReqExtensions/Helpers.AppJson`) take the options from `new App([], …).Json`, so a change to `App.Json` is seen everywhere.
- **Culture tests set the current culture and `F.DefaultCulture` to one that reads the value differently** (`TestCulture.SetCurrent` and `SetDefault`, usually de-DE, where `1.5` is 15), so a URL test fails if the code uses either rather than the invariant culture, and a display test (a 4xx `detail`) fails if it doesn't use `F.DefaultCulture`. A test that sets `F.DefaultCulture` goes in a class in the `DefaultCultureCollection`, which runs on its own.
- **Adapter tests run a real app** on Kestrel (`App_Tests.TestHost`; see [Hosting](hosting.md)), which covers the whole pipeline end to end.
- **Publish AppBasic with AOT after a change**, so AOT warnings surface while the change is small (they only show in the publish build).
