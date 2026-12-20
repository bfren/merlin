# Req and binders

A request (`Req`) is plain immutable data: what a handler is allowed to see. That is its method, path and query, the route values (already parsed and typed by the router), a logger, the app's JSON options and the request's cancellation. Its HTTP context is private, so handlers reach the rest of the request only through binders. Binders are extension methods that each return a Result (a `Result<Maybe<T>>` from an `OrNone` binder, when absence is normal), so a handler composes as one chain with Wrap's async LINQ. See `Req.cs`, `ReqExtensions/` and `apps/AppBasic`.

**Route values** are already typed, so the binder only checks the type. A failure here means the handler and its template disagree (asking for `long` when the template says `int`): a programming error, not bad input. **Query values** are still strings, so they parse through the type's static parse method (static abstract, no reflection), and bad input is a client error.

**JSON bodies** have one path: the type is looked up in the app's JSON options, so the JSON binder, the form binder and the JSON reply all read and write a type the same way. There is no public overload that takes type information: information taken straight from an app's context carries that context's plain defaults, not the app's options. Looking a type up is AOT-safe because it only searches registered resolvers; a missing registration is an `Unexpected` Failure (a logged 500) at runtime. Bad input is `Invalid` (400).

- The binder peeks the body pipe to tell an empty body from a full one, so a chunked request (no `Content-Length`) works, then deserialises from the same pipe.
- Any other exception goes to Wrap's default exception handler, so a cancelled read becomes a `Cancelled` Failure.

**Forms** are turned into a `JsonObject` shaped by the type's own JSON metadata, then deserialised with the same type information. Naming policy, `[JsonPropertyName]`, init-only properties and constructors all behave as for JSON, and a field that is left out keeps the property's default. Dotted names (`address.street`) build nested objects. See `ReqExtensions.FormJson.cs`.

- A collection becomes an array of strings (one per repeated key); anything else is a JSON string, so numbers are read as strings through the app's options and a value can never add JSON of its own.
- A JSON path names the failed field, so a failure says which form field was not valid.
- One field can be read by name (`Form<T>(name)`, `FormOrNone<T>`, `FormAll<T>`). These parse the text like query values, so the type isn't registered for JSON. See `ReqExtensions.Form.cs`; the whole-form binder is in `ReqExtensions.FormJson.cs`.
- `Form()` returns every field as it was sent, as ASP.NET's `IFormCollection`, so that an app can show a refused form again ([#184](https://github.com/bfren/merlin/issues/184)). The other form binders read the body through it.
- `Form<T>()` refuses a type with no JSON properties to match fields to, such as a dictionary or a list, with a 500 ([#188](https://github.com/bfren/merlin/issues/188)).

**Headers and cookies** parse like query values (`Header<T>`, `Cookie<T>`).

**Every binder that reads text follows the same rules**, in `Domain/TextParser.cs`; a type with no rule there uses its own `IParsable<T>` with the invariant culture.

**Every single-value binder has an `OrNone` form** (`RouteOrNone<T>`, `QueryOrNone<T>`, `FormOrNone<T>`, `HeaderOrNone<T>`, `CookieOrNone<T>`, `ClaimOrNone<T>`) that gives `None` only when the value is missing, and a failure when it is there but isn't a `T`. The main binder is built on it and adds the failure for a missing value.

**Claims** are read from `req.User`, so a hook's user is the one seen. `Claim<T>` and `ClaimOrNone<T>` parse like headers. `ClaimAll<T>` reads every value of a repeated claim, such as roles.

## Decisions

- **There is no source-generated form binder** ([#43](https://github.com/bfren/merlin/issues/43)). `req.Form<T>()` works and is well tested, speed isn't a reason (about 6 µs per post), and a generated binder would have to reproduce all its rules. The cost is that a type that can't be bound is found when a form is read, not by the compiler.
