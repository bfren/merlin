// Merlin: VS Code extension
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

// Works out which names a template can use. It has no VS Code code, so that Node can test it, and reads the C# as text.

'use strict';

// a comment, a preprocessor line, or a string or character, whose last group is its closing quote
const literals = new RegExp([
  /\/\/.*/,
  /\/\*[^]*?(?:(\*\/)|(?![^]))/,
  /^[ \t]*#.*/,
  /("{3,})[^]*?(?:(\2)|(?![^]))/,
  /(?:@\$?|\$@)"(?:[^"]|"")*(?:(")|(?![^]))/,
  /"(?:\\.|[^"\\\n])*(")?/,
  /'(?:\\.|[^'\\\n])*(')?/
].map(x => x.source).join('|'), 'gm');

const name = String.raw`@?[\p{L}_][\p{L}\p{N}_]*`;
const wordStart = String.raw`(?<![\p{L}\p{N}_@.])`;
const wordEnd = String.raw`(?![\p{L}\p{N}_])`;

const regex = (source, flags = '') => new RegExp(source, `u${flags}`);

// the parts of a C# file that say which type a method is in
const structure = regex(String.raw`[[{};]|${wordStart}namespace\s+(?<space>[\p{L}\p{N}_@.\s]+?)\s*(?=[;{])|${wordStart}(?:class|struct|interface|record(?:\s+(?:class|struct))?)\s+(?!where${wordEnd})(?<type>${name})`, 'g');
const templateAttribute = regex(String.raw`(?:^|,)\s*(?:[\p{L}\p{N}_]+\s*:\s*(?!:))?(?:[\p{L}\p{N}_]+\s*(?:\.|::)\s*)*(?<kind>Template|TemplateBase)(?:Attribute)?\s*(?=\(|,|$)`, 'g');
const methodStart = regex(String.raw`(?<modifiers>(?:[a-z]+\s+)+)(?:[\p{L}\p{N}_]+\s*(?:\.|::)\s*)*Html\s+(?<name>${name})\s*(?=\()`, 'y');

const somePattern = regex(String.raw`${wordStart}is\s+(?<not>not\s+)?Some\s+(?!(?:and|or)${wordEnd})(?<name>${name})`, 'g');
const ifStart = regex(String.raw`^\s*(?:else\s+)?if${wordEnd}`);
const eachStart = regex(String.raw`^\s*each${wordEnd}(?<variables>[^]*?)${wordStart}in${wordEnd}`);

/**
 * Blank out comments and the contents of strings, keeping every position, so that what is left can be searched as code.
 * 'open' is whether the text ends inside one of them.
 */
function mask(text) {
  let open = false;
  const code = text.replace(literals, (...groups) => {
    const [match] = groups;
    const at = groups.findIndex(x => typeof x === 'number');
    const isString = /^[@$"']/.test(match);
    const isClosed = groups.slice(1, at).some((x, i) => x !== undefined && i !== 1);
    open = groups[at] + match.length === text.length && !isClosed && !/^[ \t]*#/.test(match);

    const blank = match.replace(/[^\n]/g, ' ');
    return isString && match.length > 1 ? `"${blank.slice(2)}${isClosed ? '"' : ' '}` : blank;
  });

  return { code, open };
}

/** Find the position of the bracket that closes the one at 'start', in code with no strings or comments, or -1. */
function closing(code, start) {
  let depth = 0;
  for (let i = start; i < code.length; i++) {
    if ('([{'.includes(code[i])) {
      depth++;
    } else if (')]}'.includes(code[i]) && --depth === 0) {
      return i;
    }
  }

  return -1;
}

/** Split code at each separator that isn't inside brackets. */
function split(code, separator) {
  const parts = [''];
  let depth = 0;
  for (const x of code) {
    depth += '([{<'.includes(x) ? 1 : ')]}>'.includes(x) ? -1 : 0;
    if (x === separator && depth === 0) {
      parts.push('');
    } else {
      parts[parts.length - 1] += x;
    }
  }

  return parts;
}

/** Read the path in an attribute's brackets: the default if there isn't one, or undefined if it isn't a plain string. */
function readPath(argument, byDefault) {
  const text = argument.trim().replace(/^path\s*:\s*/, '');
  if (text === '') {
    return byDefault;
  }

  const [, raw] = /^"""([^"\n]*)"""$/.exec(text) ?? [];
  const [, verbatim] = /^@"((?:[^"]|"")*)"$/.exec(text) ?? [];
  const [, regular] = /^"((?:\\.|[^"\\])*)"$/.exec(text) ?? [];
  return raw ?? verbatim?.replaceAll('""', '"') ?? regular?.replace(/\\(.)/g, '$1');
}

