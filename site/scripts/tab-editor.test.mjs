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
import { alongOf, drawingOf, toSigns } from '../src/app/tab/ascii.js';
import { hasIcon } from '../src/app/tab/icons.js';
import { acrossOf, boxes, place } from '../src/app/tab/layout.js';
import { PAGE_ICONS, Steps, addPage, cell, complete, fromTemplate, newBlock, readRows, review, setLook, shift, sized, tidy, weight, writeRows } from '../src/app/tab/model.js';
import { contrast, paintOf } from '../src/app/tab/paint.js';
import { tileUnder } from '../src/app/tab/pictures.js';
import { CASES, checkOf, instead, notice, racers, serversOf, stateOf } from '../src/app/tab/sample.js';
import { Saver } from '../src/app/tab/saver.js';
import { Earth, Sheet, chainSheet, digits, globeSheet, graphSheet, leverSheet, setSigns, toLonLat, under, vec } from '../src/app/tab/signs.js';
import { TEMPLATES } from '../src/app/tab/templates.js';

const site = path.dirname(path.dirname(fileURLToPath(import.meta.url)));
const signs = setSigns(JSON.parse(fs.readFileSync(path.join(site, '..', 'v2rayN', 'v2rayN.Desktop', 'Assets', 'Tab', 'signs.json'), 'utf8')));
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
  const d = drawingOf({ art: ' /\\  \n/##\\', lit: '1111\n011' });
  assert.deepEqual([d.lines, d.cols, d.rows], [[' /\\', '/##\\'], 4, 2]);
  assert.deepEqual(d.lamps, [[1, 0], [2, 0], [1, 1], [2, 1]]);
  // A row of things lights up from left to right.
  assert.deepEqual(drawingOf({ art: '#  #  #\n#  #  #', lit: '1001\n1001' }).lamps, [[0, 0], [0, 1], [3, 0], [3, 1]]);
  // Current goes from the largest light along the lines and never over a gap.
  const far = alongOf(drawingOf({ art: '##----\n     |\n\n#', lit: '11' }));
  assert.deepEqual([far.get('0,0'), far.get('1,0'), far.get('5,1'), far.has('0,3')], [0, 0, 2, false]);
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
  assert.ok(lines.every((l, y) => /^[@#%$&80]+$/.test(y === 4 || y === 5 ? l.slice(0, 7) : l)), art);
  assert.deepEqual(lit.split('\n').slice(4, 6), ['00000000' + '1111', '00000000' + '1111']);
  // A slope is drawn as one: a character is 0.6 as wide as it is high.
  const large = { width: 480, height: 800, data: new Uint8ClampedArray(480 * 800 * 4).fill(255) };
  for (let y = 0; y < 800; y++) for (let x = 0; x < 480; x++) if (Math.abs(x - y * 0.6) < 2) large.data.fill(0, (y * 480 + x) * 4, (y * 480 + x) * 4 + 3);
  const slope = toSigns(large, 24).art;
  assert.ok((slope.match(/\\/g) ?? []).length >= 20 && !slope.includes('/'), slope);
  const most = toSigns({ data, width, height }, 999).art.split('\n');
  assert.ok(most.length <= 100 && Math.max(...most.map((l) => l.length)) <= 160);
  // A pale logo cut out of its ground is drawn too.
  for (let i = 0; i < data.length; i += 4) { const inside = (i >> 2) % width > 30 && (i >> 2) % width < 90; data.set(inside ? [250, 250, 250, 255] : [0, 0, 0, 0], i); }
  assert.ok(/[#@%]/.test(toSigns({ data, width, height }, 20).art));
});

test('a cut-out logo gets the ground V2pn gives it, one with its own ground does not', () => {
  const logo = (glyph, corner) => { const data = new Uint8ClampedArray(8 * 8 * 4); for (let i = 0; i < 64; i++) { const inside = i > 20 && i < 44; data.set(inside ? [...glyph, 255] : [0, 0, 0, corner], i * 4); } return tileUnder({ data, width: 8, height: 8 }); };
  assert.deepEqual([logo([250, 250, 248], 0), logo([20, 20, 20], 0), logo([128, 128, 128], 0), logo([250, 250, 248], 255)], ['#18181B', '#F2F2F4', null, null]);
});

const textOf = (sheet) => Array.from({ length: sheet.rows }, (_, y) => sheet.signs.slice(y * sheet.cols, (y + 1) * sheet.cols).join(''));

test('the graph in characters: a wave with a body, nothing before the first measurement', () => {
  const lines = textOf(graphSheet(new Sheet(18, 6), [NaN, NaN, 0, 0, 10, 10, 10, 0, 0], true, 1));
  assert.ok(lines.every((l) => l.startsWith('    ')), lines.join('\n'));
  assert.ok(/\S/.test(lines[1].slice(9, 12)) && !lines[0].slice(0, 6).trim() && /[%@X]/.test(lines[5]), lines.join('\n'));
  assert.equal(textOf(graphSheet(new Sheet(9, 4), new Array(9).fill(NaN), true, 1)).join('').trim(), '');
});

test('V2pn\'s own drawings: the switch with its lights, the chain that is torn where it breaks, large digits', () => {
  const sheet = new Sheet(), tones = () => [...sheet.tones].reduce((n, t, i) => n + (t === 1 && sheet.signs[i] !== ' ' ? 1 : 0), 0);
  leverSheet(sheet, -1, [false, false, false], false);
  const down = textOf(sheet).join('\n');
  assert.equal(tones(), 0);
  leverSheet(sheet, 1, [true, true, false], true);
  const two = tones();
  leverSheet(sheet, 1, [true, true, true], true);
  assert.ok(textOf(sheet).join('\n') !== down && two > 100 && tones() > two);
  const chain = (o) => textOf(chainSheet(new Sheet(), 300, { failed: -1, running: false, now: 0, reach: 1, ...o }))[signs.chain[0].rows >> 1];
  assert.ok(!/=/.test(chain({ passed: -1 })));
  assert.ok(/=.*=.*=/.test(chain({ passed: 5 })) && !/X/.test(chain({ passed: 5 }).replace(/[^X=-]/g, '').replace(/^.*?=/, '=').slice(0, 20)));
  assert.ok(/=+ +X +[=@o]/.test(chain({ passed: 2, failed: 2 })), chain({ passed: 2, failed: 2 }));
  assert.deepEqual([digits('1').cols, digits('12,1').cols > digits('12').cols], [6, true]);
});

test('the globe: countries where they are, the place under the pointer, the light on the chosen one', (t) => {
  const file = path.join(site, 'static', 'assets', 'tab', 'world.json');
  if (!fs.existsSync(file)) { t.skip('run scripts/prepare.mjs first'); return; }
  const world = JSON.parse(fs.readFileSync(file, 'utf8')), earth = new Earth(world);
  const what = (lon, lat) => earth.codes[earth.at(...vec([lon, lat]))] ?? null;
  assert.deepEqual([what(2.5, 46.5), what(10, 51), what(37.6, 55.7), what(-100, 40), what(139, 36), what(134, -25), what(-30, 40)], ['FR', 'DE', 'RU', 'US', 'JP', 'AU', null]);
  const moscow = toLonLat(world.cities.find((c) => c[3] === 'Москва').slice(1, 3));
  assert.ok(Math.abs(moscow[0] - 37.6) < 0.3 && Math.abs(moscow[1] - 55.7) < 0.3, moscow.join());
  const view = { lon: 10, lat: 50, r: 240 }, sheet = globeSheet(new Sheet(), earth, view, 500, 500, 7.5, { lit: 'DE', hover: null, served: new Set(['DE', 'FR']), spots: [vec([10, 51])], dark: true });
  assert.equal(under(earth, view, 500, 500, 250, 250), 'DE');
  assert.equal(under(earth, view, 500, 500, 2, 2), null);
  assert.ok(textOf(sheet).join('').includes('O') && sheet.tones.includes(1) && sheet.tones.includes(2) && sheet.tones.includes(3));
});

test('the race: one server of a country, a pool only against pools; the check stops where the moment says', () => {
  const v = (id, code, ms, pool = 0) => ({ id, code, ms, pool });
  assert.deepEqual(racers([v('a', 'DE', 50), v('b', 'DE', 40), v('c', 'FI', 30), v('p', 'EU', 10, 54), v('n', null, 5)]).map((x) => x.id), ['c', 'b']);
  assert.deepEqual(racers([v('a', 'DE', 50), v('n', null, 5), v('m', null, 6), v('p', null, 1, 9)]).map((x) => x.id), ['n', 'm', 'a']);
  assert.deepEqual(racers([v('p', 'EU', 20, 54), v('q', 'EU', 10, 28)]).map((x) => x.id), ['q']);
  const at = (kase, n) => checkOf(stateOf(kase, LINKS, false), n);
  assert.deepEqual([at('ok', -1), at('ok', 2), at('over', 3), at('offline', 0)], [{ passed: -1, failed: -1, running: false }, { passed: 2, failed: -1, running: true }, { passed: 1, failed: 1, running: false }, { passed: 0, failed: 0, running: false }]);
});

test('a map and a check as they always were ask for no newer V2pn, a globe and a chain do', () => {
  const v = (kind, look) => { const tab = start(3); tab.pages[0].blocks.push({ ...newBlock(tab.pages[0].blocks, kind), ...(look ? { look } : {}) }); return tidy({ data: tab, pictures: {} }).data.v; };
  assert.deepEqual([v('map'), v('diag'), v('map', 'globe'), v('diag', 'chain'), v('connect', 'lever'), v('qr')], [1, 1, 2, 2, 2, 2]);
});

test('colours without the VPN and words as a cipher ask for the newer V2pn, and a mistake in them has a place', () => {
  const tab = start(0);
  tab.look.off = { ...tab.look.colors, bg: '#121211', card: '#1D1D1B', ink: '#E9E9E5' };
  tab.look.cipher = true;
  const { data } = tidy({ data: tab, pictures: {} });
  assert.equal(data.v, 2);
  readTab(data, DOMAINS, () => false);
  tab.look.off.ink = 'white';
  assert.deepEqual(tabProblems(tab, DOMAINS, () => false).map((p) => p.field), ['off.ink']);
  delete tab.look.off;
  tab.look.cipher = false;
  assert.deepEqual([tidy({ data: tab, pictures: {} }).data.v, 'cipher' in tidy({ data: tab, pictures: {} }).data.look], [1, false]);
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
