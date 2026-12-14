# Testing

You write the code and settle each API; Claude writes the xUnit v3 tests against it.

Allocation measurements are in [performance-report.md](../performance-report.md).

## Decisions: testing

- **Wrap.Testing is used for assertions.** It is in `Directory.Packages.props` and `tests/Directory.Build.props`. Tests use `AssertOk`, `AssertTrue`, `AssertFailure`, `AssertSome` and `AssertNone`.
- **Replies, `Req` and binders are tested without a server.** Replies write to a `DefaultHttpContext` with a `MemoryStream` body, and `Req` is built from a `DefaultHttpContext` too.
- **Router tests are table-driven** (`[Theory]` with `[InlineData]` rows of method, path and expected match), so a new edge case is one line.
- **Tests use the real `App.Json`.** Reply tests (`Replies/Helpers.Json`) and binder tests (`ReqExtensions/Helpers.AppJson`) take the options from `new App([], …).Json`, so a change to `App.Json` is seen everywhere.
- **Culture tests set the current culture and `F.DisplayCulture` to one that reads the value differently** (`TestCulture.SetCurrent` and `SetDisplay`, usually de-DE, where `1.5` is 15), so a URL test fails if the code uses either rather than the invariant culture, and a display test (a 4xx `detail`) fails if it doesn't use `F.DisplayCulture`. A test that sets `F.DisplayCulture` goes in a class in the `DisplayCultureCollection`, which runs on its own.
- **Adapter tests run a real app** on Kestrel (`App_Tests.TestHost`; see [Hosting](hosting.md)), which covers the whole pipeline end to end.
- **AOT safety is proved by a rooted native publish in CI.** The `AOT smoke test` workflow runs `apps/AotSmoke/run.sh`: it packs Merlin, publishes `apps/AotSmoke` against the package with native AOT, `<TrimmerRootAssembly Include="Merlin" />` and warnings as errors, then runs the executable, which sends real requests and exits 1 on a wrong reply. The analyzers can miss a warning, and ILC compiles every method of a rooted assembly, not only those the app calls. This replaces publishing AppBasic by hand after a change (#119).
