# Testing

Ben writes the code and settles each API; Claude writes the xUnit v3 tests against it.

- **Replies, `Req` and binders are tested without a server**, with a `DefaultHttpContext`. They use the JSON options of a real `App`, so a change to `App.Json` is seen everywhere.
- **The adapter is tested by running a real app** on Kestrel (`TestHost` in `App/Helpers.cs`), through the public API, so the whole pipeline is covered end to end.
- **Router tests are table-driven**, so a new edge case is one line.
- **Culture tests use a culture that reads the value differently** (`TestCulture`, usually de-DE, where `1.5` is 15), so a test fails if the code uses the wrong one.
- **AOT safety is proved by publishing a native app in CI**: see `apps/AotSmoke/run.sh`. Publishing finds warnings the analyzers can miss, and the native executable runs its own xUnit tests ([#135](https://github.com/bfren/merlin/issues/135)). Only reflection-sensitive features are tested there: the main tests use NSubstitute, which fails under native AOT.

Allocation measurements are in [performance-report.md](../performance-report.md).
