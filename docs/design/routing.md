# Routing

Routes are registered fluently: map a template, then add a handler for each method, and chain the next template (see `apps/AppBasic`). Each template is parsed once into segments and stored in one trie per HTTP method, and matching walks the method's trie one path segment at a time. See `Routes/Router.cs` and the other files in `Routes/`.

**Templates.** Every parameter has the same shape, `{name}` or `{name:type}`: the name comes first, and what follows the colon says what it matches. An untyped parameter is a `string`. A catch-all is the special type `*` (`{path:*}`), allowed only as the last segment, and it captures the rest of the path as a string. A typed parameter in the last segment can be optional (`{id:int?}`). A template is literals, parameters and at most one catch-all (see `Routes/Templates/Template.cs` and `Routes/Templates/Segment.cs`).

**Typed parameters.** Each parameter's type is resolved when the route is registered, to a parser built from the type's static span-parsing method, so a segment is parsed in place, without a substring, and without reflection (generic calls are resolved at compile time, so this is AOT-safe). Values are parsed once, while matching, and stored typed. `string` can be parsed the same way, so untyped parameters need no special case. Merlin has a set of built-in types, each with a priority, and an app can register its own the same way; lower priorities are tried first. The name `*` is reserved: it marks a catch-all. See `Routes/Templates/ParamType.cs` and `Routes/Templates/ParamTypes.cs`.

**Handlers are checked against their templates when the app builds.** An analyzer in the package (`src/Merlin.Analyzers`) compares each `Route<T>` and `RouteOrNone<T>` call with the template its handler is mapped to ([#156](https://github.com/bfren/merlin/issues/156)). It reads the fluent API as it is written, so routes need no attributes or extra overloads. A false error would stop a correct app from building, so where it can't be sure it reports nothing, and the failures at request time stay. It can't load Merlin, so it has its own copies of the template rules and the built-in types, which tests compare with Merlin's. [Routing](../routing.md#routes-are-checked-when-the-app-builds) lists what it checks.

**Trie and nodes.** A trie is a tree where each step down is one path segment; shared prefixes are stored once. One root per method means the walk only ever sees routes for that method.

```mermaid
flowchart TD
  root(("GET root")) -->|"literal posts"| posts["/posts"]
  root -->|"literal about"| about["/about"]
  posts -->|"param {id}"| post["/posts/{id}"]
  post -->|"literal comments"| comments["/posts/{id}/comments"]
```

Each arrow is one segment, and each box is a node where a route ends. No route ends at the root, because `/` isn't mapped here.

Matching `/posts/42/comments` takes the literal `posts`, finds no literal `42` so takes the param child (capturing `id`), then the literal `comments`.

**Matching.** At each node the walk tries the literal child, then each parameter child in priority order (a parameter matches only if its value parses, and the parsed value is what is captured), then the catch-all, and backtracks when a branch dead-ends. When no route matches, the router looks for the path in the other methods' tries, so it can answer 405 with the methods that are allowed rather than 404. HEAD falls back to GET. See `Routes/Router.Match.cs`, `Routes/Matching/RouteMatch.cs` and `Match_Tests`.

**Rules**

- Precedence is structural: literal, then typed parameters by priority, then `string`, then catch-all. Registration order matters only to break a tie between sibling params whose types have the same priority.
- A value that doesn't parse means the route doesn't match: `/posts/abc` against `{id:int}` is a 404, not a 400. A path that doesn't parse isn't a resource.
- Parameters of different types can be siblings at one node (`{id:int}` beside `{slug}`); the same type with different names at one node is a conflict.
- Registration errors throw at startup: unbalanced braces, an unknown type, duplicate param names, a catch-all that isn't last, an optional parameter that isn't last or has no type, an optional catch-all, a duplicate method on a template, a sibling conflict, a reused route name, or a route added after the router is locked.
- Literal matching is case-insensitive; captured values are parsed with the invariant culture (see [Culture](README.md#culture)).
- Route names are unique per router and kept with their parsed template, so `Url` can build `/posts/42` from the name `post` and `id` 42.

**Groups and base path.** Routes can share a prefix through a group (`router.Group("/api")`, which nests), and every route shares the router's base path (`router.Base("/v1")`, default `/`). Both are joined to the template as text before it is parsed, so a grouped route is stored and matched exactly like the same template written out in full.

**Hooks.** A hook (`Hook`, a function from the next handler to the handler that runs in its place) wraps a route's handler, for auth, timing and other work around handlers. The router's hooks also wrap its 404 and 405 replies. `Use` attaches one to the router, a group or a route, and `Use<T>` makes one from a singleton. Each route's hooks are composed with its handler once, when the router is locked, so a request only runs the composed handler. Merlin's standard hooks are static members of `Hook`, e.g. `Hook.Timer()`. See `Domain/Hook.cs`, `Routes/Building/Hooks.cs`, `Extensions/HookExtensions/` and the `Use` methods.

Planned: #133.

## Decisions

- **Registration errors throw where they happen, one at a time, and aren't collected into a list for `RunAsync`** ([#53](https://github.com/bfren/merlin/issues/53)). The stack trace then points at the `Map` call that is wrong. One error causes others (a rejected template leaves its route out), so only the first in a list could be trusted. `Map` after `RunAsync` has to throw anyway, so a list would be a second mechanism.
- **An analyzer checks handlers against templates, not typed overloads such as `.Get<int>((req, id) => …)`** ([#54](https://github.com/bfren/merlin/issues/54)). The compiler sees a template only as a string, so overloads could compare the types only when the app starts, and would need a sync and an async form for every HTTP method and number of parameters.
