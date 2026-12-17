# Merlin Plume for VS Code

Colours, closing tags and snippets for `.plume` files, the HTML templates of [Merlin](https://github.com/bfren/merlin). They open as HTML, so VS Code's HTML completion works in them too.

- **Colours:** the C# inside `{~ ~}` is coloured as C#, and `if`, `else`, `each … in` and the closing statements as keywords.
- **Closing tags:** typing `{~` adds `~}`.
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

- Typing `~}` yourself doubles it (`{~ name ~} ~}`), because VS Code doesn't skip over it as it does a closing `)`.
- `.plume` files use VS Code's HTML language, so the closing pairs work in every HTML file. `{`, `(`, `[` and quotes also close straight before a `<`, which they don't by default.
- A light theme without "Light" in its name gets the marker colour for dark themes.
- A format such as `yyyy-MM-dd` is coloured as if it were C#.
- There is no completion or go-to-definition for the C# inside tags.

## Building

In this folder, with [Node.js](https://nodejs.org) installed:

```bash
npx @vscode/vsce package
code --install-extension merlin-plume-0.1.0.vsix
```

## Releasing

The extension has its own version, in `package.json`, because the Marketplace doesn't take versions like `1.0.0-beta.1`. It isn't part of Merlin's GitHub releases, which publish the NuGet packages.

Raise the version, build the `.vsix`, and upload it to the `bfren` publisher on the [Marketplace](https://marketplace.visualstudio.com/manage).
