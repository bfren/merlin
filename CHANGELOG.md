# Changelog

All notable changes to Merlin are listed here. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

Changes up to 1.0.0-beta.26121601 are in the [GitHub releases](https://github.com/bfren/merlin/releases).

## [Unreleased]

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

[Unreleased]: https://github.com/bfren/merlin/compare/v1.0.0-beta.26121901...HEAD
[1.0.0-beta.26121901]: https://github.com/bfren/merlin/compare/v1.0.0-beta.26121701...v1.0.0-beta.26121901
[1.0.0-beta.26121701]: https://github.com/bfren/merlin/compare/v1.0.0-beta.26121601...v1.0.0-beta.26121701
