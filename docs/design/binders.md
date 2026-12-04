# Req and binders

A request (`Req`) is plain immutable data: what a handler is allowed to see. That is its method, path and query, the route values (already parsed and typed by the router), a logger, the app's JSON options and the request's cancellation. Its HTTP context is internal, so handlers reach it only through binders (tests reach it through `InternalsVisibleTo`). Binders are extension methods that each return a Result (or a Maybe when absence is normal), so a handler composes as one chain with Wrap's async LINQ. See `Req.cs`, `Extensions/ReqExtensions/` and `apps/AppBasic`.

**Route values** are already typed, so the binder only checks the type. A failure here means the handler and its template disagree (asking for `long` when the template says `int`): a programming error, not bad input. **Query values** are still strings, so they parse through the type's static parse method (static abstract, no reflection), and bad input is a client error.

**JSON bodies** have one path: the type is looked up in the app's JSON options, so the JSON binder, the form binder and the JSON reply all read and write a type the same way. There is no public overload that takes type information: information taken straight from an app's context carries that context's plain defaults, not the app's options. Looking a type up is AOT-safe because it only searches registered resolvers; a missing registration is an `Unexpected` Failure (a logged 500) at runtime. Bad input is `Invalid` (400).

- The binder peeks the body pipe to tell an empty body from a full one, so a chunked request (no `Content-Length`) works, then deserialises from the same pipe.
- Any other exception goes to Wrap's default exception handler, so a cancelled read becomes a `Cancelled` Failure.

**Forms** are turned into a `JsonObject` shaped by the type's own JSON metadata, then deserialised with the same type information. Naming policy, `[JsonPropertyName]`, init-only properties and constructors all behave as for JSON, and a field that is left out keeps the property's default. Dotted names (`address.street`) build nested objects. See `ReqExtensions.Form.cs`.

- A collection becomes an array of strings (one per repeated key); anything else is a JSON string, so numbers are read as strings through the app's options and a value can never add JSON of its own.
- A JSON path names the failed field, so a failure says which form field was not valid.

Planned: header, cookie and claim binders, following the same pattern (#44); a source-generated form binder (#43, which holds the design; open: #59, #60, #61, #62).

## Decisions: JSON options (2026-11-26)

Checked on 2026-11-26: when a source-generated context is used as the resolver for other options (as `App.Json` does), those options apply and the context's own `[JsonSourceGenerationOptions]` are ignored. A camelCase, ignore-nulls context wrote `{"firstName":"Ben"}` through its own type info, but `{"FirstName":"Ben","Age":null}` through App-style options. So two routes to the same type could read and write it differently.

- **`App.Json` holds the only options.** camelCase names, case-insensitive reads and numbers read from strings (the same as `JsonSerializerDefaults.Web`). Nulls are written; add `DefaultIgnoreCondition = WhenWritingNull` to leave them out. App contexts and `MerlinJson` only list types, with no `[JsonSourceGenerationOptions]`. Tests: `App/Json_Tests.Options`.
- **One path: all JSON goes through `App.Json`.** Type information is registered once, at startup, by the contexts passed to `new App(args, AppJson.Default)`. Binders and replies look types up there instead of taking a `JsonTypeInfo<T>`. An unregistered type can only be found when the body is read or written (handlers are plain functions, so Merlin can't know their types at startup): "Type {Type} is not registered for JSON." (`Unexpected`). The `info` overloads are private (2026-11-28). Tests: `Json_Tests` and `Form_Tests` use a real `App.Json` (`Helpers.AppJson`); `Json_Tests.Options`, `Json_Tests.Failures.Unregistered_Type_Is_Unexpected`.

## Decisions: binders (2026-11-26, unless dated)

- **Binder failures have a `FailureKind`.** Bad client input is `Invalid` (400): a query value that is missing or doesn't parse, the wrong content type, an empty body, invalid JSON, or a form field that can't be converted. `Invalid` is used for the wrong content type too, rather than 415, because Wrap has no kind for it and custom kinds map to 500. A `Route<T>` failure means the handler and its template disagree, which is a programming error, so it is `Unexpected` (500; set in code 2026-11-28); so is an unregistered type. Tests: `Route_Tests`, `Query_Tests`, `Json_Tests`, `Form_Tests` (`*_Has_Kind_*`).
- **Failure messages.** Route: "Route value {Name} is not a {Type}.". Query: "Query value {Name} is missing or not a valid {Type}.". JSON: "Request body is not JSON.", "Request body is empty." (also for a body of `null`, and for an empty body with no `Content-Length`), "Request body is not valid JSON at {Path}." and "Type {Type} is not registered for JSON.". Form: "Request body is not a form." and "Form field {Name} is not valid.", where the name comes from the JSON path (`$.views` gives `views`). Tests: `Route_Tests`, `Query_Tests`, `Json_Tests`, `Form_Tests`.
- **A repeated query key uses the first value**, as ASP.NET's own binding does: `?page=1&page=2` gives 1, and `?tag=a&tag=b` gives `"a"` for `Query<string>`. A `QueryAll<T>` returning every value is planned (#45). Tests: `Query_Tests.Valid.Repeated_Key_Uses_First_Value`, `QueryOrNone_Tests.Repeated_Key_Uses_First_Value`.
- **A form field that is left out keeps the property's default**, as in JSON: `null` for an array unless the type sets one (e.g. `= []`), `false` for a checkbox. Tests: `Form_Tests.Arrays.Absent_Is_Default`, `Checkboxes.Absent_Is_False`.
- **Checkboxes:** `on`, `true` and `1` are true; `off`, `false` and `0` are false; case is ignored. Anything else is an `Invalid` failure rather than false. Tests: `Form_Tests.Checkboxes`.
- **Numbers in forms come from `App.Json`**, which reads numbers from strings (part of the one-path decision). Tests: `Form_Tests.Numbers`.
- **Form field names follow `App.Json`**, so they ignore case (`Title=x` binds `title`). Tests: `Form_Tests.Strings.Ignores_Field_Name_Case`, `Uses_JsonPropertyName`.
- **Dotted form names bind nested objects** (2026-11-28). `address.street` and `address.geo.lat` bind onto nested objects at any depth, each part matched like a top-level name (JSON name, case ignored when `App.Json` ignores it). Repeated keys still give simple arrays, also when nested (`address.lines=a&address.lines=b`). A nested object with no fields stays at its default (`null`). Unknown nested fields and dots on a plain field (`name.first`) are ignored, like unknown fields. A failure names the full dotted field (`address.geo.lat`), and a plain value for an object field (`address=x`) is an `Invalid` field. Lists of objects (`items[0].name`) are not supported yet. Tests: `Form_Tests.Nested`.
- **Cancellation while reading a body becomes a `Cancelled` Failure**, so the adapter's cancellation rule applies (no error log, no reply). Tests: `Json_Tests.Failures.Cancelled_Read_Has_Kind_Cancelled`, `Form_Tests.Content_Types.Cancelled_Read_Has_Kind_Cancelled`.

