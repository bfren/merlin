# Merlin performance: suggested optimisations

29 November 2026

Five internal changes, with no change to Merlin's public API, cut Merlin's own allocations on `/plaintext` from 1,656 B to 360 B per request (78%). Total allocations come within 56–400 B of ASP.NET Minimal APIs, down from 1,580–1,820 B. Throughput did not move measurably on this machine. Start with shared reply headers: one field and one line, worth 504 B on every reply.

## Suggested optimisations

Five changes, none to the public API, together cut Merlin's own allocations on `/plaintext` from 1,656 B to 360 B per request (78%). Each was prototyped on a copy of `src/` and passes all 550 tests in `Tests.Merlin`. Savings are from `Benchmark.Allocations`, measured through `App.Adapter` one change at a time, on `/json` unless marked.

| # | Change | Where | Saves (B per request) | Risk |
| --- | --- | --- | --- | --- |
| 1 | Share each content type's default headers instead of building them per reply | `Replies/Reply.cs` | 504 (544 on a 404) | Low for today's replies: the dictionaries are immutable. The cache never shrinks, so cache only known content types (see below) |
| 2 | Adapter: pattern match the `Result`s instead of `BindAsync` / `IfFailedAsync`, and use the named `Method` for standard methods | `App.cs` | 504 | Low: same logging and error reply |
| 3 | 404: a loop instead of LINQ for `Allow`, and a shared `NotFound` match and reply | `Routing/Router.Match.cs`, `App.cs` | 32 on every request, and about 530 more on a 404 | Low: both are immutable |
| 4 | `WriteAsync`: return a shared finished task when the body was written synchronously | `Replies/Reply.cs` | 184 (226 on `/plaintext`) | Low: same exception handling as `R.TryAsync` |
| 5 | `Router.Match`: no closure for the HEAD fallback, and return `Find`'s `Matched` instead of a copy | `Routing/Router.Match.cs` | 40 (10 on a 404) | None |

The first change is the cheapest: one field and one line.

## Where the bytes went

The prototype measured through `App.Adapter` after each change in turn (JIT, `Benchmark.Allocations`).

| Step | `/json` | 404 |
| --- | --- | --- |
| Today | 1,792 | 2,064 |
| 1. Shared headers | −504 | −544 |
| 4. Synchronous writes | −184 | −182 |
| 5. HEAD fallback without a closure | −40 | −10 |
| 3. `Allow` loop without LINQ | −32 | −233 |
| 2. Adapter without closures, and the shared 404 reply | −504 | −799 |
| **Prototype** | **528** | **296** |

Shared headers and the closure-free adapter are four fifths of the saving. ASP.NET Minimal APIs add 192 B on this route, so the prototype still allocates about 2.7 times as much; the options under "Not prototyped" close part of that gap.

## The changes in detail

### 1. Shared default headers

Every reply built a new `ImmutableDictionary` with three `Add`s. They never change for a content type, so build each once:

```csharp
protected Reply(string contentType) =>
	Headers = DefaultHeaders.GetOrAdd(contentType, static type => ImmutableDictionary<string, string>.Empty
		.Add("Content-Type", type)
		.Add("Server", "Merlin")
		.Add("X-Clacks-Overhead", "GNU Terry Pratchett"));

private static readonly ConcurrentDictionary<string, ImmutableDictionary<string, string>> DefaultHeaders =
	new(StringComparer.Ordinal);
```

A cache hit allocates nothing. Problem replies still allocate when they set their own `Content-Type` with `with`.

The cache is keyed by content type and never shrinks, and `Reply`'s constructor is `protected`, so a subclass can pass any string. A reply whose content type changes per request, such as a multipart boundary for range responses, would add an entry every time. Today's replies use four fixed types, so it is safe now. Before adopting it, cache only a fixed set of content types, or give each reply type its own static headers.

### 2. Adapter without closures

`reply.BindAsync(write).IfFailedAsync(async f => …)` allocates the `write` delegate, the lambda's closure over `logger` and `ctx`, and a task per step, even when nothing fails. Pattern matching does the same with none of them:

```csharp
Result<bool> written = reply switch
{
	Ok<Reply>(var r) =>
		await r.WriteAsync(ctx.Response, Json, ctx.RequestAborted),

	Failure handlerFailure =>
		handlerFailure
};

if (written is Failure failed)
{
	logger.Log(failed);
	if (!ctx.Response.HasStarted && Reply.Error(failed) is Ok<Reply>(var error))
	{
		_ = await error.WriteAsync(ctx.Response, Json, ctx.RequestAborted);
	}
}
```

In the same change, `KnownMethod` maps `"GET"`, `"POST"` and the other standard methods to the named `Method` values, and wraps a new one only for anything else. That saves the 24 B `Method` record per request. It stays case-sensitive, so `get` is still not `GET`.

### 3. The 404 path

`tries.Keys.Where(m => Find(m, parts) is Some<Matched>).ToList()` allocates an iterator and a list on every 404. Its lambda captures `parts`, so C# allocates the closure when `Match` starts: every request paid 32 B for it, not only a 404. A `foreach` that creates the list only when a method matches allocates nothing on a plain 404. `NotFound` holds nothing, so `Router` can return one shared instance, and `App` can keep one `Reply.NotFound()`, because replies are immutable.

### 4. Synchronous writes

`R.TryAsync(async () => { await WriteBodyAsync(…); return true; })` allocates a closure, a delegate and two async state machines. Small bodies usually finish writing synchronously, so return a shared task then, and await only when the write is still running:

```csharp
SetHeaders(response);
try
{
	var write = WriteBodyAsync(response.Body, json, cancellationToken);
	return write.IsCompletedSuccessfully ? Written : AwaitWrite(write);
}
catch (Exception ex)
{
	return Task.FromResult<Result<bool>>(R.Fail(ex));
}
```

`AwaitWrite` catches exceptions into `R.Fail(ex)`, as `R.TryAsync` does, and `Written` is a static `Task.FromResult<Result<bool>>(true)`.

### 5. Router.Match

The HEAD fallback passed a lambda capturing `method` and `parts` to `Maybe.Match`, and a match was copied into a second `Matched`. A plain `if` and returning `Find`'s own `Matched` remove both:

```csharp
var found = Find(method, parts);
if (found is not Some<Matched> && method == Method.Head)
{
	found = Find(Method.Get, parts);
}

if (found is Some<Matched>(var matched))
{
	return matched;
}
```

## Not prototyped

These are bigger changes or API decisions. "Measured" figures come from `Benchmark.Allocations`; "estimated" ones are worked out from object sizes and have not been run.

| Option | Saves (B per request) | Cost |
| --- | --- | --- |
| Ship server GC and, for AOT, DATAS (`GarbageCollectionAdaptationMode=1`) as defaults, e.g. in a `buildTransitive` props file | No bytes, but memory: a plain-SDK AOT app committed 256 MB under load, 36 MB with both set | Packaging only. Already an open question in [design-notes.md](design-notes.md) |
| Call sync handlers directly: keep the `Handler` in `Matched` rather than wrapping it in `Task.FromResult` at `Lock` | 88, measured (`Task.FromResult` of a reply) | Internal only: `Matched` and `Adapter` branch on sync or async |
| Walk the path as spans: no `Split`, and look literals up with `Dictionary.GetAlternateLookup<ReadOnlySpan<char>>` | about 70 on `/plaintext`, estimated (a 1-item array and one substring); 152 measured for `Split` on `/hello/bob`, though a param's value still needs its own string | `Router.Walk` and `Node.Literals` change, and `ParamType` would want `ISpanParsable<T>` |
| Write text without `Encoding.UTF8.GetBytes`, e.g. through `response.BodyWriter` | 40 measured for 13 characters; grows with the body | `WriteBodyAsync` takes a `Stream` today |
| A small array-backed `RouteValuesDictionary` instead of wrapping `ImmutableDictionary` | Part of the 128 measured per route value | Its public surface can stay the same |
| Serialise the 404 problem body once and write the bytes | Part of the 272 measured for writing it | A special case for one reply |

`new Req` (48 B) is the handler's argument, and stays. Making `Method` a struct would save 24 B, but `KnownMethod` already does that for the standard methods. A struct would also be a public API change, and `default(Method)` would hold a null value, which the class version rules out.

## End-to-end check

Through the real `App.Adapter` under load, the prototype allocates 1,264–1,768 B less per request than today, and is now 56–400 B above ASP.NET instead of 1,580–1,820 B. These are total bytes per request (JIT), including the 1,560 B that ASP.NET Core hosting allocates for a single `app.Run` delegate. On a 404 the comparison is not like for like: Merlin writes a problem body, where ASP.NET sends an empty response.

| Endpoint | Merlin today | Merlin prototype | ASP.NET Minimal APIs |
| --- | --- | --- | --- |
| `/plaintext` | 3,184 | 1,920 | 1,608 |
| `/json` | 3,352 | 2,088 | 1,752 |
| `/hello/{name}` | 3,400 | 2,136 | 1,768 |
| `/posts/{id:int}` | 3,560 | 2,296 | 1,896 |
| 404 | 3,624 | 1,856 | 1,800 |

Native AOT shows the same savings: every AOT build, the single-delegate floor included, allocates 168 B more per request than its JIT build.

Throughput did not move beyond noise. With both apps on server GC, the prototype's medians ranged from 28% behind ASP.NET (404, JIT) to 17% ahead (`/hello`, JIT); today's ranged from 23% behind to level. Runs of one configuration vary by 20–30% on this machine. Memory under load was the same for both: 88 vs 91 MB (JIT) and 33 vs 32 MB (AOT). Fewer allocations should mean fewer garbage collections under heavier load, but this machine can't show that.

## How to reproduce

The benchmark is in `apps/Benchmark`. It needs `wrk`, and on Linux pins the app and `wrk` to separate cores with `taskset`.

- `apps/Benchmark/allocations.sh`: bytes per request under load for Merlin, ASP.NET and a single `app.Run` delegate (ASP.NET Core hosting with no routing: the floor both frameworks pay), then the per-step breakdown, which calls `App.Adapter` itself for its whole-request rows.
- `apps/Benchmark/throughput.sh`: requests per second and p99, JIT and Native AOT, with a median table.

The prototype is one diff touching `App.cs`, `Replies/Reply.cs` and `Routing/Router.Match.cs`, attached to [issue #4](https://github.com/bfren/merlin/issues/4). Apply it, then run `allocations.sh` to see the savings. It builds with `-warnaserror` in Debug and Release, and passes all 550 tests in `Tests.Merlin`. It is a suggestion, not a change to `src/`.

`Benchmark.Allocations` used to measure a hand copy of `App.Adapter`. The prototype run updated that copy without committing it, so the committed diff alone showed `/plaintext` going from 1,584 B to 768 B, and the copy also missed a closure the real `App.Adapter` allocates. It now calls `App.Adapter` itself, through a delegate made once by reflection, and every figure in this report was re-measured that way on this branch.

Measured on a shared 4-core Linux VM (Ubuntu 24.04, .NET 11.0.100), server and `wrk` on 2 cores each. Repeat runs agree to within about 10 B. Throughput differences under about 30% are within this machine's noise.
