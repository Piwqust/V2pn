// After every build: what search engines and readers of every language need from the pages in dist/.
//   - every indexable page: one <h1>, a title and a description of a sane length, <html lang> of its language, a
//     canonical that is its own address, Open Graph with the same address, valid JSON-LD, alt text on every picture;
//   - every language of a page points at the others (hreflang), reciprocally, with x-default, and every address it
//     names is a file that was built;
//   - the sitemap names exactly the indexable pages and nothing that is missing;
//   - every internal link resolves to a built file (or to a path the server answers itself: /r/, /p/, /releases/, /api/).
// Exits 1 with the list of problems.
import fs from 'node:fs';
import path from 'node:path';

const dist = path.resolve(process.argv[2] || 'dist');
const ORIGIN = 'https://v2pn.angleford.co';
const problems = [];
const fail = (page, msg) => problems.push(`${page}: ${msg}`);

const walk = (dir) => fs.readdirSync(dir, { withFileTypes: true }).flatMap((e) => (e.isDirectory() ? walk(path.join(dir, e.name)) : [path.join(dir, e.name)]));
const files = walk(dist);
const htmlFiles = files.filter((f) => f.endsWith('.html'));
const urlOf = (file) => {
  const rel = path.relative(dist, file).split(path.sep).join('/');
  if (rel === '404.html') return '/404.html';
  return '/' + rel.replace(/index\.html$/, '');
};
const fileFor = (urlPath) => {
  const clean = decodeURIComponent(urlPath.split('#')[0].split('?')[0]);
  const direct = path.join(dist, clean);
  if (fs.existsSync(direct) && fs.statSync(direct).isFile()) return direct;
  const index = path.join(dist, clean, 'index.html');
  return fs.existsSync(index) ? index : null;
};
// What the server (Caddy and the hub) answers by itself.
const SERVER = /^\/(r|p|releases|api|partners)(\/|$)/;

const langOfUrl = (u) => {
  if (u === '/providers/guide/en/') return 'en'; // the English provider guide lives at an older address
  const m = /^\/(en|zh|fr|id)(\/|$)/.exec(u);
  return m ? m[1] : 'ru';
};
const HTML_LANG = { ru: 'ru', en: 'en', zh: 'zh-Hans', fr: 'fr', id: 'id' };
const HREFLANG_OF = { ru: 'ru', en: 'en', zh: 'zh-Hans', fr: 'fr', id: 'id' };

const pages = new Map();
for (const f of htmlFiles) {
  const html = fs.readFileSync(f, 'utf8');
  const url = urlOf(f);
  const noindex = /<meta name="robots" content="noindex"/.test(html);
  pages.set(url, { file: f, html, url, noindex });
}

