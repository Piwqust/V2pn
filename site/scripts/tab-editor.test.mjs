// The tab editor's parts that need no page: V2pn's grid, the colours, the list of blocks, the templates, the changes a
// person makes, the steps back, the advice, and how a provider's servers are read. node --test scripts/
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';
import { ICONS, KINDS, TAPS as HUB_TAPS, readTab } from '../../hub/lib/tab.mjs';
import { tabProblems } from '../../hub/lib/tab-check.mjs';
import { BLOCKS, TAPS, TONES, esc, leastOf, lookOf, rowsOf } from '../src/app/tab/blocks.js';
import { drawingOf, signChart, toSigns } from '../src/app/tab/ascii.js';
import { hasIcon } from '../src/app/tab/icons.js';
import { acrossOf, boxes, place } from '../src/app/tab/layout.js';
import { PAGE_ICONS, Steps, addPage, cell, complete, fromTemplate, newBlock, readRows, review, setLook, shift, sized, tidy, weight, writeRows } from '../src/app/tab/model.js';
import { contrast, paintOf } from '../src/app/tab/paint.js';
import { tileUnder } from '../src/app/tab/pictures.js';
import { CASES, instead, notice, serversOf, stateOf } from '../src/app/tab/sample.js';
import { Saver } from '../src/app/tab/saver.js';
import { TEMPLATES } from '../src/app/tab/templates.js';

const site = path.dirname(path.dirname(fileURLToPath(import.meta.url)));
const DOMAINS = ['sub.kontur.example'];
const LINKS = { cabinet: 'https://kontur.example/', support: 'https://t.me/kontur' };
const start = (i = 0) => fromTemplate(TEMPLATES[i].tab, { brand: ['#1F8A5B', '#FFCB2E'], links: LINKS });

test('the editor knows every block, look, icon and request V2pn knows, and nothing else', () => {
  assert.deepEqual(Object.keys(BLOCKS).sort(), Object.keys(KINDS).sort());
  for (const [kind, looks] of Object.entries(KINDS)) assert.deepEqual(Object.keys(BLOCKS[kind].looks ?? {}), [...looks], kind);
  assert.deepEqual(Object.keys(TAPS).sort(), [...HUB_TAPS].sort());
  assert.deepEqual(Object.keys(TONES), ['card', 'ink', 'accent', 'extra', 'none']);
  for (const name of Object.keys(PAGE_ICONS)) assert.ok(ICONS.includes(name) && hasIcon(name), name);
  for (const name of ICONS) assert.ok(hasIcon(name), name);
});

test('tiles stand where V2pn puts them: in order, each in the first free place', () => {
  const at = place([{ w: 4, h: 2 }, { w: 8, h: 4 }, { w: 4, h: 2 }, { w: 12, h: 1 }]);
  assert.deepEqual(at.map((p) => [p.x, p.y]), [[0, 0], [4, 0], [0, 2], [0, 4]]);
  assert.deepEqual([acrossOf(1084), acrossOf(799), acrossOf(519)], [12, 2, 1]);
  // Two small tiles share a row in a narrow window, a third one takes it all.
  assert.deepEqual(place([{ w: 3, h: 2 }, { w: 3, h: 3 }, { w: 4, h: 1 }], 2).map((p) => [p.x, p.y, p.w, p.h]), [[0, 0, 6, 3], [6, 0, 6, 3], [0, 3, 12, 2]]);
  const { boxes: list, bottom } = boxes([{ w: 12, h: 8 }], 1000, 700, 10);
  assert.ok(Math.abs(list[0].h + 20 - 700) < 1 && Math.abs(bottom - 700) < 1, 'eight rows fill the window');
});

test('every template is a tab V2pn takes, in the provider\'s own colours and with nobody else\'s links', () => {
  TEMPLATES.forEach((t, i) => {
    const tab = start(i);
    assert.deepEqual(tabProblems(tab, DOMAINS, () => false), [], t.id);
    readTab(tab, DOMAINS, () => false);
    assert.equal(tab.look.colors.accent, '#1F8A5B');
    assert.deepEqual(tab.links, LINKS);
    for (const page of tab.pages) for (const b of page.blocks) { const [w, h] = leastOf(b); assert.ok(b.w >= w && b.h >= h, `${t.id}/${page.id}/${b.id} ${lookOf(b)}`); }
  });
  assert.deepEqual(fromTemplate(TEMPLATES[0].tab, {}).links, {});
});

