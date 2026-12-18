# Merlin Plume for VS Code

Colours, completion, closing tags and snippets for `.plume` files, the HTML templates of [Merlin](https://github.com/bfren/merlin). They open as HTML, so VS Code's HTML completion works in them too.

- **Colours:** the C# inside `{~ ~}` is coloured as C#, and `if`, `else`, `each … in` and the closing statements as keywords.
- **Completion:** inside a tag, it suggests the parameters of the template's `[Template]` method, the variables of the `each` and `is Some` blocks around the cursor, and the other templates in the class. When several methods share a template, it says which have a parameter that the others don't.
- **Closing tags:** typing `{~` adds `~}`, and typing `~}` yourself doesn't double it.
- **Snippets:** type `if`, `ifelse`, `ifsome` or `each` inside `{~@ ~}`.

The tag markers are orange. To change that, set your own colour:

```json
"editor.tokenColorCustomizations": {
  "textMateRules": [
    { "scope": "punctuation.section.embedded.plume", "settings": { "foreground": "#E0824A" } }
  ]
}
```

## Known limits

- With several cursors, typing `~}` yourself still doubles it (`{~ name ~} ~}`).
- `.plume` files use VS Code's HTML language, so the closing pairs work in every HTML file. `{`, `(`, `[` and quotes also close straight before a `<`, which they don't by default.
- A light theme without "Light" in its name gets the marker colour for dark themes.
- A format such as `yyyy-MM-dd` is coloured as if it were C#.
- Completion reads the C# files as text, so it finds only the ones in the open folder, and only a `[Template]` or `[TemplateBase]` path written as a plain string, not one built from a constant.
- There is no completion after a dot (`post.`), and no go-to-definition.

## Building

In this folder, with [Node.js](https://nodejs.org) installed:

```bash
npx @vscode/vsce package
code --install-extension merlin-plume-0.1.0.vsix
```

To run the tests of `completion.js`, which need no packages: `node --test`.

## Releasing

The extension has its own version, in `package.json`, because the Marketplace doesn't take versions like `1.0.0-beta.1`. It isn't part of Merlin's GitHub releases, which publish the NuGet packages.

Raise the version, build the `.vsix`, and upload it to the `bfren` publisher on the [Marketplace](https://marketplace.visualstudio.com/manage).
