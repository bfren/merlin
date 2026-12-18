// Merlin: VS Code extension
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

'use strict';

const assert = require('node:assert/strict');
const { describe, it } = require('node:test');
const { complete, extraClose, parse } = require('../completion');

const views = methods => `using Merlin.Plume;\n\nnamespace App;\n\ninternal static partial class Views\n{\n${methods}\n}\n`;

const index = views('[Template] internal static partial Html Index(string title, Post[] posts, Maybe<int> total);');

// the cursor is at the '|' in the template
const suggest = (template, code = index, path = '/app/index.plume') => {
  const offset = template.indexOf('|');
  const files = Object.entries(typeof code === 'string' ? { '/app/Views.cs': code } : code).map(([x, text]) => parse(x, text));
  return complete(template.replace('|', ''), offset, path, files);
};

const names = (...args) => suggest(...args).items.map(x => x.name);
const details = (...args) => Object.fromEntries(suggest(...args).items.map(x => [x.name, x.detail]));

describe('Methods', () => {
  it('Offers parameters with their types', () => {
    assert.deepEqual(details('{~ |'), { title: 'string', posts: 'Post[]', total: 'Maybe<int>' });
  });

  for (const [declared, expected] of [
    ['string a, int b = 2, params int[] c', { a: 'string', b: 'int', c: 'int[]' }],
    ['this string a', { a: 'string' }],
    ['string @class', { '@class': 'string' }],
    ['[AllowNull] string? a', { a: 'string?' }],
    ['Dictionary<string, (int X, int Y)> a, string b = "x, y"', { a: 'Dictionary<string, (int X, int Y)>', b: 'string' }],
    ['string a, // the first, not the last\n  int /* b */ c', { a: 'string', c: 'int' }],
    ['', {}]
  ]) {
    it(`Reads (${declared})`, () => {
      assert.deepEqual(details('{~ |', views(`[Template] static partial Html Index(${declared});`)), expected);
    });
  }

  for (const declaration of [
    '[Template("index")] public static partial Html Index(int a);',
    '[Template("index.plume")] public static partial Html Index(int a);',
    '[Template(path: "INDEX")] public static partial Html Index(int a);',
    '[Template(@"..\\app\\index")] public static partial Html Index(int a);',
    '[Template("../app//./index")] public static partial Html Index(int a);',
    '[Merlin.Plume.TemplateAttribute] public static partial Merlin.Plume.Html Index(int a);',
    '[Obsolete("no [Template(\\"x\\")]"), Template]\n  [Other]\n  public static partial Html Index(int a);',
    '/// <summary>Ben\'s page</summary>\n#region Ben\'s\n[Template] public static partial Html Index(int a);\n#endregion',
    'private static string Quote(char x) => x == \'"\' ? "}" : """{ " }""";\n[Template] public static partial Html Index(int a);'
  ]) {
    it(`Finds ${declaration}`, () => {
      assert.deepEqual(names('{~ |', views(declaration)), ['a']);
    });
  }

  for (const declaration of [
    '[Template("other")] public static partial Html Index(int a);',
    '[Template(Pages + "index")] public static partial Html Index(int a);',
    '[Template] public static partial Html Index<T>(T a);',
    '[Template] public static Html Index(int a) => default;',
    '// [Template] public static partial Html Index(int a);',
    '[Other] public static partial Html Index(int a);'
  ]) {
    it(`Leaves out ${declaration}`, () => {
      assert.deepEqual(names('{~ |', views(declaration)), []);
    });
  }

  it('Says which methods have a parameter when not all that share the template do', () => {
    const code = views('[Template("index")] static partial Html A(int a, int b);\n[Template("index")] static partial Html B(string b, int c);');
    assert.deepEqual(details('{~ |', code), {
      a: 'int (only in A(int a, int b))',
      b: 'int or string',
      c: 'int (only in B(string b, int c))'
    });
  });

  it('Offers the other templates in the class, once for each overload', () => {
    const code = views(`
      [Template] static partial Html Index();
      [Template("row")] static partial Html Row(Item item);
      [Template("row")] static partial Html Row(Item item, int count);
      static partial class Nested { [Template("nested")] static partial Html Nested(); }`) +
      'static partial class Other { [Template("other")] static partial Html Other(); }';
    assert.deepEqual(suggest('{~ |', code).items, [
      { name: 'Row', kind: 'method', detail: '(Item item)' },
      { name: 'Row', kind: 'method', detail: '(Item item, int count)' }
    ]);
  });

  it('Offers the templates in another part of the class', () => {
    const row = views('[Template("row")] static partial Html Row();');
    assert.deepEqual(names('{~ |', { '/app/Views.cs': views('[Template] static partial Html Index();'), '/app/Views.Row.cs': row }), ['Row']);
  });

  it('Reads what it can of unfinished C#', () => {
    assert.deepEqual(names('{~ |', views('[Template] static partial Html Index(int a')), ['a']);
    assert.deepEqual(names('{~ |', 'static partial class A { [Template("index"'), []);
  });
});

