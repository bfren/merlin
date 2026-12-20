# Replies

A reply is an immutable record holding a status and headers. The base record sets them and each reply type only writes its body, straight to the response's body pipe, so nothing is buffered into a `byte[]`. Status and headers change with `with`, and headers are set (not appended) onto the response, so nothing duplicates, except `Set-Cookie`, which is appended so that middleware's cookies are kept. "Result" always means Wrap's type; Merlin's type is `Reply`, in `Merlin.Replies`.

Merlin has text, HTML, JSON, file and stream replies, and `EmptyReply` for a reply with no body, which redirects use. An HTML reply writes its content as given, so the content must already be encoded. The `Merlin.Plume` namespace makes encoded HTML from `.plume` templates or interpolated strings; the syntax is in [HTML templates](../templates.md). Every static helper returns a Result, so each is a step in a Result chain. 404, 405 and error replies are RFC 9457 problems whose title is the standard reason phrase; a 405 also lists the allowed methods in `Allow` and in its detail. HEAD has no reply of its own: the adapter writes the headers and leaves out the body. See `Replies/Reply.cs`, a file per helper in `Replies/Reply/`, and the other files in `Replies/`.

## Decisions

- **An app can't map failures to replies** ([#46](https://github.com/bfren/merlin/issues/46)). A failure gives its own status, through `HttpKind`. A mapping would need a branch for each failure, away from where the failure is defined, and `Reply.Error` is static and called from hooks, where a mapping held on `App` wouldn't apply. For another status, or its own headers or body, a handler returns a `Reply`.
- **Templates have no syntax for an attribute that is only there sometimes** ([#186](https://github.com/bfren/merlin/issues/186)). The generator would have to start parsing HTML, so a helper, `H.Attr`, writes it instead.