function readParameter(code) {
  const [declared] = split(code.trim().replace(/^(?:\[[^\]]*\]\s*)+/, ''), '=');
  const found = regex(String.raw`^(?:(?:this|params|scoped)\s+)*(?<type>[^]+?)\s*(?<name>${name})\s*$`).exec(declared);
  return found ? [{ name: found.groups.name, type: found.groups.type.replace(/\s+/g, ' ') }] : [];
}

// the method after a [Template], if it is one the generator accepts: 'static partial Html', and not generic
function readMethod(code, position) {
  const start = /(?:\s|\[[^\]]*\])*/y;
  start.lastIndex = position;
  start.exec(code);

  methodStart.lastIndex = start.lastIndex;
  const found = methodStart.exec(code);
  if (!found || !/\bstatic\b/.test(found.groups.modifiers) || !/\bpartial\b/.test(found.groups.modifiers)) {
    return [];
  }

  const open = methodStart.lastIndex;
  const close = closing(code, open);
  return close < 0 ? [] : [{
    name: found.groups.name,
    parameters: split(code.slice(open + 1, close), ',').flatMap(readParameter)
  }];
}

/** Find the [Template] methods and [TemplateBase] types in a C# file. */
function parse(path, text) {
  const { code } = mask(text);
  const methods = [];
  const bases = [];

  // the namespaces and types around the current position; a block of anything else has no name
  const scopes = [];
  let next;
  let folder;

  structure.lastIndex = 0;
  for (let found = structure.exec(code); found; found = structure.exec(code)) {
    const { space, type } = found.groups;
    if (space) {
      next = { name: space.replace(/\s/g, '') };
    } else if (type) {
      next = { name: type, isType: true };
      if (folder) {
        bases.push({ type: [...scopes, next].map(x => x.name).join('.'), path, folder: folder.path });
        folder = undefined;
      }
    } else if (found[0] === '{') {
      scopes.push(next ?? { name: '' });
      next = undefined;
    } else if (found[0] === '}') {
      scopes.pop();
    } else if (found[0] === ';') {
      // a namespace with no block lasts until the end of the file
      if (next && !next.isType) {
        scopes.push(next);
      }

      next = undefined;
    } else if ('{};]'.includes(code.slice(0, found.index).trimEnd().at(-1) ?? ';')) {
      const end = closing(code, found.index);
      if (end < 0) {
        break;
      }

      const attributes = code.slice(found.index + 1, end);
      for (const attribute of attributes.matchAll(templateAttribute)) {
        const open = found.index + 1 + attribute.index + attribute[0].length;
        const argument = code[open] === '(' ? text.slice(open + 1, closing(code, open)) : '';
        if (attribute.groups.kind === 'TemplateBase') {
          folder = { path: readPath(argument, 'Views') };
        } else {
          const file = readPath(argument, 'index');
          const types = scopes
            .map((x, i) => x.isType ? scopes.slice(0, i + 1).map(y => y.name).join('.') : undefined)
            .filter(x => x !== undefined)
            .reverse();
          methods.push(...readMethod(code, end + 1).map(x => ({ ...x, path, file, types })));
        }
      }

      structure.lastIndex = end + 1;
    }
  }

  return { methods, bases };
}

/** Use '/' in a path, and work out any '.', '..' and doubled '/' in it, as TemplatePath.Normalise does. */
function normalise(path) {
  const parts = [];
  for (const part of path.replaceAll('\\', '/').split('/')) {
    if (part === '..' && parts.some(x => x)) {
      parts.pop();
    } else if (part !== '.' && (part || parts.every(x => !x))) {
      parts.push(part);
    }
  }

  return parts.join('/');
}

