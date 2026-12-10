// The picture a link to the site shows in a chat or a search card (Open Graph, 1200×630): the top of the home page of
// each language, captured from the built site (run `npm run build` first). Writes static/share/<lang>.png; the build
// copies them to /share/<lang>.png. Run it again when the home page's first screen changes; the files are committed.
//   node scripts/make-share.mjs
import http from 'node:http';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { createRequire } from 'node:module';

const site = path.dirname(path.dirname(fileURLToPath(import.meta.url)));
const dist = path.join(site, 'dist');
const out = path.join(site, 'static', 'share');
const require = createRequire(import.meta.url);
const { chromium } = require('playwright');

const types = { '.html': 'text/html; charset=utf-8', '.js': 'text/javascript', '.css': 'text/css', '.svg': 'image/svg+xml', '.png': 'image/png', '.webp': 'image/webp', '.avif': 'image/avif', '.woff2': 'font/woff2', '.json': 'application/json' };
const server = http.createServer((req, res) => {
  const p = decodeURIComponent(new URL(req.url, 'http://x').pathname);
  let file = path.join(dist, p);
  if (fs.existsSync(file) && fs.statSync(file).isDirectory()) file = path.join(file, 'index.html');
  if (!fs.existsSync(file)) { res.writeHead(404); return res.end(); }
  res.writeHead(200, { 'Content-Type': types[path.extname(file)] || 'application/octet-stream' });
  fs.createReadStream(file).pipe(res);
});
await new Promise((resolve) => server.listen(0, '127.0.0.1', resolve));
const base = `http://127.0.0.1:${server.address().port}`;

fs.mkdirSync(out, { recursive: true });
const browser = await chromium.launch({ headless: true });
for (const [lang, route] of [['ru', '/'], ['en', '/en/'], ['zh', '/zh/'], ['fr', '/fr/'], ['id', '/id/']]) {
  const ctx = await browser.newContext({ viewport: { width: 1200, height: 630 }, deviceScaleFactor: 1, reducedMotion: 'reduce' });
  const page = await ctx.newPage();
  await page.goto(base + route, { waitUntil: 'networkidle' });
  await page.waitForTimeout(1800);
  await page.screenshot({ path: path.join(out, `${lang}.png`) });
  await ctx.close();
  console.log('share', lang, fs.statSync(path.join(out, `${lang}.png`)).size, 'bytes');
}
await browser.close();
server.close();