const pause = (ms) => new Promise((go) => { setTimeout(go, ms); });

/** A hub with one tab and a page that types into it: every request takes <ms> and needs the revision the hub has. */
function desk({ ms = 20, delay = 5 } = {}) {
  const hub = { rev: 0, draft: null, published: null }, page = { rev: 0, text: '', clashes: 0 };
  const ask = async (rev, act) => {
    await pause(ms);
    if (rev !== hub.rev) throw Object.assign(new Error('conflict'), { code: 'conflict' });
    act();
    return { rev: ++hub.rev };
  };
  const saver = new Saver({
    delay, retry: 10,
    send: async () => { const { text } = page; page.rev = (await ask(page.rev, () => { hub.draft = text; })).rev; },
    failed: (e) => { if (e.code === 'conflict') page.clashes++; return e.code === 'conflict'; },
  });
  const type = (text) => { page.text = text; saver.later(); };
  const publish = async () => {
    assert.ok(await saver.now());
    await saver.alone(async () => { page.rev = (await ask(page.rev, () => { hub.published = hub.draft; hub.draft = null; })).rev; });
  };
  return { hub, page, saver, type, publish };
}

test('what is typed while the tab is being published is saved after it, without a conflict with itself', async () => {
  for (const ms of [5, 60]) {
    const { hub, page, saver, type, publish } = desk({ ms });
    type('one');
    const out = publish();
    await pause(ms * 1.5);
    type('two');
    await out;
    assert.equal(hub.published, 'one');
    await pause(ms * 2 + 60);
    assert.deepEqual([hub.draft, page.clashes, saver.dirty, saver.stuck], ['two', 0, false, false], `answers in ${ms} ms`);
  }
});

test('a press of "publish" while a save is under way and another one waits sends the newest text', async () => {
  const { hub, page, type, publish } = desk({ ms: 40 });
  type('one');
  await pause(15);
  type('two');
  await pause(10);
  await publish();
  assert.deepEqual([hub.published, hub.draft, page.clashes], ['two', null, 0]);
});

test('a save that failed is tried again; a conflict stops until the person decides; going back leaves nothing to send', async () => {
  const { hub, saver, type } = desk({ ms: 1 });
  const { send } = saver;
  let down = 2;
  saver.send = () => (down-- > 0 ? Promise.reject(new Error('offline')) : send());
  type('kept');
  assert.equal(await saver.now(), false);
  assert.ok(saver.dirty && !saver.stuck);
  await pause(80);
  assert.deepEqual([hub.draft, saver.dirty], ['kept', false]);
  hub.rev = 9;
  type('mine');
  assert.equal(await saver.now(), false);
  assert.ok(saver.dirty && saver.stuck);
  saver.clean();
  saver.stuck = false;
  await pause(30);
  assert.deepEqual([hub.draft, await saver.now()], ['kept', true]);
});

test('text reads on every ground, whatever five colours are picked', () => {
  for (const colors of [{ bg: '#FFFFFF', card: '#FFFFFF', ink: '#FFFFFF', accent: '#FFFF00', extra: '#777777' }, { bg: '#000000', card: '#101010', ink: '#202020', accent: '#0000FF', extra: '#7F7F7F' }]) {
    const { fills } = paintOf({ colors, radius: 0, gap: 0 });
    for (const [k, f] of Object.entries(fills)) assert.ok(contrast(f.ink, f.ground) >= 4.45 && contrast(f.muted, f.ground) >= 4.45 && contrast(f.onAccent, f.accent) >= 4.45, `${k} ${JSON.stringify(f)}`);
  }
});