/** Get the full path to a template, as TemplatePath.Resolve does, ready to compare: its case doesn't matter. */
function resolve(declaredIn, file) {
  const from = normalise(declaredIn);
  const path = normalise(from.slice(0, from.lastIndexOf('/') + 1) + file).toUpperCase();
  return path.endsWith('.PLUME') ? path : `${path}.PLUME`;
}

// Every path a method's template could have. The nearest type with a [TemplateBase] counts, whichever file it is in. Two
// projects can have a type with the same name, so if its own file has no [TemplateBase], each one found is tried.
function templates({ path, file, types }, bases) {
  const found = types.map(type => bases.filter(x => x.type === type)).find(x => x.length > 0) ?? [];
  const own = found.filter(x => x.path === path);
  const paths = found.length === 0 ? [{ path, file }] : (own.length > 0 ? own : found)
    .map(x => ({ path: x.path, file: x.folder === undefined || file === undefined ? undefined : `${x.folder}/${file}` }));

  return paths.filter(x => x.file !== undefined).map(x => resolve(x.path, x.file));
}

/** Get the tags up to a position, and the one it is inside, if any. */
function tagsBefore(text, offset) {
  const before = [];
  for (let open = text.indexOf('{~'); open >= 0 && open < offset; open = text.indexOf('{~', open)) {
    const inside = open + 2;
    const close = text.indexOf('~}', inside);
    const sigil = '@#'.includes(text[inside] ?? ' ') ? text[inside] : '';
    const start = inside + sigil.length;
    if (close < 0 || offset <= close) {
      return { before, current: offset < start ? undefined : { sigil, start } };
    }

    before.push({ sigil, code: text.slice(start, close) });
    open = close + 2;
  }

  return { before };
}

const somes = (code, not) => [...mask(code).code.matchAll(somePattern)]
  .filter(x => Boolean(x.groups.not) === not)
  .map(x => ({ name: x.groups.name, kind: 'variable', detail: 'is Some' }));

// 'post', or the names in '(key, value)'
const eachVariables = found => [...found.groups.variables.matchAll(regex(name, 'g'))]
  .filter(([x]) => x !== '_')
  .map(([x]) => ({ name: x, kind: 'variable', detail: 'each' }));

/**
 * Get the variables of the blocks that are open after some tags, the nearest first. 'is Some x' gives x to its own
 * branch, and 'is not Some x' gives it to the branches after that one.
 */
function blockVariables(tags) {
  const blocks = [];
  const close = keyword => {
    const at = blocks.findLastIndex(x => x.keyword === keyword);
    blocks.length = at < 0 ? blocks.length : at;
  };

  for (const { code } of tags.filter(x => x.sigil === '@')) {
    const each = eachStart.exec(code);
    const [keyword] = /^\/?[a-z]+(?:\s+if\b)?/.exec(code.trim()) ?? [''];
    const open = blocks.at(-1);

    if (keyword === 'each') {
      blocks.push({ keyword, variables: each ? eachVariables(each) : [], later: [] });
    } else if (keyword === 'if') {
      blocks.push({ keyword, variables: somes(code, false), later: somes(code, true) });
    } else if (keyword.startsWith('else') && open?.keyword === 'if') {
      open.variables = [...open.later, ...somes(code, false)];
      open.later = [...open.later, ...somes(code, true)];
    } else if (keyword.startsWith('/')) {
      close(keyword.slice(1));
    }
  }

  return blocks.reverse().flatMap(x => x.variables);
}

