# HTML templates

A template is a file of HTML with values and simple statements in it. Merlin turns each one into C# when you build, so a mistake in a template is a build error that shows its line.

## A first template

This example is a whole app that shows a list of posts. Templates end in `.plume`. Create a folder called `Views`, and put these three in it.

`Views/layout.plume`, the parts that every page shares:

```html
<!DOCTYPE html>
<html>
<head><title>{~ title ~}</title></head>
<body>
{~ body ~}
</body>
</html>
```

`Views/posts.plume`, the list:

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

`Views/post.plume`, one post in the list:

```html
<li>{~ post.Title ~}, {~ post.Date:yyyy-MM-dd ~}</li>
```

Then declare each template in C#, as a `partial` method that returns `Html`. Its parameters are the values that the template can use.

`Views/Views.cs`:

```csharp
using Merlin.Plume;

namespace MyApp;

internal sealed record class Post(string Title, DateOnly Date, bool IsPublished);

internal static partial class Views
{
    internal static Html PostsPage(string title, Post[] posts) =>
        Layout(title, Posts(title, posts));

    [Template("layout")]
    private static partial Html Layout(string title, Html body);

    [Template("posts")]
    private static partial Html Posts(string title, Post[] posts);

    [Template("post")]
    private static partial Html Item(Post post);
}
```

`PostsPage` is an ordinary method. It puts the list inside the layout, so a handler has one method to call.

In an app with several pages, you might prefer to keep these methods in a class of their own, such as `Pages`, so that `Views` only lists templates. The templates that `Pages` calls must then be `internal`, so the compiler no longer stops a handler from sending a page without its layout.

`Program.cs`:

```csharp
using Merlin;
using Merlin.Replies;
using MyApp;

var app = new App(args);

Post[] posts =
[
    new("Tea & cake", new(2026, 12, 19), true),
    new("Not ready", new(2026, 12, 20), false)
];

app.Router
    .Map("/")
        .Get(_ => Reply.Html(Views.PostsPage("My posts", posts)));

await app.RunAsync();
```

```bash
curl localhost:5000
# <!DOCTYPE html>
# <html>
# <head><title>My posts</title></head>
# <body>
# <h1>My posts</h1>
# <ul>
#   <li>Tea &amp; cake, 2026-12-19</li>
#
#   <li>Draft</li>
# </ul>
#
# </body>
# </html>
```

The `&` in the title is sent as `&amp;`, because values are encoded. The blank lines are the line breaks at the ends of `post.plume` and `posts.plume`.

In a handler with steps, call the template with `let`:

```csharp
app.Router
    .Map("/titled/{title}")
        .Get(req => from title in req.Route<string>("title")
                    let page = Views.PostsPage(title, posts)
                    from reply in Reply.Html(page)
                    select reply);
```

This one also needs `using Wrap.Linq;`.

## Syntax

| Tag | Meaning |
| --- | --- |
| `{~ post.Title ~}` | Write a value, encoded. The code is plain C#. |
| `{~ post.Date:yyyy-MM-dd ~}` | Write a value with a format. |
| `{~ Item(post) ~}` | Write `Html`, such as another template, as it is. |
| `{~@ if x ~}`, `{~@ else if y ~}`, `{~@ else ~}`, `{~@ /if ~}` | Choose what to write. |
| `{~@ each x in items ~}`, `{~@ /each ~}` | Repeat for each item. |
| `{~# note ~}` | A comment, left out of the page. |

Two things to know:

- A line with only a statement or a comment on it is left out of the page.
- The first `~}` always ends a tag. To write `{~` itself, use `{~ "{~" ~}`.

A template can use the namespaces that its C# file has `using` lines for, plus `Wrap` and `Wrap.Extensions`.

### Values that can be missing

A `Maybe<T>` might have no value, so writing one directly is a build error. Give a value to use instead, or test it first:

```html
<p>{~ subtitle.UnwrapOr("No subtitle") ~}</p>

{~@ if subtitle is Some text ~}
<h2>{~ text ~}</h2>
{~@ /if ~}
```

`is Some text` names the value, so you can use it inside the `if`. `is not Some text`, `is Some` and `is None` work too.

Writing a `Result<T>` directly is also a build error. Deal with a failure in the handler, before you call the template.

### Dates and numbers

Dates and numbers are written in the app's display culture, which is Wrap's `F.DisplayCulture`. To choose how one looks, give a format, as in `{~ post.Date:yyyy-MM-dd ~}`.

### Attributes that are only there sometimes

In HTML, `selected="False"` still means selected, so an attribute like that has to be left out when it doesn't apply. `H.Attr` writes an attribute only when it is needed:

```html
<option value="{~ choice ~}"{~ H.Attr("selected", choice == current) ~}>{~ choice ~}</option>
<input name="type"{~ H.Attr("hx-get", reload) ~}>
```

- With a `bool`, it writes the name on its own, or nothing for `false`.
- With a `Maybe<string>`, it writes the name and the encoded value in quotes, or nothing for `None`. A plain `string` is always written, even when it is empty.

`H.Attr` writes the space before the attribute, so don't leave one before the tag.

Some attributes, such as `aria-expanded`, need the text `true` or `false`. Don't give `H.Attr` a `bool` for those: write `aria-expanded="{~ isOpen ? "true" : "false" ~}"`.

## HTML in C#

For a small piece of HTML, you don't need a template. `H.Of` makes `Html` from a string, and encodes its values:

```csharp
internal static class Parts
{
    internal static Html Badge(string text) =>
        H.Of($"<span class=\"badge\">{text}</span>");
}
```

This needs `using Merlin.Plume;`. A template can write it with `{~ Parts.Badge("New") ~}`.

## Safety

Merlin encodes every value, so text from a user can't add HTML to the page. There are four things it can't do for you:

- **Links.** Encoding doesn't make an address safe. In `href="{~ url ~}"`, a value from a user could start with `javascript:`, so check it first.
- **Attributes, scripts and styles.** Put quotes around a value in an attribute, and don't write values inside `<script>` or `<style>`.
- **Attribute names.** `H.Attr` encodes the value but not the name, so a name must never come from a user.
- **`H.Raw(html)`** writes a string without encoding it. Only use it for HTML you trust.

## Where templates live

Merlin looks for a template in the same folder as the C# file that declares it:

| Attribute | File |
| --- | --- |
| `[Template("posts")]` | `posts.plume` |
| `[Template("blog/posts")]` | `posts.plume`, in the folder `blog` |
| `[Template]` | `index.plume` |

To keep templates in another folder, add `[TemplateBase("../Templates")]` to the class. That path also starts from the folder of the C# file. `[TemplateBase]` on its own means the folder `Views`.

The names of files and folders ignore case on every system, so `[Template("Posts")]` finds `posts.plume` on Linux too. Don't give two templates in a folder names that differ only by case, such as `posts.plume` and `Posts.plume`. Linux allows both files, but Merlin uses one of them for both names, without a warning.

## Editors

For VS Code, the [Merlin Plume](https://marketplace.visualstudio.com/items?itemName=bfren.merlin-plume) extension colours the tags, closes them, suggests the names a template can use, and adds snippets for `if` and `each`. Its source is in [`tools/vscode-plume`](../tools/vscode-plume/README.md).

Without it, open `.plume` files as HTML by adding this to the settings:

```json
"files.associations": { "*.plume": "html" }
```

Next: [Testing](testing.md).
