// A provider with a tab of its own: the checks of the tab, its pack, what the index says of it, its page and the button.
import assert from 'node:assert/strict';
import crypto from 'node:crypto';
import fs from 'node:fs';
import path from 'node:path';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';
import { runInNewContext } from 'node:vm';
import { colors as C } from '../lib/colors.mjs';
import { isPublishedName } from '../lib/publish.mjs';
import { readTab } from '../lib/tab.mjs';
import { buildTabPage, buttonHtml, sizeText, tabPageColours } from '../lib/tab-page.mjs';
import { readZip } from '../lib/zip.mjs';
import { Client, makePng, packFolder, published, signIn, startHub } from './helpers.mjs';
import { DOMAINS, GOOD, PICTURES, konturFolder, konturTab, tabCases } from './tab-cases.mjs';

const sha = b => crypto.createHash('sha256').update(b).digest('hex');
const isPicture = name => PICTURES.includes(name);

/** A partner folder with the demo provider's tab, as tools/partner.cs packs it; <change>(pack) edits it, <files> are added. */
function kontur(env, change = () => {}, files = {}) {
  const folder = path.join(env.root, 'packs', 'kontur');
  fs.rmSync(folder, { recursive: true, force: true });
  fs.cpSync(fileURLToPath(konturFolder), folder, { recursive: true });
  packFolder(folder, change, files);
  return folder;
}

test('the tab is taken by the rules of V2pn, each mistake named by its place', () => {
  for (const { name, tab } of tabCases()) {
    let problem = '';
    try { readTab(tab, DOMAINS, isPicture); } catch (e) { problem = e.message; }
    assert.equal(problem === '', GOOD.has(name), `${name}: ${problem || 'taken'}`);
    assert.ok(!problem || problem.startsWith('tab.'), `${name}: ${problem}`);
  }
  assert.deepEqual(readTab(konturTab(), DOMAINS, isPicture), { screens: 5, accent: '#2F4DFF' });
  for (const none of [null, [], 'x', 5]) assert.throws(() => readTab(none, DOMAINS, isPicture), /tab is missing or not a set of fields/);
});

