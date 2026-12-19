// After every build: the pages must run under the server's policy
//   default-src 'self'; img-src 'self' data:; style-src 'self' 'unsafe-inline'; script-src 'self'
// so no inline script, no inline event handler, and no script, style, font or image from another origin.
// Then the checks of bugs fixed once (checkPage).
import fs from 'node:fs';
import path from 'node:path';

const dist = path.resolve(process.argv[2] || 'dist');
const problems = [];
const walk = (dir) => fs.readdirSync(dir, { withFileTypes: true }).flatMap((e) => (e.isDirectory() ? walk(path.join(dir, e.name)) : [path.join(dir, e.name)]));
const files = walk(dist);
for (const file of files.filter((f) => f.endsWith('.html'))) {
  const html = fs.readFileSync(file, 'utf8');
  const rel = path.relative(dist, file);
  for (const m of html.matchAll(/<script\b([^>]*)>([\s\S]*?)<\/script>/gi)) {
    const attrs = m[1];
    const type = /type=["']?([^"'\s>]+)/i.exec(attrs)?.[1] || '';
    if (/\bsrc=/i.test(attrs)) {
      const src = /src=["']?([^"'\s>]+)/i.exec(attrs)[1];
      if (/^(https?:)?\/\//i.test(src)) problems.push(`${rel}: script from another origin: ${src}`);
      continue;
    }
    if (type === 'application/json' || type === 'application/ld+json') continue;
    if (m[2].trim()) problems.push(`${rel}: inline script (${m[2].trim().slice(0, 60)}…)`);
  }
  for (const m of html.matchAll(/\son[a-z]+=["']/gi)) problems.push(`${rel}: inline event handler near ${html.slice(m.index, m.index + 40)}`);
  for (const m of html.matchAll(/<(link|img|source|iframe)\b[^>]*(?:href|src|srcset)=["']((?:https?:)?\/\/[^"']+)/gi)) {
    if (m[1] === 'link' && !/rel=["']?(stylesheet|preload|icon|modulepreload)/i.test(m[0])) continue;
    problems.push(`${rel}: ${m[1]} from another origin: ${m[2]}`);
  }
  if (/(href|src|action|formaction)=["']?\s*javascript:/i.test(html)) problems.push(`${rel}: javascript: URL`);
  checkPage(rel, html);
}

// Bugs the site had once (audit of 29.11.2026), checked on the built pages so they stay fixed.
function checkPage(rel, html) {
  const attr = (tag, name) => new RegExp(`\\s${name}(?:=["']?([^"'\\s>]*))?`, 'i').exec(tag);
  // The router fetches a link it runs; pages it does not own (the hub's sign-in, cabinet, moderation, partner pages,
  // the schema) must load in full, or the glass pane is left over them.
  if (html.includes('astro-view-transitions-enabled')) {
    for (const [tag] of html.matchAll(/<a\b[^>]*>/gi)) {
      const href = attr(tag, 'href')?.[1] || '';
      if (/^\/(providers\/(login|cabinet|tab)\/|admin\/|p\/)|partner\.schema\.json$/.test(href) && !attr(tag, 'data-astro-reload')) {
        problems.push(`${rel}: a link the router would fetch, without data-astro-reload: ${href}`);
      }
    }
  }
  // Accounts from v1 sign in with an e-mail as the login: a login field must take more than 32 characters.
  for (const [tag] of html.matchAll(/<input\b[^>]*>/gi)) {
    if (!/autocomplete=["']?username|id=["']?mod-login/i.test(tag)) continue;
    const max = Number(attr(tag, 'maxlength')?.[1] || Infinity);
    if (max < 254) problems.push(`${rel}: a login field with maxlength="${max}"`);
  }
  const lang = /<html\b[^>]*\slang=["']?([a-z]+)/i.exec(html)?.[1];
  const locale = /<meta\s+property=["']og:locale["']\s+content=["']([^"']+)/i.exec(html)?.[1];
  if (lang && locale && !locale.toLowerCase().startsWith(`${lang.toLowerCase()}_`)) problems.push(`${rel}: og:locale ${locale} on a page in "${lang}"`);
  const menu = /<nav\b[^>]*\sid=["']?menu["'\s>][\s\S]*?<\/nav>/i.exec(html)?.[0];
  if (menu && !/data-nav-cabinet/.test(menu)) problems.push(`${rel}: the phone menu has no [data-nav-cabinet] link`);
}
for (const file of files.filter((f) => f.endsWith('.css'))) {
  const css = fs.readFileSync(file, 'utf8');
  for (const m of css.matchAll(/url\(\s*['"]?((?:https?:)?\/\/[^'")]+)/gi)) problems.push(`${path.relative(dist, file)}: url() from another origin: ${m[1]}`);
  for (const m of css.matchAll(/@import\s+(?:url\()?['"]?((?:https?:)?\/\/[^'")]+)/gi)) problems.push(`${path.relative(dist, file)}: @import from another origin: ${m[1]}`);
}
if (problems.length) {
  console.error(`check-build: ${problems.length} problem(s) (the site's CSP and the checks of fixed bugs):\n  ${problems.join('\n  ')}`);
  process.exit(1);
}
console.log(`check-build: ${files.filter((f) => f.endsWith('.html')).length} pages run under the CSP (no inline script, nothing from another origin) and pass the checks of fixed bugs.`);
