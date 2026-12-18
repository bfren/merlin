// Merlin: VS Code extension
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

// Connects completion.js to VS Code.

'use strict';

const vscode = require('vscode');
const { complete, extraClose, parse } = require('./completion');

const templates = { pattern: '**/*.plume' };

const kinds = {
  method: vscode.CompletionItemKind.Method,
  parameter: vscode.CompletionItemKind.Variable,
  variable: vscode.CompletionItemKind.Variable
};

/** Keeps what the workspace's C# files say about templates, reading them all the first time it is needed. */
class CSharpFiles {
  #files = new Map();
  #loaded;

  constructor() {
    this.watcher = vscode.workspace.createFileSystemWatcher('**/*.cs');
    this.watcher.onDidCreate(x => this.#update(x));
    this.watcher.onDidChange(x => this.#update(x));
    this.watcher.onDidDelete(x => this.#files.delete(x.fsPath));
  }

  async get() {
    this.#loaded ??= this.#load();
    await this.#loaded;

    // an open file can have changes that haven't been saved
    const open = vscode.workspace.textDocuments
      .filter(x => x.languageId === 'csharp' && x.isDirty)
      .map(x => [x.uri.fsPath, parse(x.uri.fsPath, x.getText())]);
    return [...new Map([...this.#files, ...open]).values()];
  }

  async #load() {
    const found = await vscode.workspace.findFiles('**/*.cs', '**/{bin,obj,node_modules}/**');
    await Promise.all(found.map(x => this.#update(x)));
  }

  async #update(uri) {
    if (/[\\/](?:bin|obj|node_modules)[\\/]/.test(vscode.workspace.asRelativePath(uri))) {
      return;
    }

    // a file that has been deleted or can't be read has no templates to offer
    const text = await vscode.workspace.fs.readFile(uri).then(x => new TextDecoder().decode(x), () => '');
    if (text.includes('Template')) {
      this.#files.set(uri.fsPath, parse(uri.fsPath, text));
    } else {
      this.#files.delete(uri.fsPath);
    }
  }
}

async function provideCompletionItems(files, document, position) {
  const { start, items } = complete(document.getText(), document.offsetAt(position), document.uri.fsPath, await files.get());
  return items.map((x, i) => {
    const item = new vscode.CompletionItem({ label: x.name, description: x.detail }, kinds[x.kind]);
    item.range = new vscode.Range(document.positionAt(start), position);
    item.sortText = `0${String(i).padStart(4, '0')}`; // before what the HTML extension suggests
    return item;
  });
}

function deleteExtraClose({ document, contentChanges, reason }) {
  const editor = vscode.window.activeTextEditor;
  // shortcut: only with one cursor, because several would each move the others; handle them all if anyone asks
  if (reason !== undefined || contentChanges.length !== 1 || contentChanges[0].text !== '}'
    || !editor || editor.document !== document || vscode.languages.match(templates, document) === 0) {
    return;
  }

  const end = contentChanges[0].rangeOffset + 1;
  const length = extraClose(document.getText(), end);
  if (length > 0) {
    const extra = new vscode.Range(document.positionAt(end), document.positionAt(end + length));
    editor.edit(x => x.delete(extra), { undoStopBefore: false, undoStopAfter: false });
  }
}

function activate(context) {
  const files = new CSharpFiles();
  const provider = { provideCompletionItems: (document, position) => provideCompletionItems(files, document, position) };
  context.subscriptions.push(
    files.watcher,
    // VS Code doesn't suggest anything by itself inside an attribute's quotes, so ask for it where a name can start
    vscode.languages.registerCompletionItemProvider(templates, provider, '~', ' ', '('),
    vscode.workspace.onDidChangeTextDocument(deleteExtraClose));
}

module.exports = { activate };