test('every block draws itself at its least size, in every look and moment, with a person\'s words escaped', () => {
  const world = { countries: {}, cities: [] };
  for (const [kind, about] of Object.entries(BLOCKS)) {
    for (const look of Object.keys(about.looks ?? { '': 1 })) {
      const tab = start();
      const b = { ...newBlock([], kind), ...(look ? { look } : {}), title: '<img src=x onerror=alert(1)>', items: '<b>a</b> | <i>b</i> | <u>c</u> | d', body: '<script>x</script>', note: '"<' };
      const paint = paintOf(tab.look);
      for (const kase of Object.keys(CASES)) {
        for (const phase of ['off', 'wait', 'on']) {
          const servers = serversOf(null, world);
          const s = { state: stateOf(kase, tab.links, phase === 'on'), phase, works: phase === 'on', servers, server: servers[0], hasServers: true, name: '<x>', q: '', filter: 'all', fav: new Set(), opts: new Set(), faq: 0, tariff: 0, task: null, diag: 2, usage: new Array(14).fill(1), picture: () => null };
          const [w, h] = leastOf(b);
          const html = BLOCKS[kind].draw({ b, w: w * 70, h: h * 60, pad: 18, tab, paint, f: paint.fills.card, s });
          assert.ok(html.length > 20 && !/undefined|NaN|<script|<img src=x|<b>a|<x>/.test(html), `${kind}/${look}/${kase}/${phase}: ${html}`);
        }
      }
    }
  }
  assert.equal(esc('<a href="x">\'&'), '&lt;a href=&quot;x&quot;&gt;&#39;&amp;');
});

test('a drawing of characters: whole in its tile, lamps only where something is drawn, the tab asks for the V2pn that knows it', () => {
  const { rows, cols, high } = drawingOf({ art: ' /\\\n/##\\', lit: '1111\n011' }, 240, 400);
  assert.deepEqual([cols, high], [4, 22]);
  assert.deepEqual(rows, [[{ text: ' ', lit: false }, { text: '/\\', lit: true }], [{ text: '/', lit: false }, { text: '##', lit: true }, { text: '\\', lit: false }]]);
  assert.equal(drawingOf({ art: '#'.repeat(100) }, 300, 400).high, 5);
  const tab = start(3);
  assert.equal(tidy({ data: tab, pictures: {} }).data.v, 1);
  tab.pages[0].blocks.push(newBlock(tab.pages[0].blocks, 'ascii'));
  const { data } = tidy({ data: tab, pictures: {} });
  assert.equal(data.v, 2);
  assert.deepEqual(tabProblems(data, DOMAINS, () => false), []);
  readTab(data, DOMAINS, () => false);
  // In a narrow window a drawing does not take the whole height.
  assert.deepEqual(place([{ kind: 'ascii', w: 5, h: 8 }, { kind: 'text', w: 7, h: 2 }], 1).map((p) => p.y), [0, 4]);
});

