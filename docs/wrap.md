# Results and failures

Merlin is built on [Wrap](https://github.com/bfren/wrap), a library with two types you will see in every app:

- `Result<T>` is either a `T` or a `Failure`. It is for something that can go wrong.
- `Maybe<T>` is either a `T` or `None`. It is for something that can be missing.

This page covers the parts you need to use Merlin. Wrap's own [documentation](https://github.com/bfren/wrap/blob/main/docs/README.md) has the rest.

The examples on this page add to this `Program.cs` (see [Using the examples](README.md#using-the-examples)):

```csharp
using Merlin;
using Merlin.Domain;
using Merlin.Replies;
using Wrap;
using Wrap.Extensions;
using Wrap.Linq;

var app = new App(args);

await app.RunAsync();
```

## Returning a result

A method that can fail returns a `Result<T>`. Return the value, or a failure made with `R.Fail`. C# turns either one into a `Result<T>` for you:

```csharp
static Result<int> Divide(int x, int y)
{
    if (y == 0)
    {
        return R.Fail("{X} cannot be divided by 0.", x).WithKind(HttpKind.BadRequest);
    }

    return x / y;
}
```

- **The message** is a template. Write `{X}` and pass the value after it, instead of using `$"…"`, so that logs keep the two apart.
- **The kind** says what sort of failure it is. Merlin uses it to choose the reply's status: see [Failures](replies.md#failures).

## Joining steps with `from … select`

A handler returns a `Result<Reply>`, and so does each helper on `Reply`. The methods that read a request return a `Result` too. `from … select` joins them:

```csharp
app.Router
    .Map("/divide/{x:int}/{y:int}")
        .Get(req => from x in req.Route<int>("x")
                    from y in req.Route<int>("y")
                    from answer in Divide(x, y)
                    from reply in Reply.Text($"The answer is {answer}.")
                    select reply);
```

Read `from x in …` as "run this step, and if it works, call its value `x`". The first step that fails ends the chain, and its failure is the result:

```bash
curl localhost:5000/divide/12/4
# The answer is 3.

curl localhost:5000/divide/12/0
# {"title":"Bad Request","status":400,"detail":"12 cannot be divided by 0."}
```

Use `let` for a step that can't fail, so doesn't return a `Result`:

```csharp
app.Router
    .Map("/shout/{text}")
        .Get(req => from text in req.Route<string>("text")
                    let loud = text.ToUpperInvariant()
                    from reply in Reply.Text(loud)
                    select reply);
```

## Steps that wait

A step can also return a `Task<Result<T>>`, such as reading the body or calling a database. Nothing else changes: you don't write `async` or `await`, and the whole chain becomes a task.

```csharp
app.Router
    .Map("/slow/{text}")
        .Get(req => from text in req.Route<string>("text")
                    from saved in SaveAsync(text)
                    from reply in Reply.Text($"Saved {saved}.")
                    select reply);

static async Task<Result<string>> SaveAsync(string text)
{
    await Task.Delay(100);
    return text;
}
```

## Catching exceptions

Use `R.Try`, or `R.TryAsync` for a task, to call code that throws. An exception becomes a failure:

```csharp
app.Router
    .Map("/notes")
        .Get(req => from text in R.TryAsync(() => File.ReadAllTextAsync("notes.txt", req.Cancellation))
                    from reply in Reply.Text(text)
                    select reply);
```

If there is no `notes.txt`, the client gets a 500 with no details, and the exception is in the log. If you forget `R.Try`, Merlin catches the exception itself, with the same outcome.

## Parsing text

`req.Route<int>` and the other methods that read a request parse the value for you. To parse text yourself, use `R.Parse`:

```csharp
app.Router
    .Map("/width/{size}")
        .Get(req => from size in req.Route<string>("size")
                    from width in R.Parse<int>(size.Split('x')[0])
                    from reply in Reply.Text($"The width is {width}.")
                    select reply);
```

If it fails, the client gets a 400, and the message shows them the text that was wrong:

```bash
curl localhost:5000/width/10x20
# The width is 10.

curl localhost:5000/width/big
# {"title":"Bad Request","status":400,"detail":"\u0027big\u0027 is not a valid Int32."}
```

`\u0027` is how the JSON writes `'`: a client that reads the JSON gets `'big' is not a valid Int32.`

**If the text didn't come from the request**, such as a line in a file, a 400 is wrong: the client did nothing wrong, and the text may be private. Change the failure's kind with `MapFailure`, so that they get a 500 with no details:

```csharp
app.Router
    .Map("/limit")
        .Get(req => from text in R.TryAsync(() => File.ReadAllTextAsync("limit.txt", req.Cancellation))
                    from limit in ParseLimit(text)
                    from reply in Reply.Text($"The limit is {limit}.")
                    select reply);

static Result<int> ParseLimit(string text) =>
    R.Parse<int>(text, CultureInfo.InvariantCulture)
        .MapFailure(f => f.WithKind(HttpKind.InternalServerError));
```

This needs `using System.Globalization;`. `R.Parse` reads numbers and dates the way your app shows them to people, so pass `CultureInfo.InvariantCulture` for text that a program wrote.

## Values that can be missing

Methods ending in `OrNone` give a `Maybe<T>`, for something that doesn't have to be there. `UnwrapOr` gives its value, or the one you pass if there is none:

```csharp
app.Router
    .Map("/list")
        .Get(req => from page in req.QueryOrNone<int>("page")
                    from reply in Reply.Text($"Page {page.UnwrapOr(1)}")
                    select reply);
```

```bash
curl localhost:5000/list
# Page 1

curl "localhost:5000/list?page=2"
# Page 2
```

To do something different in each case, use `switch`. The compiler checks that you deal with both:

```csharp
app.Router
    .Map("/filter")
        .Get(req => from tag in req.QueryOrNone<string>("tag")
                    let text = tag switch
                    {
                        Some<string>(var t) => $"Posts about {t}",
                        None => "All posts"
                    }
                    from reply in Reply.Text(text)
                    select reply);
```

`switch` works on a `Result<T>` in the same way, with `Ok<T>(var value)` and `Failure f`.

Next: [Routing](routing.md).