test('an imported provider with a tab: the pack, the index, the mark beside the packs, its page; a save in the cabinet keeps the tab', async () => {
  const env = await startHub();
  try {
    const hero = makePng(640, 360, [40, 60, 200]);
    const folder = kontur(env, p => { p.tab.pages[0].blocks.push({ id: 'p', kind: 'picture', w: 4, h: 3, src: 'hero.png' }); }, { 'hero.png': hero });
    env.hub.importPartner(folder);
    env.hub.publish('test');

    let pub = published(env);
    const entry = pub.index.partners[0];
    const mark = fs.readFileSync(new URL('mark.png', konturFolder));
    assert.deepEqual(Object.keys(entry), ['id', 'name', 'domains', 'grants', 'until', 'pack', 'tab']);
    assert.deepEqual(entry.tab, { screens: 5, accent: '#2F4DFF', mark: { file: 'mark-kontur.png', size: mark.length, sha256: sha(mark) } });
    assert.deepEqual(fs.readFileSync(path.join(pub.dir, 'mark-kontur.png')), mark);
    const zip = readZip(fs.readFileSync(path.join(pub.dir, entry.pack.file)));
    assert.deepEqual([...zip.keys()].sort(), ['hero.png', 'mark.png', 'partner.json']);
    const pack = JSON.parse(zip.get('partner.json'));
    assert.deepEqual(pack.tab, JSON.parse(fs.readFileSync(path.join(folder, 'partner.json'))).tab);
    assert.deepEqual(pack.theme, { palette: { brand: ['#2F4DFF'] } }, 'V2pn 1.8.1 and older go on dressing their window');
    const page = fs.readFileSync(path.join(env.config.publicDir, 'p', 'kontur', 'index.html'), 'utf8');
    assert.match(page, /Два шага, и «Контур» на этом компьютере/);
    assert.ok(!page.includes('window.css'), 'the light page, not the one with V2pn\'s window');

    // Its provider changes the name in the cabinet's form, which does not show the tab.
    const sub = 'https://sub.kontur.example/s/x';
    env.hub.runCheck = async () => ({ ok: true, findings: [] });
    const login = env.hub.auth.accountByLogin('kontur');
    const c = new Client(env.base);
    await signIn(c, 'kontur', env.hub.auth.resetPassword(login.id));
    const saved = await c.put('/api/partner', { name: 'Контур 2', brand: ['#2F4DFF'], subscription: sub, mark: sha(mark) });
    assert.equal(saved.status, 200, JSON.stringify(saved.data));
    assert.match(saved.data.partner.share.html, /\/p\/kontur\/#sub=/);
    pub = published(env);
    assert.equal(pub.index.partners[0].name, 'Контур 2');
    assert.equal(pub.index.partners[0].tab.screens, 5);

    // The tab's picture is in use: cleaning up leaves it. Uploads are a day old by then.
    env.hub.db.run('UPDATE uploads SET created_at = 0');
    env.hub.collectUploads();
    assert.ok(env.hub.readUpload(sha(hero)));
    assert.equal(env.hub.db.get('SELECT COUNT(*) AS n FROM uploads').n, 2);

    // A partner gone: its mark goes with its pack.
    env.hub.db.run("UPDATE partners SET state = 'pending'");
    env.hub.publish('test');
    assert.deepEqual(published(env).files.filter(f => /^(mark|partner)-/.test(f) && !f.startsWith('partner-index')), []);
  } finally {
    await env.close();
  }
});

test('an import refuses a tab V2pn would not show, a file that is no picture and two pictures under one name', async t => {
  const env = await startHub();
  t.after(() => env.close());
  const picture = src => p => { p.tab.pages[0].blocks.push({ id: 'p', kind: 'picture', w: 4, h: 3, src }); };
  const refused = (change, files, why) => assert.throws(() => { env.hub.importPartner(kontur(env, change, files)); env.hub.publish('test'); }, why);
  refused(p => { p.tab.links.pay = 'https://evil.example/'; }, {}, /tab\.links\.pay is not an https address on sub\.kontur\.example/);
  refused(picture('hero.png'), {}, /tab\.pages\[0\]\.blocks\[5\]\.src "hero\.png" is not a picture of the pack/);
  refused(picture('hero.png'), { 'hero.png': Buffer.from('<svg onload="alert(1)">') }, /hero\.png is not a picture/);
  refused(picture('hero.webp'), { 'hero.webp': makePng(64, 64) }, /the hub takes PNG pictures only/);
  // The mark under another name, and a block's picture named as the hub names the mark: the pack cannot hold both.
  refused(p => { p.brand.mark = 'sign.png'; picture('mark.png')(p); }, { 'sign.png': makePng(128, 128) }, /mark\.png has the name of another picture/);
  assert.equal(env.hub.db.get('SELECT COUNT(*) AS n FROM partners').n, 0);
});

test('names of a publication: marks are its own, nothing else is', () => {
  for (const name of ['mark-kontur.png', 'mark-a1.webp', 'partner-kontur.zip', 'partner-index.json']) assert.ok(isPublishedName(name), name);
  for (const name of ['mark-.png', 'mark-kontur.svg', 'mark-../x.png', 'mark-Kontur.png', 'kontur.png']) assert.ok(!isPublishedName(name), name);
});

test('the page of a tab: the words read on any colours', () => {
  const palette = ['#000000', '#FFFFFF', '#808080', '#2F4DFF', '#FFD84A', '#E6E9EC', '#12161A', '#C9184A'];
  for (const bg of palette) for (const card of palette) for (const ink of palette) {
    const c = tabPageColours({ colors: { bg, card, ink } });
    const worst = x => Math.min(C.contrast(C.parse(x), C.parse(bg)), C.contrast(C.parse(x), C.parse(card)));
    // Black on white and white on black at once has no readable ink: then the better of the two.
    const best = Math.max(worst('#0B0B0D'), worst('#FFFFFF'));
    for (const key of ['ink', 'soft']) assert.ok(worst(c[key]) >= Math.min(C.TEXT, best) - 0.01, `${key} ${c[key]} on ${bg} and ${card}`);
  }
});

test('the page\'s button: V2pn\'s link with the subscription, without one, and never with someone else\'s', () => {
  const name = 'A & B </script> "x"';
  const files = buildTabPage({ id: 'kontur', name, domains: ['sub.kontur.example', '*.wild.test'], tab: konturTab(), size: 73323,
    mark: null, cabinet: 'https://kontur.example/cabinet', origin: 'https://hub.test' });
  assert.deepEqual(files.map(f => f.name), ['index.html', 'page.js']);
  const html = files[0].content.toString();
  const data = /<script type="application\/json" id="page-data">([^]*?)<\/script>/.exec(html)[1];
  assert.equal(JSON.parse(data).name, name);
  assert.ok(!/\son\w+=/.test(html) && !html.includes(name), 'no inline handlers, the name escaped');

  const elements = new Map();
  const element = id => {
    if (!elements.has(id)) elements.set(id, { hidden: true, dataset: {}, classList: { add() {}, toggle() {} }, addEventListener() {}, setAttribute() {}, textContent: id === 'page-data' ? data : '' });
    return elements.get(id);
  };
  const document = { body: element('body'), documentElement: element('html'), getElementById: element, querySelector: () => null, querySelectorAll() { return []; } };
  const location = { hash: '', search: '', href: 'https://hub.test/p/kontur/' };
  let hashchange;
  const window = { addEventListener(event, listener) { if (event === 'hashchange') hashchange = listener; } };
  runInNewContext(files[1].content.toString(), { document, location, navigator: { userAgent: 'Windows NT 10.0', platform: 'Win32' }, window, URL, URLSearchParams, setTimeout() {} });
  const link = () => new URL(element('open').href).searchParams;
  assert.deepEqual([link().get('partner'), link().get('url'), element('bad').hidden], ['kontur', null, true]);
  for (const sub of ['https://sub.kontur.example/s/a?b=1&c=2', 'https://x.wild.test/s']) {
    location.hash = '#sub=' + encodeURIComponent(sub);
    hashchange();
    assert.deepEqual([link().get('partner'), link().get('url'), element('bad').hidden], ['kontur', sub, true]);
  }
  for (const sub of ['https://evil.example/s', 'http://sub.kontur.example/s', 'https://sub.kontur.example.evil.com/s', 'https://u:p@sub.kontur.example/s', 'x', '%']) {
    location.hash = '#sub=' + (sub === '%' ? '%41%' : encodeURIComponent(sub));
    hashchange();
    assert.deepEqual([link().get('url'), element('bad').hidden], [null, false], sub);
  }
});

test('the button for a provider\'s site is one link with nothing loaded; sizes are said as V2pn says them', () => {
  const html = buttonHtml({ origin: 'https://hub.test', id: 'kontur' });
  assert.match(html, /^<a href="https:\/\/hub\.test\/p\/kontur\/#sub=/);
  assert.ok(!/<script|<img|<link|url\(|\son\w+=/.test(html));
  assert.deepEqual([1, 73323, 1048575, 1048576, 2621440].map(n => sizeText(n)), ['1 КБ', '72 КБ', '1024 КБ', '1 МБ', '2,5 МБ']);
  assert.equal(sizeText(2621440, 'en'), '2.5 MB');
});