test('a picture becomes a drawing: edges by their direction, fills, colour as lamps, nothing from an empty one', () => {
  const width = 120, height = 100, data = new Uint8ClampedArray(width * height * 4).fill(255);
  const paint = (x, y, rgb) => { for (let k = 0; k < 3; k++) data[(y * width + x) * 4 + k] = rgb[k]; };
  assert.equal(toSigns({ data, width, height }, 20), null);
  for (let y = 10; y < 90; y++) for (let x = 10; x < 110; x++) paint(x, y, y > 40 && y < 60 && x > 50 && x < 70 ? [255, 120, 40] : [20, 20, 20]);
  const { art, lit } = toSigns({ data, width, height }, 20), lines = art.split('\n');
  assert.deepEqual([lines.length, lines[0].length], [10, 20]);
  assert.ok(lines.every((l) => /^#+$/.test(l)), art);
  assert.deepEqual(lit.split('\n').slice(4, 6), ['00000000' + '1111', '00000000' + '1111']);
  // A slope is drawn as one.
  for (let y = 0; y < height; y++) for (let x = 0; x < width; x++) paint(x, y, Math.abs(x - y - 5) < 5 ? [0, 0, 0] : [255, 255, 255]);
  assert.ok((toSigns({ data, width, height }, 24).art.match(/\\/g) ?? []).length >= 8);
  assert.ok(toSigns({ data, width, height }, 999).art.split('\n').length <= 60);
});

test('a cut-out logo gets the ground V2pn gives it, one with its own ground does not', () => {
  const logo = (glyph, corner) => { const data = new Uint8ClampedArray(8 * 8 * 4); for (let i = 0; i < 64; i++) { const inside = i > 20 && i < 44; data.set(inside ? [...glyph, 255] : [0, 0, 0, corner], i * 4); } return tileUnder({ data, width: 8, height: 8 }); };
  assert.deepEqual([logo([250, 250, 248], 0), logo([20, 20, 20], 0), logo([128, 128, 128], 0), logo([250, 250, 248], 255)], ['#18181B', '#F2F2F4', null, null]);
});

test('the graph in characters: the slope, the fill under it, nothing before the first measurement', () => {
  const { line, under } = signChart([NaN, NaN, 0, 0, 10, 10, 10, 0, 0], 9, 4, 1);
  assert.deepEqual([line.length, line[0].length], [4, 9]);
  assert.ok(line.every((l) => l.startsWith('  ')) && line.join('').includes('/') && line.join('').includes('\\') && under.join('').includes('#'));
  assert.equal(signChart(new Array(9).fill(NaN), 9, 4, 1), null);
});

test('rows of a list: an empty one stays while it is typed into, bars and line breaks never split a cell', () => {
  assert.deepEqual(readRows('Месяц | 249 ₽\n | ', 3), [['Месяц', '249 ₽', ''], ['', '', '']]);
  assert.equal(cell('a | b\r\nc'), 'a / b c');
  assert.equal(writeRows([['Месяц', '249 | ₽', ''], ['', '', '']]), 'Месяц | 249 / ₽\n');
  assert.deepEqual(readRows(writeRows([['a', '', 'c'], ['', 'b', '']]), 3), [['a', '', 'c'], ['', 'b', '']]);
  assert.deepEqual(rowsOf(' | x\na | b'), [['a', 'b']]);
});

test('changes: blocks, screens, sizes, order', () => {
  const tab = start(3), list = tab.pages[0].blocks;
  const b = newBlock(list, 'servers');
  assert.ok(!list.some((x) => x.id === b.id) && b.look === 'table');
  assert.deepEqual(sized({ kind: 'connect', look: 'round', w: 4, h: 6 }, 1, 1), [3, 4], 'never so small that its words are lost');
  assert.deepEqual(sized({ kind: 'connect', look: 'round', w: 2, h: 2 }, 1, 1), [2, 2], 'one already smaller stays');
  assert.deepEqual(sized({ kind: 'text', w: 4, h: 2 }, 99, 99), [12, 8]);
  const line = { kind: 'connect', look: 'line', w: 6, h: 1 };
  setLook(line, 'round');
  assert.deepEqual([line.w, line.h], [6, 4]);
  assert.ok(shift(list, list[0], 1) && !shift(list, list[0], -1));
  while (tab.pages.length < 6) assert.ok(addPage(tab));
  assert.equal(addPage(tab), null);
  assert.equal(new Set(tab.pages.map((p) => p.id)).size, 6);
});

test('what goes to the hub has nothing empty and only the pictures that are shown', () => {
  const tab = start(3);
  tab.links.pay = ' ';
  tab.pages[0].blocks.push({ id: 'p', kind: 'picture', w: 4, h: 4, src: 'p-1.png', title: '' }, { id: 'n', kind: 'news', w: 4, h: 4, items: ' | x\nСегодня | a' }, { id: 'q', kind: 'faq', w: 4, h: 4, items: '\n' });
  const sent = tidy({ data: tab, pictures: { 'p-1.png': 'a', 'p-2.png': 'b' } });
  assert.deepEqual(sent.pictures, { 'p-1.png': 'a' });
  assert.deepEqual(sent.data.links, LINKS);
  const [pic, news, faq] = sent.data.pages[0].blocks.slice(-3);
  assert.deepEqual([pic.title, news.items, faq.items], [undefined, 'Сегодня | a', undefined]);
  assert.deepEqual(complete({ nav: undefined, look: {}, pages: [{}] }), { nav: 'left', look: { text: 'Geist', head: 'Geist' }, links: {}, pages: [{ icon: 'list' }] });
  assert.equal(weight({ data: tab, pictures: { 'p-1.png': 'a' } }, new Map([['a', 1000], ['b', 5]]), 50) - weight({ data: tab, pictures: {} }, new Map(), 0), 1050);
});

test('steps: one field typed into is one step, and forward ends with a new change', () => {
  const s = new Steps();
  s.mark('0', 'name', 0); s.mark('1', 'name', 500); s.mark('2', 'name', 5000); s.mark('3', null, 5001);
  assert.deepEqual(s.past, ['0', '2', '3']);
  assert.equal(s.back('4'), '3');
  assert.equal(s.forward('3'), '4');
  s.back('4');
  s.mark('5');
  assert.equal(s.forward('6'), null);
});

test('advice never stands in the way, a mistake does', () => {
  const about = { domains: DOMAINS, room: 8 };
  const tab = start(0);
  let r = review({ data: tab, pictures: {} }, about);
  assert.deepEqual(r.problems, []);
  assert.deepEqual(r.advice.map((a) => a.field), ['links.pay']);
  tab.links.pay = 'https://evil.example/';
  tab.pages[0].blocks.push({ id: 'z', kind: 'picture', w: 4, h: 4 });
  r = review({ data: tab, pictures: {} }, about);
  assert.deepEqual(r.problems.map((p) => [p.field, p.page, p.block]), [['links.pay', null, null], ['src', 0, 5]]);
});

test('the moments: what the main button offers and what the line over the screens says', () => {
  const links = { pay: 'x', cabinet: 'x', support: 'x' };
  const say = (k, l = links) => [instead(stateOf(k, l, false)), notice(stateOf(k, l, false))?.main ?? null];
  assert.deepEqual(say('ok'), [null, null]);
  assert.deepEqual(say('soon'), [null, 'pay']);
  assert.deepEqual(say('over'), ['pay', 'pay']);
  assert.deepEqual(say('over', { support: 'x' }), ['support', 'support']);
  assert.deepEqual(say('over', {}), ['check', 'check']);
  assert.deepEqual(say('guest'), ['signin', null]);
  assert.deepEqual(say('offline'), ['check', null]);
  assert.deepEqual(say('wait'), [null, 'reopen']);
});

test('a provider\'s servers by their names: the flag, the city, the country in words, the code', (t) => {
  const file = path.join(site, 'static', 'assets', 'tab', 'world.json');
  if (!fs.existsSync(file)) { t.skip('run scripts/prepare.mjs first'); return; }
  const world = JSON.parse(fs.readFileSync(file, 'utf8'));
  const list = serversOf(['🇩🇪 Франкфурт', 'Нидерланды 2', 'FI-Helsinki', 'NL-3', 'VLESS WS', '🇺🇸 Быстрый', 'Быстрый'], world);
  assert.deepEqual(list.map((s) => [s.city, s.code]), [['Франкфурт', 'DE'], ['Нидерланды', 'NL'], ['Хельсинки', 'FI'], ['Нидерланды', 'NL'], ['VLESS WS', null], ['США', 'US'], ['Быстрый', null]]);
  assert.ok(list[0].at && !list[4].at);
  assert.ok(serversOf(null, world).length >= 6);
  // A pool is one row, whether the hub sent one name of it or all.
  const pools = serversOf([1, 2, 3, 4].map((n) => `🌍 Авто · ${n}/54`).concat('Резерв · 1/3', 'Пара · 1/2', 'Пара · 2/2', '🇩🇪 Germany - Hysteria 1/GBIT'), world);
  assert.deepEqual(pools.map((s) => [s.city, s.country, s.pool]), [['Авто', '54 сервера', 54], ['Резерв', '3 сервера', 3], ['Пара · 1/2', null, 0], ['Пара · 2/2', null, 0], ['Германия', 'Hysteria 1/GBIT', 0]]);
});
