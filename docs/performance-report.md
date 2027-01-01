# Merlin performance: cutting allocations per request

29–30 November 2026, [issue #4](https://github.com/bfren/merlin/issues/4)

Eight changes cut Merlin's own allocations on `/plaintext` from 1,656 B to 120 B per request (93%), and on a 404 from 2,064 B to 136 B. Under load, Merlin now allocates 72–120 B per request more than ASP.NET Minimal APIs on a matched route, down from 1,580–1,820 B, and 104 B less on a 404. Throughput did not move measurably on either machine used.

Since then, [issue #48](https://github.com/bfren/merlin/issues/48) (18 December 2026) took `/plaintext` to 88 B and a 404 to 0 B: under load, Merlin allocates 16–56 B per request more than Minimal APIs on a matched route, and on a 404 nothing above ASP.NET Core hosting itself.

[Issue #203](https://github.com/bfren/merlin/issues/203) (22 December 2026) then took away the hosting cost, by turning off [ASP.NET Core's request log](#aspnet-cores-request-log): `/plaintext` went from 1,703 B in total to 89 B.

On 1 January 2027, both scripts were run again for Merlin 1.0.0, with Wrap 3.0.0: Merlin allocates the same as it did in December, and its throughput is still level with Minimal APIs.

## What was done

Merlin's own bytes per request, measured with `Benchmark.Allocations` through the real `App.Adapter`. Steps 1–5 are from the 29 November prototype, measured on the Linux VM one change at a time on `/json` and a 404. Steps 6–8 were measured on 30 November on a Mac, after the earlier steps had been committed. On both machines, repeat runs agree to within about 10 B.

| # | Change | Where | `/plaintext` | `/json` | 404 |
| --- | --- | --- | --- | --- | --- |
| | **Before** (29 November) | | **1,656** | **1,792** | **2,064** |
| 1 | Share default headers for Merlin's three content types | `Replies/Reply.cs` | | −504 | −544 |
| 2 | Adapter: pattern match the `Result`s instead of `BindAsync` / `IfFailedAsync`, and use named `Method`s (`Method.StandardOrWrap`) | `App.Adapter.cs`, `Domain/Method.StandardOrWrap.cs` | | −504 | −799 |
| 3 | 404: a loop instead of LINQ for `Allow`, and a shared `NotFound` match and reply | `Routes/Router.Match.cs`, `App.Adapter.cs` | | −32 | −233 |
| 4 | `WriteAsync` returns a shared finished task when the body was written synchronously | `Replies/Reply.cs` | | −184 | −182 |
| 5 | `Router.Match`: no closure for the HEAD fallback, and `Find`'s `Matched` returned rather than copied | `Routes/Router.Match.cs` | | −40 | −10 |
| | *After 1–5* | | *360* | *528* | *296* |
| 6 | Sync handlers stay sync: `Matched.Handler` is the `RequestHandler` union, and the adapter calls a `Handler` without a `Task` | `Routes/Matching/RouteMatch.Matched.cs`, `App.Adapter.cs` | −88 | −88 | 0 |
| 7 | Walk the path as spans: no `Split`, literals looked up with `GetAlternateLookup<ReadOnlySpan<char>>`, and typed params parsed from the span (`ISpanParsable<T>`) | `Routes/Router.Match.cs`, `Routes/Templates/ParamType.cs` | −112 | −104 | −104 |
| 8 | Write bodies through `response.BodyWriter`: text and HTML encoded straight into the pipe, JSON serialised to it | `Replies/*.cs` | −40 | −56 | −56 |
| | *After 1–8* (30 November) | | *120* | *280* | *136* |
| 9 | `Req` carries the `Router`, for `req.Url` (#87) | `Req.cs` | +8 | +8 | 0 |
| 10 | Problems can carry extension members, and `[JsonExtensionData]` leaves `Problem` without a source-generated fast path (#82) | `Replies/Problem.cs` | 0 | 0 | +312 |
| 11 | Extension members move to `ProblemWithAdditional`, so a problem without any is written on the fast path again (#100) | `Replies/ProblemReply.cs` | 0 | 0 | −312 |
| | *After 1–11* (10 December, Windows) | | *128* | *288* | *136* |
| 12 | `Req.User`, which a hook can set (#104) | `Req.cs` | +8 | +8 | 0 |
| 13 | `Req` holds one reference to what every request shares: the logger, router and JSON options (#48) | `Req.cs`, `ReqShared.cs` | −16 | −16 | 0 |
| 14 | A route that captures nothing has one `Matched`, built at `Lock` (#48) | `Routes/Trie/NodeRoute.cs`, `Routes/Router.Match.cs` | −32 | −32 | 0 |
| 15 | Problems are written with a JSON writer each thread keeps (#48) | `Replies/ProblemReply.cs` | 0 | 0 | −136 |
| 16 | `RouteValuesDictionary` is a chain of values, not an `ImmutableDictionary`: −88 B per route value (#48) | `Domain/RouteValuesDictionary.cs` | 0 | 0 | 0 |
| | **Now** (18 December, Mac) | | **88** | **248** | **0** |

Changes 9, 10 and 12 came with features. A third, a `Some` allocated on every match (+24 B, #30), was Wrap boxing a struct in unoptimised (Tier-0) code, and went with Wrap 3.0.0-beta.3 (#100, [wrap#235](https://github.com/bfren/wrap/issues/235)). `Benchmark.Allocations` runs each piece for about a millisecond, so it mostly measures Tier-0 code: run it with `DOTNET_TieredCompilation=0` as well to see fully optimised figures. On 10 December every whole-request figure was the same both ways.

Shared headers and the closure-free adapter account for about two thirds of the saving. The reason for each change is in a comment on its code or its tests.

The rest of the routes, now:

| Request | Before 7–8 | After 1–8 | After 1–11 | Now |
| --- | --- | --- | --- | --- |
| `/hello/bob` | 488 | 328 | 336 | 240 |
| `/posts/42` | 648 | 440 | 448 | 352 |

### API changes

Changes 1–6 are internal. Changes 7 and 8 each changed a public API (Merlin was pre-release):

- `TryParseValue` takes a `ReadOnlySpan<char>`, and has moved to `Merlin.Domain`. `ParamType.Create<T>` and `ParamTypes.Add<T>` need `ISpanParsable<T>`. Every built-in type, and `string`, implements it.
- `Reply.WriteBodyAsync` takes the `HttpResponse` instead of a `Stream`, and a reply writes through `response.BodyWriter`. `Reply.WriteTextAsync` is a protected helper that encodes UTF-8 text into the pipe and flushes it.

## What is left

What `/plaintext` still allocates, from `Benchmark.Allocations`: `new Req` (48 B) and the handler's `TextReply` (40 B). Both are part of the request model, but replies are immutable, so a handler whose reply never changes can return the same one every time and save its 40 B. A route with params also allocates a `Matched` (32 B), and 40 B per route value as well as the value itself.

| Option | Saves (B per request) | Cost |
| --- | --- | --- |
| Reuse a JSON writer for `JsonReply`, as problems do (change 15) | 136 | A large body is held in memory whole before it is sent, and an `IAsyncEnumerable<T>` can't be written (`Replies/JsonReply.cs`) |
| Server GC as the default for apps, which on .NET 11 turns DATAS on by itself (`buildTransitive/Merlin.targets`) | No bytes (the same per request in both modes), and much less memory. On 9 December on 4-core Linux, with the app and `wrk` on separate cores, Merlin AOT used 30 MB under load against 265 MB with workstation GC (as in the earlier 256 MB run), and Merlin JIT 86 MB against 317 MB; on a Mac, 29 MB against 35 MB. Throughput was the same within noise (AOT 1–6% faster, JIT 2–4% slower) | Done (#67) |

A route value itself (the captured string, and a box for a typed value) has to be allocated. Making `Method` a struct would save nothing more now that standard methods are shared instances.

## End-to-end check

Total bytes per request under load, including the bytes that ASP.NET Core hosting allocates on its own: 1,560 B (JIT) and 1,728 B (AOT) for a single `app.Run` delegate. The hosting and ASP.NET figures were the same on both machines, so the before and after columns can be compared. On a 404 the comparison is not like for like: Merlin writes a problem body, where ASP.NET sends an empty response. "Now (JIT)" is from 18 December, one run per endpoint on a Mac; the ASP.NET and hosting figures measured with it were within 11 B of those here. The other figures are from 30 November, before changes 9–16, and weren't measured again.

| Endpoint | Merlin before (JIT) | Merlin after 1–8 (JIT) | Merlin now (JIT) | ASP.NET (JIT) | Merlin after 1–8 (AOT) | ASP.NET (AOT) |
| --- | --- | --- | --- | --- | --- | --- |
| `/plaintext` | 3,184 | 1,680 | 1,648 | 1,608 | 1,848 | 1,776 |
| `/json` | 3,352 | 1,840 | 1,808 | 1,752 | 2,008 | 1,920 |
| `/hello/{name}` | 3,400 | 1,888 | 1,800 | 1,768 | 2,056 | 1,936 |
| `/posts/{id:int}` | 3,560 | 2,000 | 1,912 | 1,896 | 2,168 | 2,064 |
| 404 | 3,624 | 1,696 | 1,560 | 1,800 | 1,864 | 1,968 |

Merlin is 88 B above hosting on `/plaintext`, where ASP.NET Minimal APIs are 48 B above it. Every AOT build, the hosting floor included, allocates 168 B more per request than its JIT build.

Throughput, median requests per second of three runs (1 January 2027, Mac, with ASP.NET Core's request log off for both):

| Endpoint | Merlin JIT | ASP.NET JIT | Merlin AOT | ASP.NET AOT |
| --- | --- | --- | --- | --- |
| `/plaintext` | 156k | 154k | 155k | 156k |
| `/json` | 155k | 155k | 154k | 154k |
| `/hello/bob` | 154k | 153k | 154k | 154k |
| `/posts/42` | 154k | 153k | 154k | 153k |
| 404 | 155k | 154k | 155k | 155k |
| Memory under load | 100 MB | 103 MB | 29 MB | 31 MB |

The two frameworks are level: no two medians for the same endpoint are more than 2% apart. On macOS nothing is pinned, so the app and `wrk` share every core, and these figures can't tell Merlin from ASP.NET. Fewer allocations should mean fewer garbage collections under heavier load, which needs a machine where the app and `wrk` run on separate cores (Linux with `taskset`) to show.

## ASP.NET Core's request log

The 1,560 B (JIT) or 1,728 B (AOT) of hosting in the figures above isn't the cost of Kestrel. If the log category `Microsoft.AspNetCore.Hosting.Diagnostics` is on at any level, ASP.NET Core makes an `Activity` and a log scope for every request, even when it logs nothing. Merlin turns the category off by default (#203), and [an app can turn it on](running.md#logging-every-request).

Total bytes per request under load on 22 December (Mac, .NET 11.0.1, one 2-second run per endpoint). With the category off, JIT and AOT are the same:

| Endpoint | Merlin | ASP.NET, category off | ASP.NET by default (JIT) | ASP.NET by default (AOT) |
| --- | --- | --- | --- | --- |
| `/plaintext` | 89 | 1 | 1,609 | 1,777 |
| `/json` | 249 | 161 | 1,753 | 1,921 |
| `/hello/bob` | 241 | 161 | 1,769 | 1,937 |
| `/posts/42` | 353 | 281 | 1,897 | 2,065 |
| 404 | 1 | 289 | 1,801 | 1,969 |

On 1 January 2027, with Wrap 3.0.0 and three 5-second runs per endpoint, every figure with the category off was 1 B lower, for JIT and AOT.

Compare Merlin with the "category off" column: the saving is a setting, which an ASP.NET app can use too. On that basis Merlin allocates 72–88 B more on a matched route, and 288 B less on a 404. Throughput didn't change measurably.

The benchmark scripts turn the category off for both apps, so that they compare the frameworks and not the setting. `HOSTING_LOG=Warning` turns it on for both, as it is by default in ASP.NET Core.

## How to reproduce

The benchmark is in `apps/Benchmark`. It needs `wrk`, and on Linux pins the app and `wrk` to separate cores with `taskset`. Run the two scripts one after the other: both use port 3000, unless `PORT` is set.

- `apps/Benchmark/allocations.sh` (about 6 minutes): bytes per request under load for Merlin, ASP.NET and a single `app.Run` delegate, then the per-step breakdown from `Benchmark.Allocations`, which calls `App.Adapter` itself for its whole-request rows.
- `apps/Benchmark/throughput.sh`: requests per second and p99, JIT and Native AOT, with a median table.
- `dotnet run --project apps/Benchmark/Benchmark.Allocations -c Release` runs the breakdown on its own, in seconds.

Machines:
- 29 November: a shared 4-core Linux VM (Ubuntu 24.04, .NET 11.0.100), with the server and `wrk` on 2 cores each.
- 30 November: an Apple M4 Pro with 12 cores (macOS, .NET 11.0.100). Cores can't be pinned there, so throughput differences under about 30% are noise. Allocation figures don't depend on core pinning and agree across both machines.
- 1 January 2027: the same Mac model (.NET 11.0.1).
