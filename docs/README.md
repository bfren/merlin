# Merlin documentation

1. [Getting started](getting-started.md): a first app, one step at a time
2. [Results and failures](wrap.md): `Result`, `Maybe` and `from … select`, for anyone new to Wrap
3. [Routing](routing.md): templates, parameter types, groups and URLs
4. [Reading requests](requests.md): route, query, header and form values, and JSON bodies
5. [Replies and failures](replies.md): each kind of reply, headers, cookies and error replies
6. [Hooks and middleware](hooks.md): code that runs around handlers, and authentication
7. [Services](services.md): giving handlers a database or other dependency, and configuration
8. [HTML templates](templates.md): `.plume` files
9. [Testing](testing.md): testing handlers, and the whole app
10. [Running and deploying](running.md): settings, native AOT, Docker and Caddy

## Using the examples

Most pages start with a whole `Program.cs`. The shorter examples below it add to that file:

- routes, methods and other statements go above `await app.StartAsync();`
- types, such as records and classes, go at the end of the file

All the examples on a page work together, so you can add as many as you like.

## More detail

Every public type and method has documentation that your editor shows as you type. The [design docs](design/README.md) explain how Merlin works inside, and why, and the [performance report](performance-report.md) measures what it allocates.
