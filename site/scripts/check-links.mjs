// Before a deploy (needs the network, so it is not part of the build): every address that leaves the site in dist/
// must answer. Prints what does not. Examples in the provider guide (example.com and the like) are skipped.
//   node scripts/check-links.mjs
import fs from 'node:fs';
import path from 'node:path';

const dist = path.resolve(process.argv[2] || 'dist');
const walk = (dir) => fs.readdirSync(dir, { withFileTypes: true }).flatMap((e) => (e.isDirectory() ? walk(path.join(dir, e.name)) : [path.join(dir, e.name)]));
const SKIP = /(^|\.)(example|example\.com|kestrel\.example|localhost|angleford\.co|w3\.org|schema\.org|googleapis\.com)$|^127\.|^192\.168\./;
const where = new Map();
for (const f of walk(dist).filter((f) => f.endsWith('.html'))) {
  const html = fs.readFileSync(f, 'utf8');
  for (const m of html.matchAll(/\s(?:href|src)=["'](https?:\/\/[^"']+)["']/g)) {
    const url = m[1].replace(/&amp;/g, '&');
    let host;
    try { host = new URL(url).hostname; } catch { continue; }
    if (SKIP.test(host)) continue;
    if (!where.has(url)) where.set(url, new Set());
    where.get(url).add('/' + path.relative(dist, f).split(path.sep).join('/').replace(/index\.html$/, ''));
  }
}
const urls = [...where.keys()].sort();
const bad = [];
let done = 0;
async function check(url) {
  for (const method of ['HEAD', 'GET']) {
    try {
      const res = await fetch(url, { method, redirect: 'follow', headers: { 'User-Agent': 'Mozilla/5.0 (link check for v2pn.angleford.co)' }, signal: AbortSignal.timeout(20000) });
      if (res.ok) return;
      if (method === 'GET' || ![403, 405, 400, 404].includes(res.status)) { bad.push([url, `HTTP ${res.status}`]); return; }
    } catch (e) {
      if (method === 'GET') { bad.push([url, e.cause?.code || e.message]); return; }
    }
  }
}
const queue = [...urls];
await Promise.all(Array.from({ length: 8 }, async () => { while (queue.length) { await check(queue.shift()); done++; } }));
console.log(`check-links: ${urls.length} addresses checked`);
for (const [url, why] of bad) console.log(`  ${why}  ${url}\n      on ${[...where.get(url)].slice(0, 3).join(', ')}`);
process.exit(bad.length ? 1 : 0);