describe('TemplateBase', () => {
  const type = (base, inner = '') => `namespace App\n{\n${base} static partial class Views { [Template] static partial Html Index(int a); ${inner} }\n}`;

  for (const [base, path] of [
    ['[TemplateBase]', '/app/Views/index.plume'],
    ['[TemplateBase("../Pages")]', '/Pages/index.plume'],
    ['[TemplateBase("Pages/")]', '/app/Pages/index.plume']
  ]) {
    it(`Starts from ${base}`, () => {
      assert.deepEqual(names('{~ |', type(base), path), ['a']);
      assert.deepEqual(names('{~ |', type(base)), []);
    });
  }

  it('Leaves out a folder that is not a plain string', () => {
    assert.deepEqual(names('{~ |', type('[TemplateBase(Folder)]')), []);
  });

  it('Counts from the file it is in, which can be another part of the type', () => {
    const code = { '/app/Views.cs': type(''), '/app/Other/Views.cs': 'namespace App; [TemplateBase] static partial class Views;' };
    assert.deepEqual(names('{~ |', code, '/app/Other/Views/index.plume'), ['a']);
  });

  it('Applies to nested types, unless they have their own', () => {
    const inner = `static partial class A { [Template("a")] static partial Html A(int b); }
      [TemplateBase("Own")] static partial class B { [Template("b")] static partial Html B(int c); }`;
    assert.deepEqual(names('{~ |', type('[TemplateBase]', inner), '/app/Views/a.plume'), ['b']);
    assert.deepEqual(names('{~ |', type('[TemplateBase]', inner), '/app/Own/b.plume'), ['c']);
  });

  it('Prefers the one in its own file to one in another project', () => {
    const code = { '/one/Views.cs': type('[TemplateBase("A")]'), '/two/Views.cs': type('[TemplateBase("B")]').replace('int a', 'int b') };
    const parameters = path => suggest('{~ |', code, path).items.filter(x => x.kind === 'parameter').map(x => x.name);
    assert.deepEqual(parameters('/one/A/index.plume'), ['a']);
    assert.deepEqual(parameters('/two/B/index.plume'), ['b']);
    assert.deepEqual(parameters('/one/B/index.plume'), []);
  });

  it('Compares Windows paths', () => {
    const code = { 'C:\\app\\Views.cs': type('[TemplateBase]') };
    assert.deepEqual(names('{~ |', code, 'c:\\app\\views\\index.plume'), ['a']);
  });
});

