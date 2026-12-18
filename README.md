# merlin

## Garbage collection

An app that references Merlin gets server GC, as `Microsoft.NET.Sdk.Web` gives it, unless the app sets `ServerGarbageCollection` itself. On .NET 11 server GC also turns on DATAS, which keeps the heap small when the app is quiet. To leave the GC as the SDK sets it, add `<MerlinGcDefaults>false</MerlinGcDefaults>` to the app's project. Test projects that reference Merlin get server GC too.

## HTML templates

Merlin compiles `.plume` templates to C# when the app builds. They are strongly typed and work with native AOT, and a mistake in one is a build error at its line and column in the template.

Declare each template as a `partial` method returning `Html`. Its parameters are what the template can use:

```csharp
using Merlin.Plume;

namespace Blog.Views;

public sealed record class Post(string Title, DateOnly Date, bool IsPublished);

internal static partial class Views
{
    [Template("posts")]
    internal static partial Html Posts(string title, Post[] posts);

    [Template("post")]
    private static partial Html Item(Post post);

    [Template("layout")]
    private static partial Html Layout(string title, Html body);

    internal static Html PostsPage(string title, Post[] posts) =>
        Layout(title, Posts(title, posts));
}
```

`posts.plume`:

```html
<h1>{~ title ~}</h1>
<ul>
  {~# drafts are listed without their details ~}
  {~@ each post in posts ~}
    {~@ if post.IsPublished ~}
  {~ Item(post) ~}
    {~@ else ~}
  <li>Draft</li>
    {~@ /if ~}
  {~@ /each ~}
</ul>
```

`post.plume`:

```html
<li>{~ post.Title ~}, {~ post.Date:yyyy-MM-dd ~}</li>
```

`layout.plume`:

```html
<!DOCTYPE html>
<html>
<head><title>{~ title ~}</title></head>
<body>{~ body ~}</body>
</html>
```

Then use it in a handler, where `let` also turns an exception thrown by the template into a `Failure`:

```csharp
using Merlin.Plume.Extensions;

app.Router
    .Map("/posts/{title}")
        .Get(req => from title in req.Route<string>("title")
                    let page = Views.PostsPage(title, posts)
                    from reply in Reply.Html(page)
                    select reply);
```

For a template with one parameter, a chain is shorter: `req.Route<string>("name").Map(Views.Hello).Bind(Reply.Html)`.

### Syntax

| Tag | Meaning |
| --- | --- |
| `{~ post.Title ~}` | Write a value, encoded. The code is plain C#. |
| `{~ post.Date:yyyy-MM-dd ~}` | Write a value with a format. Values use `F.DisplayCulture`. |
| `{~ Item(post) ~}` | Write `Html`, such as another template, as it is. |
| `{~@ if x ~}`, `{~@ else if y ~}`, `{~@ else ~}`, `{~@ /if ~}` | Choose what to write. |
| `{~@ each x in items ~}`, `{~@ /each ~}` | Repeat for each item. |
| `{~# note ~}` | A comment, left out of the page. |

- A line with only a statement or a comment on it is removed. The `~` doesn't trim anything.
- The first `~}` always ends a tag. To write `{~` itself, use `{~ "{~" ~}`.
- A `Maybe<T>` has to be dealt with: use `{~ text.UnwrapOr("nothing") ~}`, or `{~@ if text is Some x ~}{~ x ~}{~@ /if ~}`. `is Some x` and `is not Some x` work in `if` and `else if`, and name the value without its type; C# itself needs `is Some<string>(var x)`. To only test it, use `is Some` or `is None`. Writing a `Maybe<T>` directly is a build error, and so is a `Result<T>`.
- A template has the usings of the C# file that declares it, plus `Wrap` and `Wrap.Extensions`.
- `H.Raw(html)` writes a string without encoding it, so only use it for HTML you trust. In C#, `H.Of($"<b>{name}</b>")` makes `Html` with its values encoded.
- Encoding doesn't make a URL safe: `href="{~ url ~}"` with a value from a user can still be a `javascript:` link, so check it first. Put values in quoted attributes, and not inside `<script>` or `<style>`.

### Where templates live

A path in `[Template]` starts from the folder of the C# file, and can leave out `.plume`. `[Template]` with no path means `index.plume`. To use another folder, put `[TemplateBase("../Templates")]` on the class; that path also starts from the folder of the C# file. `[TemplateBase]` with no path means the `Views` folder beside it.

### Editors

For VS Code, the [Merlin Plume](https://marketplace.visualstudio.com/items?itemName=bfren.merlin-plume) extension colours the tags, closes them, suggests the names a template can use, and adds snippets for `if` and `each`. Its source is in [`tools/vscode-plume`](tools/vscode-plume/README.md).

Without it, open `.plume` files as HTML by adding this to the settings:

```json
"files.associations": { "*.plume": "html" }
```