// whether a value's code has reached its format, such as 'post.Date:yyyy': a colon outside brackets that no '?' needs
function isFormat(code) {
  let depth = 0;
  let conditions = 0;
  for (const [x] of code.matchAll(/\?\?|\?\.|\?\[|::|[^]/g)) {
    depth += /[([{]$/.test(x) ? 1 : /^[)\]}]/.test(x) ? -1 : 0;
    if (depth === 0 && x === '?') {
      conditions++;
    } else if (depth === 0 && x === ':' && conditions-- === 0) {
      return true;
    }
  }

  return false;
}

/**
 * Get the C# before the cursor in a tag, if a name can go there: not after a dot, in a string or a format, in the
 * keyword of a block, straight after another name or value, or after a '~' that is probably the start of '~}'.
 */
function readCode({ sigil, start }, text, offset) {
  const { code, open } = mask(text.slice(start, offset));
  const isStatement = sigil === '@';
  const [keyword] = (isStatement ? ifStart.exec(code) ?? eachStart.exec(code) : undefined) ?? [''];
  if (open || sigil === '#' || (isStatement && keyword.length === 0)) {
    return undefined;
  }

  const inner = code.slice(keyword.length);
  const [word] = regex(String.raw`@?[\p{L}\p{N}_]*$`).exec(inner);
  const before = inner.slice(0, inner.length - word.length);
  const follows = (isStatement && before === '')
    || /(?<!\.)\.\s*$|::\s*$|~$/.test(before)
    || (regex(String.raw`(?:[\p{L}\p{N}_\]"]\s*|\)\s+)$`).test(before) && !regex(String.raw`${wordStart}(?:in|where|select|by|on|equals|await)\s+$`).test(before))
    || (!isStatement && isFormat(before));

  return follows ? undefined : { before: keyword + before, start: offset - word.length };
}

const signature = x => `(${x.parameters.map(y => `${y.type} ${y.name}`).join(', ')})`;

const distinct = items => [...new Set(items)];

// When methods share a template, each parameter says which have it if not all do, because using it breaks the others
function parameters(methods) {
  const all = methods.flatMap(method => method.parameters.map(x => ({ ...x, method })));
  return distinct(all.map(x => x.name)).map(x => {
    const having = all.filter(y => y.name === x);
    const only = having.length < methods.length ? ` (only in ${having.map(y => y.method.name + signature(y.method)).join(', ')})` : '';
    return { name: x, kind: 'parameter', detail: distinct(having.map(y => y.type)).join(' or ') + only };
  });
}

/**
 * Get the names to suggest at a position in a template.
 * @param text The template.
 * @param offset The position in it.
 * @param path Full path to the template.
 * @param files What parse returned for each C# file.
 * @returns The names, the nearest first, and where the word they replace starts.
 */
function complete(text, offset, path, files) {
  const { before, current } = tagsBefore(text, offset);
  const code = current ? readCode(current, text, offset) : undefined;
  if (!code) {
    return { start: offset, items: [] };
  }

  const bases = files.flatMap(x => x.bases);
  const methods = files.flatMap(x => x.methods);
  const template = normalise(path).toUpperCase();
  const own = methods.filter(x => templates(x, bases).includes(template));
  const others = methods.filter(x => !own.includes(x) && own.some(y => y.types[0] === x.types[0]));

  // the condition of an 'else if' is in the branch after the open one, as the tag will be once it is closed
  const tags = current.sigil === '@' && /^\s*else/.test(code.before) ? [...before, { sigil: '@', code: 'else' }] : before;

  const items = [
    ...(current.sigil === '@' ? [...somes(code.before, false), ...somes(code.before, true)] : []),
    ...blockVariables(tags),
    ...parameters(own),
    ...others.map(x => ({ name: x.name, kind: 'method', detail: signature(x) }))
  ];

  // a name once, but a method once for each overload
  const key = x => x.kind === 'method' ? x.name + x.detail : x.name;
  return { start: code.start, items: items.filter((x, i) => items.findIndex(y => key(y) === key(x)) === i) };
}

/**
 * Get how much to delete after a '~}' that was just typed. Typing '{~' adds a '~}', so typing another one closes the tag
 * and leaves the first behind.
 */
function extraClose(text, end) {
  const { current } = tagsBefore(text, end - 2);
  const [extra] = (current && text.slice(end - 2, end) === '~}' ? /^[ \t]*~\}/.exec(text.slice(end)) : undefined) ?? [''];
  return extra.length;
}

module.exports = { complete, extraClose, parse };