describe('Where', () => {
  for (const template of [
    '{~ | ~}', '{~|~}', '<p>{~ a ~}</p>{~ ti|', '{~ Row(|) ~}', '{~ a + | ~}', '{~ -| ~}', '{~ a ? b : | ~}', '{~ a ?? | ~}', '{~ items[1..| ~}',
    '{~ F(x: | ~}', '{~ "a: \\"b" + | ~}', '{~@ if | ~}', '{~@ if (| ~}', '{~@ if a && !| ~}', '{~@ each x in | ~}',
    '{~@ if a ~}{~@ else if | ~}', '{~ from x in | ~}'
  ]) {
    it(`Offers names in ${template}`, () => {
      assert.ok(names(template).includes('title'));
    });
  }

  for (const template of [
    '|', '<p>|</p>', '{~ a ~}|', '{|~ a ~}', '{~# | ~}', '{~|@ if a ~}', '{~@ | ~}', '{~@ if| ~}', '{~@ each | ~}', '{~@ each x i| ~}', '{~@ each x in| ~}',
    '{~@ else | ~}', '{~@ /if | ~}', '{~ post.| ~}', '{~ post.Ti| ~}', '{~ post?.| ~}', '{~ global::| ~}', '{~ "| ~}', '{~ "a\\"| ~}', '{~ a // | ~}',
    '{~ post.Date:| ~}', '{~ post.Date:yyyy| ~}', '{~ a ? b : c:| ~}', '{~ title | ~}', '{~ title ~| ~}', '{~ Row(a) | ~}', '{~@ if a is | ~}', '{~@ if a is Some | ~}', '{~@ if a is Some b| ~}'
  ]) {
    it(`Offers nothing in ${template}`, () => {
      assert.deepEqual(names(template), []);
    });
  }

  it('Replaces the word before the cursor', () => {
    assert.equal(suggest('{~ a + @ti|').start, 7);
  });
});

describe('Blocks', () => {
  const variables = template => suggest(template).items.filter(x => x.kind === 'variable').map(x => x.name);

  for (const [template, expected] of [
    ['{~@ each post in posts ~}{~ | ~}', ['post']],
    ['{~@ each post in | ~}', []],
    ['{~@ each post in posts ~}{~@ /each ~}{~ | ~}', []],
    ['{~@ each a in x ~}{~@ each b in a ~}{~ | ~}', ['b', 'a']],
    ['{~@ each a in x ~}{~@ each b in a ~}{~@ /each ~}{~ | ~}', ['a']],
    ['{~@ each (key, (_, b)) in x ~}{~ | ~}', ['key', 'b']],
    ['{~@ each ~}{~@ /each ~}{~ | ~}', []],
    ['{~@ each a in x ~}{~@ each ~}{~@ /each ~}{~ | ~}', ['a']],
    ['{~# {~@ each post in posts ~}{~ | ~}', []],
    ['{~@ if total is Some x ~}{~ | ~}', ['x']],
    ['{~@ if total is Some x && | ~}', ['x']],
    ['{~@ if total is Some && a ~}{~ | ~}', []],
    ['{~@ if total is Some and a ~}{~ | ~}', []],
    ['{~@ if a == "is Some x" ~}{~ | ~}', []],
    ['{~@ if a is Some x ~}{~@ else ~}{~ | ~}', []],
    ['{~@ if a is Some x ~}{~@ else if | ~}', []],
    ['{~@ if a is Some x ~}{~@ else if b is Some y ~}{~ | ~}', ['y']],
    ['{~@ if a is not Some x ~}{~ | ~}', []],
    ['{~@ if a is not Some x ~}{~@ else if | ~}', ['x']],
    ['{~@ if a is not Some x ~}{~@ else ~}{~ | ~}', ['x']],
    ['{~@ if a is Some x ~}{~@ each b in x ~}{~@ /if ~}{~ | ~}', []]
  ]) {
    it(`Offers [${expected}] in ${template}`, () => {
      assert.deepEqual(variables(template), expected);
    });
  }
});

describe('Extra close', () => {
  for (const [template, expected] of [
    ['{~ name ~}| ~}', 3],
    ['{~ name~}|~}', 2],
    ['{~@ if a ~}| ~}{~@ /if ~}', 3],
    ['{~# note ~}| ~}', 3],
    ['{~ name ~}| <p>', 0],
    ['{~ name ~}| {~ other ~}', 0],
    ['{~ name ~}|\n~}', 0],
    ['name ~}| ~}', 0],
    ['{~ a ~} ~}| ~}', 0],
    ['{~ new { }| ~}', 0],
    ['{~}|~}', 0]
  ]) {
    it(`Deletes ${expected} after the cursor in ${JSON.stringify(template)}`, () => {
      assert.equal(extraClose(template.replace('|', ''), template.indexOf('|')), expected);
    });
  }
});
