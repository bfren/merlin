# Reading requests

A handler gets a `Req`, which is the request. This page shows how to read values from it. The examples add to this `Program.cs` (see [Using the examples](README.md#using-the-examples)):

```csharp
using System.Text.Json.Serialization;
using Merlin;
using Merlin.Replies;
using Wrap;
using Wrap.Extensions;
using Wrap.Linq;

var app = new App(args, AppJson.Default);

await app.RunAsync();

internal sealed record class Post(int Id, string Title);

[JsonSerializable(typeof(Post))]
[JsonSerializable(typeof(Signup))]
internal sealed partial class AppJson : JsonSerializerContext;

internal sealed record class Signup
{
    public required string Name { get; init; }

    public required string Email { get; init; }

    public bool Subscribe { get; init; }
}
```

## Reading one value

Each kind of value has its own method. Give it the type you want and the value's name:

```csharp
app.Router
    .Map("/search/{category}")
        .Get(req => from category in req.Route<string>("category")
                    from term in req.Query<string>("q")
                    from page in req.QueryOrNone<int>("page")
                    from reply in Reply.Text($"{term} in {category}, page {page.UnwrapOr(1)}")
                    select reply);
```

```bash
curl "localhost:5000/search/books?q=emma"
# emma in books, page 1

curl "localhost:5000/search/books?q=emma&page=2"
# emma in books, page 2

curl "localhost:5000/search/books"
# {"title":"Bad Request","status":400,"detail":"Query value q is missing."}
```

| Method | Reads | If it is missing | If it is the wrong type |
| --- | --- | --- | --- |
| `req.Route<T>(name)` | A parameter in the path | 500 | 500 |
| `req.Query<T>(name)` | The query string | 400 | 400 |
| `req.Header<T>(name)` | A header | 400 | 400 |
| `req.Cookie<T>(name)` | A cookie | 400 | 400 |
| `req.Form<T>(name)` | One field of a form | 400, or `false` for a `bool` | 400 |
| `req.Claim<T>(name)` | A claim of the signed-in user | 401 if nobody is signed in, otherwise 500 | 500 |

A 400 is the sender's mistake, so the reply says which value was wrong. A 500 is a mistake in the app, so the details only go to the log. `req.Route` gives a 500 because the route has already matched: the handler must be asking for the wrong name or type. The build [catches most of these](routing.md#routes-are-checked-when-the-app-builds).

An empty query, header or form value, such as `?page=`, counts as missing.

Names ignore case for every kind of value, so `req.Query<int>("page")` also reads `?Page=2`.

### Optional values

Add `OrNone` to any of the methods, such as `req.QueryOrNone<T>`, for a value that doesn't have to be there. It gives a `Maybe<T>`, which is `None` if the value is missing. A value of the wrong type is still a failure: `?page=abc` is a 400.

### Repeated values

Three methods read every value with the same name, as an `ImmutableArray<T>`, which is empty if there are none:

| Method | If a value is the wrong type |
| --- | --- |
| `req.QueryAll<T>(name)` | The value is skipped |
| `req.FormAll<T>(name)` | 400 |
| `req.ClaimAll<T>(name)` | 500 |

`QueryAll` can't fail, so it returns the array itself and not a `Result`. Use it with `let`:

```csharp
app.Router
    .Map("/tagged")
        .Get(req => from sort in req.QueryOrNone<string>("sort")
                    let tags = req.QueryAll<string>("tag")
                    from reply in Reply.Text($"{string.Join(", ", tags)} by {sort.UnwrapOr("date")}")
                    select reply);
```

```bash
curl "localhost:5000/tagged?tag=tea&tag=cake"
# tea, cake by date
```

### Types

`T` can be a `string`, a number such as `int` or `decimal`, a `bool`, `Guid`, `DateOnly`, `TimeOnly`, `DateTimeOffset`, or any other type that implements `IParsable<T>`, including your own.

Values are read in the same way whatever language the server or the user has: `1.5` is always one and a half. Dates and times are in ISO 8601 form, such as `2026-12-19`. A `bool` can be `true`, `on` or `1`, or `false`, `off` or `0`.

## JSON bodies

`req.Json<T>()` reads the whole body:

```csharp
app.Router
    .Map("/posts")
        .Post(req => from post in req.Json<Post>()
                     from reply in Reply.Json(post)
                     select reply);
```

```bash
curl localhost:5000/posts -H "Content-Type: application/json" -d '{"id":1,"title":"First post"}'
# {"id":1,"title":"First post"}
```

- **List the type** in the `JsonSerializerContext` that you pass to `App`, with a `[JsonSerializable]` line.
- **Names** are in camelCase, so `Title` is `title`. Upper and lower case both work when reading.
- **Numbers** can be sent as text: `"id":"1"` works too.

| If the body is | The reply is |
| --- | --- |
| Not sent as JSON (check the `Content-Type` header) | 415 |
| Empty, or not valid JSON for the type | 400, which says where it went wrong, such as `$.id` |
| Larger than Kestrel's limit, which is 30 MB | 413 |

## Forms

`req.Form<T>()` reads a whole form into a type. List the type in the `JsonSerializerContext`, as for JSON:

```csharp
app.Router
    .Map("/signup")
        .Post(req => from signup in req.Form<Signup>()
                     from reply in Reply.Text($"Thanks, {signup.Name}. Subscribed: {signup.Subscribe}")
                     select reply);
```

```bash
curl localhost:5000/signup -d "name=Ben&email=ben@example.com&subscribe=on"
# Thanks, Ben. Subscribed: True

curl localhost:5000/signup -d "name=Ben"
# {"title":"Bad Request","status":400,"detail":"Form fields email are missing."}
```

A browser sends nothing for a box that isn't ticked, so leave `required` off a `bool`: it is then `false`.

For a property that is an object, put a dot in the field's name, such as `address.street`. A form nested more than 64 levels deep is a 400.

To read one field, use `req.Form<T>(name)`, which doesn't need the type to be listed.

### Showing a form again

`req.Form<T>()` stops at the first value that isn't valid, and what was typed is lost. To show the form again with every mistake beside its field, use `req.Form()`. It gives you each field as text, exactly as it was sent, and you check the values yourself:

```csharp
app.Router
    .Map("/servers")
        .Post(req => from form in req.Form()
                     from reply in SaveServer(form["name"].ToString(), form["port"].ToString())
                     select reply);

static Result<Reply> SaveServer(string name, string port)
{
    var nameProblem = name.Length > 0 ? "" : "Enter a name.";
    var portProblem = M.Parse<int>(port) is None ? "Enter a number." : "";

    return nameProblem + portProblem == ""
        ? Reply.Text($"Saved {name}")
        : Reply.Html(H.Of($"""
            <form method="post">
            <label>Name <input name="name" value="{name}"></label> {nameProblem}
            <label>Port <input name="port" value="{port}"></label> {portProblem}
            </form>
            """))
            .Map(reply => reply with { Status = Status.UnprocessableEntity });
}
```

This needs `using Merlin.Domain;` and `using Merlin.Plume;`. The status is 422, which means that the form arrived but its values can't be used.

```bash
curl localhost:5000/servers -d "name=web&port=8080"
# Saved web

curl localhost:5000/servers -d "name=&port=abc"
# <form method="post">
# <label>Name <input name="name" value=""></label> Enter a name.
# <label>Port <input name="port" value="abc"></label> Enter a number.
# </form>
```

- **A field that wasn't sent** reads as empty text. To tell it from one that was sent empty, use `form.ContainsKey(name)`.
- **A repeated field** has every value: `form["tag"].ToArray()`.
- **When you don't know the names**, go through the form with `foreach`, or read `form.Keys`. `req.Form<T>()` needs a type with properties, so a dictionary, a list or a `JsonObject` is a 500.

`H.Of` encodes the values, so it is safe to write back what was typed. For a bigger form, use a [template](templates.md).

### Required properties

Mark a property as `required`, as `Signup` does, if the body has to include it. This works for JSON and for forms: a body without the property is a 400.

**Without `required`, a missing property isn't an error.** It gets its type's default, so a `string` is `null`, even though its type says it can't be. The parameters of a record, such as `Post(int Id, string Title)`, work in the same way: they aren't required.

### Uploaded files

`req.Form()` has the uploaded files too, in `Files`:

```csharp
app.Router
    .Map("/upload")
        .Post(req => from form in req.Form()
                     from file in form.Files.GetFiles("notes").FirstOrNone().ToResult(() => NoFile())
                     from reply in Reply.Text($"{file.FileName} is {file.Length} bytes")
                     select reply);

static Failure NoFile() =>
    R.Fail("Choose a file.").WithKind(HttpKind.BadRequest);
```

```bash
curl localhost:5000/upload -F "notes=hello;filename=notes.txt"
# notes.txt is 5 bytes

curl localhost:5000/upload -F "name=Ben"
# {"title":"Bad Request","status":400,"detail":"Choose a file."}
```

This needs `using Merlin.Domain;`. Read what is in the file with `file.OpenReadStream()`. The form in the browser needs `enctype="multipart/form-data"`.

**Don't use `FileName` to save the file.** It comes from the sender, so it could point to another folder. Make up a name of your own.

## Everything else on `Req`

| Member | Is |
| --- | --- |
| `req.Method`, `req.Path` | The HTTP method and the path |
| `req.User` | The signed-in user: see [Authentication](hooks.md#authentication) |
| `req.Logger` | The app's logger |
| `req.Cancellation` | A token that is cancelled when the client goes away. Pass it to anything slow, such as a database call |
| `req.Url(name, values)` | Builds the URL of a named route: see [Building URLs](routing.md#building-urls) |

Next: [Replies and failures](replies.md).