const attr = (tag, name) => new RegExp(`\\s${name}=["']([^"']*)["']`, 'i').exec(tag)?.[1];
const decode = (s) => s.replace(/&amp;/g, '&').replace(/&quot;/g, '"').replace(/&#39;/g, "'").replace(/&lt;/g, '<').replace(/&gt;/g, '>');

for (const page of pages.values()) {
  const { html, url, noindex } = page;
  const where = url;
  // Links: every internal one resolves (indexable or not).
  for (const m of html.matchAll(/<a\b[^>]*\shref=["'](\/[^"']*)["']/g)) {
    const href = decode(m[1]);
    if (href.startsWith('//')) continue;
    if (SERVER.test(href)) continue;
    if (!fileFor(href)) fail(where, `link ${href} leads to no built page`);
  }
  for (const m of html.matchAll(/<img\b[^>]*>/g)) if (!/\salt=/.test(m[0])) fail(where, 'an <img> without alt');

  if (noindex) continue;
  const lang = langOfUrl(url);
  const htmlLang = /<html\b[^>]*\slang=["']([^"']+)/i.exec(html)?.[1];
  if (htmlLang !== HTML_LANG[lang]) fail(where, `<html lang="${htmlLang}"> but the page is ${lang}`);

  const h1 = [...html.matchAll(/<h1\b/g)].length;
  if (h1 !== 1) fail(where, `${h1} <h1> (want 1)`);

  const title = decode(/<title>([^<]*)<\/title>/.exec(html)?.[1] ?? '');
  if (!title) fail(where, 'no <title>');
  else if (title.length > 72) fail(where, `title is ${title.length} characters: ${title}`);
  else if (title.length < (/[㐀-鿿]/.test(title) ? 6 : 12)) fail(where, `title is too short: ${title}`);

  const desc = decode(/<meta name="description" content="([^"]*)"/.exec(html)?.[1] ?? '');
  const cjk = /[㐀-鿿]/.test(desc);
  const min = cjk ? 30 : 60;
  if (!desc) fail(where, 'no meta description');
  else if (desc.length < min) fail(where, `description is ${desc.length} characters (want ${min}+): ${desc}`);
  else if (desc.length > (cjk ? 170 : 320)) fail(where, `description is ${desc.length} characters (want at most ${cjk ? 170 : 320})`);

  const canonical = /<link rel="canonical" href="([^"]*)"/.exec(html)?.[1];
  if (canonical !== ORIGIN + url) fail(where, `canonical ${canonical}, expected ${ORIGIN + url}`);

  const og = (p) => decode(new RegExp(`<meta property="${p}" content="([^"]*)"`).exec(html)?.[1] ?? '');
  for (const p of ['og:title', 'og:description', 'og:image', 'og:url', 'og:locale']) if (!og(p)) fail(where, `no ${p}`);
  if (og('og:url') && og('og:url') !== canonical) fail(where, 'og:url differs from the canonical');
  if (!/<meta name="twitter:card"/.test(html)) fail(where, 'no twitter:card');

  for (const m of html.matchAll(/<script type="application\/ld\+json">([\s\S]*?)<\/script>/g)) {
    try { JSON.parse(m[1]); } catch (e) { fail(where, `JSON-LD does not parse: ${e.message}`); }
  }

  // hreflang
  const alts = [...html.matchAll(/<link rel="alternate" hreflang="([^"]+)" href="([^"]+)"/g)].map((m) => ({ lang: m[1], href: m[2] }));
  if (alts.length) {
    const self = alts.find((a) => a.href === canonical);
    if (!self) fail(where, 'hreflang does not list the page itself');
    else if (self.lang !== HREFLANG_OF[lang]) fail(where, `the page lists itself as ${self.lang}, expected ${HREFLANG_OF[lang]}`);
    if (alts.length > 1 && !alts.some((a) => a.lang === 'x-default')) fail(where, 'no x-default');
    for (const a of alts) {
      if (!a.href.startsWith(ORIGIN)) { fail(where, `hreflang ${a.lang} leaves the site: ${a.href}`); continue; }
      const target = pages.get(a.href.slice(ORIGIN.length));
      if (!target) { fail(where, `hreflang ${a.lang} names ${a.href}, which was not built`); continue; }
      if (a.lang === 'x-default') continue;
      const back = [...target.html.matchAll(/<link rel="alternate" hreflang="([^"]+)" href="([^"]+)"/g)].some((m) => m[2] === canonical);
      if (!back) fail(where, `${a.href} does not point back (hreflang must be reciprocal)`);
    }
  }
}

// The version the pages print is the newest one of CHANGELOG.md (it once dropped out of every page unnoticed).
try {
  const version = /^## (\d+\.\d+\.\d+)\s*$/m.exec(fs.readFileSync(path.resolve(dist, '../../CHANGELOG.md'), 'utf8'))?.[1];
  if (version) {
    for (const u of ['/', '/en/', '/zh/', '/fr/', '/id/', '/download/', '/en/download/']) {
      if (!pages.get(u)?.html.includes(version)) fail(u, `does not print the version ${version}`);
    }
  }
} catch {
  // the build is not inside the repository: nothing to compare with
}

// The sitemap.
const sitemapFiles = files.filter((f) => /sitemap-\d+\.xml$/.test(f));
const listed = new Set();
for (const f of sitemapFiles) for (const m of fs.readFileSync(f, 'utf8').matchAll(/<loc>([^<]+)<\/loc>/g)) listed.add(m[1]);
for (const loc of listed) {
  if (!loc.startsWith(ORIGIN)) { fail('sitemap', `${loc} is not on the site`); continue; }
  const p = pages.get(loc.slice(ORIGIN.length));
  if (!p) fail('sitemap', `${loc} was not built`);
  else if (p.noindex) fail('sitemap', `${loc} is noindex`);
}
for (const p of pages.values()) if (!p.noindex && !listed.has(ORIGIN + p.url)) fail('sitemap', `${p.url} is indexable but not listed`);

if (problems.length) {
  console.error(`check-seo: ${problems.length} problem(s)\n  ` + problems.slice(0, 80).join('\n  ') + (problems.length > 80 ? `\n  … and ${problems.length - 80} more` : ''));
  process.exit(1);
}
const indexable = [...pages.values()].filter((p) => !p.noindex).length;
console.log(`check-seo: ${indexable} indexable pages (${pages.size - indexable} noindex), ${listed.size} in the sitemap; titles, descriptions, canonicals, hreflang pairs, structured data and links all hold.`);
