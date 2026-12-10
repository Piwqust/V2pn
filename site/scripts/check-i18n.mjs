// Before every build: the languages of the site must agree.
//   - every dictionary (src/i18n/<lang>.ts) has exactly the keys of Russian, arrays as long, texts not empty, {names}
//     the same, and only the few HTML tags the pages may print;
//   - every language has the same documentation pages (src/docs/<lang>/<slug>.md) with the same order and the
//     front matter the pages need, and their links to other docs point at the same language.
// Exits 1 with the list of problems.
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';

const site = path.dirname(path.dirname(fileURLToPath(import.meta.url)));
const problems = [];
const fail = (msg) => problems.push(msg);

const locales = ['ru', 'en', 'zh', 'fr', 'id'];
const dicts = {};
for (const l of locales) dicts[l] = (await import(pathToFileURL(path.join(site, 'src/i18n', `${l}.ts`)).href))[l];

// Keys whose text may be empty in a language (the Russian page adds a note the others do not need).
const MAY_BE_EMPTY = new Set(['download.stepsNote']);
const TAGS = new Set(['kbd', 'a', 'code', 'em', 'strong']);

function walk(ref, got, where, lang) {
  if (typeof ref === 'string') {
    if (typeof got !== 'string') return fail(`${lang}: ${where} should be a string`);
    if (!got.trim() && ref.trim() && !MAY_BE_EMPTY.has(where)) fail(`${lang}: ${where} is empty`);
    const names = (s) => [...s.matchAll(/\{(\w+)\}/g)].map((m) => m[1]).sort().join(',');
    if (names(ref) !== names(got)) fail(`${lang}: ${where} has placeholders {${names(got)}}, Russian has {${names(ref)}}`);
    for (const m of got.matchAll(/<\/?([a-z0-9]+)/gi)) if (!TAGS.has(m[1].toLowerCase())) fail(`${lang}: ${where} uses <${m[1]}>`);
    return;
  }
  if (Array.isArray(ref)) {
    if (!Array.isArray(got)) return fail(`${lang}: ${where} should be a list`);
    if (got.length !== ref.length) fail(`${lang}: ${where} has ${got.length} items, Russian ${ref.length}`);
    ref.forEach((r, i) => got[i] !== undefined && walk(r, got[i], `${where}[${i}]`, lang));
    return;
  }
  if (ref && typeof ref === 'object') {
    if (!got || typeof got !== 'object') return fail(`${lang}: ${where} should be an object`);
    for (const k of Object.keys(ref)) {
      if (!(k in got)) fail(`${lang}: ${where ? where + '.' : ''}${k} is missing`);
      else walk(ref[k], got[k], where ? `${where}.${k}` : k, lang);
    }
    for (const k of Object.keys(got)) if (!(k in ref)) fail(`${lang}: ${where ? where + '.' : ''}${k} is not in Russian`);
  }
}
for (const l of locales.slice(1)) walk(dicts.ru, dicts[l], '', l);

// Providers page: Russian and English.
{
  const mod = await import(pathToFileURL(path.join(site, 'src/i18n/providers.ts')).href);
  walk(mod.providersRu, mod.providersEn, 'providers', 'en');
}

// Documentation.
const docsDir = path.join(site, 'src/docs');
const front = (file) => {
  const text = fs.readFileSync(file, 'utf8');
  const m = /^---\r?\n([\s\S]*?)\r?\n---/.exec(text);
  const data = {};
  if (m) for (const line of m[1].split(/\r?\n/)) { const kv = /^(\w+):\s*(.*)$/.exec(line); if (kv) data[kv[1]] = kv[2].trim(); }
  return { text, data, body: m ? text.slice(m[0].length) : text };
};
const slugs = (l) => fs.readdirSync(path.join(docsDir, l)).filter((f) => f.endsWith('.md')).map((f) => f.slice(0, -3)).sort();
const ruSlugs = slugs('ru');
for (const l of locales) {
  const have = slugs(l);
  for (const s of ruSlugs) if (!have.includes(s)) fail(`docs/${l}: ${s}.md is missing`);
  for (const s of have) if (!ruSlugs.includes(s)) fail(`docs/${l}: ${s}.md is not in Russian`);
  for (const s of have) {
    const { data, body } = front(path.join(docsDir, l, `${s}.md`));
    for (const k of ['title', 'description', 'order']) if (!data[k]) fail(`docs/${l}/${s}.md: no ${k} in the front matter`);
    if (/^"[\s\S]*[^\\]"[\s\S]*"$/.test(data.description || '') && !/^".*"$/.test(data.description)) fail(`docs/${l}/${s}.md: quotes inside the description`);
    if (l !== 'ru' && fs.existsSync(path.join(docsDir, 'ru', `${s}.md`))) {
      const ru = front(path.join(docsDir, 'ru', `${s}.md`)).data;
      if (data.order !== ru.order) fail(`docs/${l}/${s}.md: order ${data.order}, Russian ${ru.order}`);
    }
    // Links between docs: the same language's (Russian has no prefix).
    for (const m of body.matchAll(/\]\((\/[^)\s]*)\)/g)) {
      const href = m[1];
      const prefix = l === 'ru' ? '' : `/${l}`;
      if (/^\/(?:en|zh|fr|id)?\/?docs\//.test(href) || /^\/(?:en|zh|fr|id)\/docs\//.test(href)) {
        if (!href.startsWith(`${prefix}/docs/`)) fail(`docs/${l}/${s}.md: link ${href} leaves the language`);
        const slug = /\/docs\/([a-z]+)\/?/.exec(href)?.[1];
        if (slug && !ruSlugs.includes(slug)) fail(`docs/${l}/${s}.md: link ${href} leads to no page`);
      }
    }
    // The Russian-only words must not stay in a translation (quotes of buttons are allowed to be Cyrillic only in ru).
    // («Русский» is the name of a language the app offers.)
    if (l !== 'ru' && /[А-Яа-яЁё]{4,}/.test(body.replace(/`[^`]*`/g, '').replace(/Русский/g, ''))) fail(`docs/${l}/${s}.md: Cyrillic text left in the body`);
  }
}

if (problems.length) {
  console.error(`check-i18n: ${problems.length} problem(s)\n  ` + problems.join('\n  '));
  process.exit(1);
}
console.log(`check-i18n: ${locales.length} languages agree (${Object.keys(dicts.ru).length} sections, ${ruSlugs.length} doc pages each).`);
