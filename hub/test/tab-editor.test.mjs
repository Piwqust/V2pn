// The tab editor's side of the hub: the draft kept as it is made, one revision for every window, publishing by V2pn's
// rules, pictures of blocks, going back and taking the tab away.
import assert from 'node:assert/strict';
import crypto from 'node:crypto';
import fs from 'node:fs';
import path from 'node:path';
import { test } from 'node:test';
import { readTab } from '../lib/tab.mjs';
import { linkProblem, sayProblem, tabProblems } from '../lib/tab-check.mjs';
import { readZip } from '../lib/zip.mjs';
import { Client, makePng, proveDomain, published, register, serve, signInOwner, startHub, testNet } from './helpers.mjs';
import { DOMAINS, GOOD, PICTURES, konturTab, tabCases } from './tab-cases.mjs';

const sha = b => crypto.createHash('sha256').update(b).digest('hex');
const isPicture = name => PICTURES.includes(name);

/** The smallest file with the header of a JPEG of <w> by <h>. */
const makeJpeg = (w, h) => Buffer.from([0xff, 0xd8, 0xff, 0xc0, 0, 17, 8, h >> 8, h & 255, w >> 8, w & 255, 3, 1, 0x22, 0, 2, 0x11, 1, 3, 0x11, 1, 0xff, 0xd9]);

/** The demo tab with its links on <site>. */
function tabOn(site) {
  const tab = JSON.parse(JSON.stringify(konturTab()).replaceAll('kontur.example', site));
  delete tab.version;
  return tab;
}

test('the list for the provider names a mistake wherever V2pn would refuse the tab, and nothing where it would not', () => {
  for (const { name, tab } of tabCases()) {
    let refused = null;
    try { readTab(tab, DOMAINS, isPicture); } catch (e) { refused = e.message; }
    const list = tabProblems(tab, DOMAINS, isPicture);
    assert.equal(list.length === 0, GOOD.has(name), `${name}: ${refused} / ${JSON.stringify(list)}`);
    for (const p of list) assert.ok(/[а-яё]/i.test(sayProblem(p, tab)), name);
  }
  for (const junk of [null, [], 'x', 5, {}, { pages: 3 }, { pages: [null, 5, { blocks: 'x' }] }, { pages: [{ blocks: [null, { kind: {}, src: 5 }] }], words: [], links: 7, look: { colors: [] } }]) {
    assert.ok(tabProblems(junk, DOMAINS, isPicture).length, JSON.stringify(junk));
  }
});

test('the words of the list: where, what and how to mend it', () => {
  const say = change => {
    const tab = konturTab();
    change(tab);
    return tabProblems(tab, DOMAINS, isPicture, 2).map(p => sayProblem(p, tab));
  };
  assert.deepEqual(say(t => { t.links.pay = 'https://evil.example/pay'; }), ['Оплата: ссылка ведёт только на kontur.example или в Telegram (t.me).']);
  assert.deepEqual(say(t => { t.links.mail = 'help'; }), ['Почта: нужен адрес вида help@kontur.example.']);
  assert.deepEqual(say(t => { t.words.go = ' '; }), ['Кнопка включения: напишите хоть что-нибудь.']);
  assert.deepEqual(say(t => { t.pages[0].name = 'Очень длинное имя'; }), ['Экран «Очень длинное имя». Название: до 16 знаков, сейчас 17.']);
  assert.deepEqual(say(t => { t.pages[1].blocks[0].title = 'x'.repeat(61); }), ['Экран «Серверы», блок 1. Заголовок: до 60 знаков, сейчас 61.']);
  assert.deepEqual(say(t => { t.pages[0].blocks = []; }), ['Экран «Обзор». На экране нет блоков.']);
  assert.deepEqual(say(t => { t.pages[0].blocks.push({ id: 'p', kind: 'picture', w: 4, h: 3 }); }), ['Экран «Обзор», блок 6. Выберите картинку.']);
  assert.deepEqual(say(t => { t.pages = [{ id: 'a', name: 'Один', blocks: [{ id: 'a', kind: 'text', w: 4, h: 1 }] }]; }), ['Подключиться нечем: добавьте блок «Подключение».']);
  assert.deepEqual(say(t => { t.script = 1; }), ['V2pn не откроет эту вкладку: tab.script is not a field V2pn knows.']);
  assert.equal(linkProblem('pay', '', DOMAINS), null, 'an empty link is left out');
  assert.equal(linkProblem('pay', 'kontur.example/pay', DOMAINS), 'Ссылка начинается с https://.');
});

test('a tab made in the editor: the draft, two windows, refusals by place, the publication, back and away', async () => {
  const link = n => `vless://id@s${n}.nordline.test:443?security=reality#${encodeURIComponent(n === 1 ? '🇩🇪 Франкфурт' : 'NL-2')}`;
  const sub = await serve((req, res) => res.end(Buffer.from([1, 2].map(link).join('\n')).toString('base64')));
  const env = await startHub({ net: { ...testNet, tcp: false } });
  try {
    const c = new Client(env.base);
    const owner = new Client(env.base);
    await signInOwner(env, owner);
    assert.equal((await c.get('/api/partner/tab')).status, 401);
    await register(c, 'nordline');
    assert.deepEqual((await c.get('/api/partner/tab')).data, { partner: null });
    assert.equal((await c.put('/api/partner/tab', { rev: 0, data: tabOn('nordline.test'), pictures: {} })).data.error.code, 'state', 'no partner, no tab');

    await proveDomain(c, 'sub.nordline.test');
    const form = { name: 'Nordline', subscription: `http://sub.nordline.test:${sub.port}/s/x`, brand: ['#2F6BFF'] };
    // Half an emoji would take the whole index from every V2pn up to 1.8.1.
    for (const body of [{ ...form, name: 'Nord\ud83d' }, { ...form, links: { support: 'https://t.me/\ude00' } }]) {
      assert.equal((await c.put('/api/partner', body)).data.error.code, 'bad_text');
    }
    assert.equal((await c.put('/api/partner', form)).status, 200);
    let r = (await c.get('/api/partner/tab')).data;
    assert.deepEqual([r.published, r.draft, r.rev, r.room], [null, null, 0, 8]);
    assert.deepEqual(r.servers, ['🇩🇪 Франкфурт', 'NL-2'], 'the provider\'s own servers, for the preview');

    // Pictures of blocks: PNG and JPEG by what the file is, nothing else and no monsters.
    const up = (bytes, type) => c.request('POST', '/api/partner/upload?slot=tab', bytes, { 'content-type': type });
    const photo = makeJpeg(1200, 800);
    const pic = makePng(64, 40, [9, 9, 9]);
    assert.deepEqual((await up(photo, 'image/jpeg')).data.picture, { sha256: sha(photo), slot: 'tab', width: 1200, height: 800, size: photo.length, type: 'jpg' });
    assert.equal((await up(pic, 'image/png')).data.picture.type, 'png');
    for (const [bytes, type] of [[Buffer.from('<svg onload="alert(1)"/>'.padEnd(64)), 'image/png'], [makeJpeg(9000, 20), 'image/jpeg'], [makePng(8, 8), 'image/png'], [pic, 'image/svg+xml']]) {
      assert.equal((await up(bytes, type)).data.error.code, 'invalid', type);
    }
    assert.equal((await c.request('POST', '/api/partner/upload?slot=mark', photo, { 'content-type': 'image/jpeg' })).data.error.code, 'invalid', 'a logo stays PNG');
    assert.equal((await c.get(`/api/partner/pictures/${sha(photo)}`)).headers.get('content-type'), 'image/jpeg');
    assert.equal((await c.get(`/api/partner/pictures/${sha(pic)}`)).headers.get('content-type'), 'image/png');

    // The draft is kept unfinished too; names and pictures that are not the provider's are not kept with it.
    const tab = tabOn('nordline.test');
    tab.pages[0].blocks.push({ id: 'p', kind: 'picture', w: 4, h: 3, src: 'photo.jpg' }, { id: 'q', kind: 'picture', w: 4, h: 3, src: 'other.png' });
    tab.words.go = '';
    r = await c.put('/api/partner/tab', { rev: 0, data: tab, pictures: { 'photo.jpg': sha(photo), 'other.png': 'f'.repeat(64), '../x.png': sha(pic), 'unused.png': sha(pic) } });
    assert.equal(r.data.rev, 1);
    r = (await c.get('/api/partner/tab')).data;
    assert.deepEqual(r.draft, { data: tab, pictures: { 'photo.jpg': sha(photo) } });
    assert.equal((await c.get('/api/partner')).data.partner.tab.draft, true);
    assert.equal(published(env).index.partners[0].tab, undefined, 'a draft is nobody else\'s');

    // Another window with an older revision, and requests that are no tab.
    r = await c.put('/api/partner/tab', { rev: 0, data: tab, pictures: {} });
    assert.deepEqual([r.status, r.data.error.code, r.data.error.detail], [409, 'conflict', { rev: 1 }]);
    for (const body of [{}, { rev: '1' }, { rev: 1 }, { rev: 1, data: [] }, { rev: 1, data: { pages: [null] } }, { rev: 1, data: { pages: 5 } }]) {
      assert.equal((await c.put('/api/partner/tab', body)).data.error.code, 'bad_request', JSON.stringify(body));
    }
    assert.equal((await c.put('/api/partner/tab', { rev: 1, data: { pages: [], x: 'x'.repeat(140 * 1024) } })).data.error.code, 'too_large');

    // Refused with every place, then mended and out.
    r = await c.post('/api/partner/tab/publish', { rev: 1 });
    assert.equal(r.data.error.code, 'look_invalid');
    assert.deepEqual(r.data.error.detail.problems.map(p => [p.page, p.block, p.field]), [[null, null, 'words.go'], [0, 6, 'src']]);
    tab.words.go = 'Включить';
    tab.pages[0].blocks.pop();
    await c.put('/api/partner/tab', { rev: 1, data: tab, pictures: { 'photo.jpg': sha(photo) } });
    r = await c.post('/api/partner/tab/publish', { rev: 2 });
    assert.equal(r.status, 200, JSON.stringify(r.data));
    assert.deepEqual([r.data.live, r.data.version, r.data.draft, r.data.rev], [true, '1', null, 3]);
    let pub = published(env);
    assert.deepEqual([pub.index.partners[0].tab.screens, pub.index.partners[0].tab.accent, pub.index.partners[0].pack.size], [5, '#2F4DFF', r.data.packSize]);
    const zip = readZip(fs.readFileSync(path.join(pub.dir, 'partner-nordline.zip')));
    assert.deepEqual(zip.get('photo.jpg'), photo);
    assert.deepEqual(JSON.parse(zip.get('partner.json')).tab, { ...tab, version: '1' });
    assert.equal((await c.post('/api/partner/tab/publish', { rev: 3 })).data.error.code, 'state', 'nothing changed');

    // The form keeps the tab, even one published while it was being checked; a moderator sees that there is one.
    assert.equal((await c.put('/api/partner', { ...form, name: 'Nordline 2' })).data.partner.tab.live, true);
    assert.equal((await owner.get('/api/mod/partners/nordline')).data.partner.tab.version, '1');

    // A change of mind: back to what is published; then a second version.
    tab.pages[0].name = 'Главная';
    await c.put('/api/partner/tab', { rev: 3, data: tab, pictures: { 'photo.jpg': sha(photo) } });
    r = (await c.post('/api/partner/tab/revert', { rev: 4 })).data;
    assert.deepEqual([r.draft, r.published.data.pages[0].name, r.rev], [null, 'Обзор', 5]);
    await c.put('/api/partner/tab', { rev: 5, data: tab, pictures: { 'photo.jpg': sha(photo) } });
    assert.equal((await c.post('/api/partner/tab/publish', { rev: 6 })).data.version, '2');

    // Away: V2pn gets the partner without a tab, the editor keeps the work, its pictures stay.
    r = (await c.post('/api/partner/tab/remove', { rev: 7 })).data;
    assert.deepEqual([r.published, r.draft.data.pages[0].name, r.rev], [null, 'Главная', 8]);
    pub = published(env);
    assert.equal(pub.index.partners[0].tab, undefined);
    env.hub.db.run('UPDATE uploads SET created_at = 0');
    env.hub.collectUploads();
    assert.ok(env.hub.readUpload(sha(photo)), 'a picture of the draft is in use');
    assert.equal((await c.get('/api/partner/pictures/' + sha(pic))).status, 404, 'the other one went');
  } finally {
    await env.close();
    await sub.close();
  }
});

test('a tab past what a pack holds is refused before it goes out', async () => {
  const sub = await serve((req, res) => res.end(Buffer.from('vless://id@s1.nordline.test:443#S1').toString('base64')));
  const env = await startHub({ net: { ...testNet, tcp: false } });
  try {
    const c = new Client(env.base);
    await register(c, 'nordline');
    await proveDomain(c, 'sub.nordline.test');
    const mark = makePng(128, 128);
    await c.request('POST', '/api/partner/upload?slot=mark', mark, { 'content-type': 'image/png' });
    await c.put('/api/partner', { name: 'Nordline', subscription: `http://sub.nordline.test:${sub.port}/s/x`, brand: ['#2F6BFF'], mark: sha(mark) });
    assert.equal((await c.get('/api/partner/tab')).data.room, 7, 'the logo is one of the eight');
    const tab = tabOn('nordline.test');
    const pictures = {};
    for (let i = 0; i < 8; i++) {
      const bytes = Buffer.concat([makeJpeg(100 + i, 100), crypto.randomBytes(900 * 1024)]);
      await c.request('POST', '/api/partner/upload?slot=tab', bytes, { 'content-type': 'image/jpeg' });
      pictures[`p${i}.jpg`] = sha(bytes);
      tab.pages[4].blocks.push({ id: `p${i}`, kind: 'picture', w: 2, h: 1, src: `p${i}.jpg` });
    }
    const tryOut = async rev => {
      assert.equal((await c.put('/api/partner/tab', { rev, data: tab, pictures })).status, 200);
      return (await c.post('/api/partner/tab/publish', { rev: rev + 1 })).data.error;
    };
    assert.match((await tryOut(0)).message, /Картинок в блоках не больше 7, сейчас 8/);
    tab.pages[4].blocks.pop();
    assert.match((await tryOut(1)).message, /больше 5 МБ/);
    tab.pages[4].blocks.splice(3);
    // Five pictures fit; the logo that comes later does not, and the form says so instead of a publication that fails.
    for (let i = 0; i < 5; i++) tab.pages[4].blocks.push({ id: `p${i}`, kind: 'picture', w: 2, h: 1, src: `p${i}.jpg` });
    assert.equal(await tryOut(2), undefined);
    const heavy = Buffer.concat([makePng(128, 128, [1, 2, 3]), crypto.randomBytes(900 * 1024)]);
    assert.equal((await c.request('POST', '/api/partner/upload?slot=mark', heavy, { 'content-type': 'image/png' })).status, 200);
    const form = { name: 'Nordline 2', subscription: `http://sub.nordline.test:${sub.port}/s/x`, brand: ['#2F6BFF', '#FFB400'], background: 'gradient', layout: 'stickers' };
    let r = await c.put('/api/partner', { ...form, mark: sha(heavy) });
    assert.deepEqual([r.status, r.data.error.fields], [422, { tab: 'Вкладка с картинками больше 5 МБ.' }]);
    assert.equal(published(env).index.partners[0].name, 'Nordline');
    r = await c.put('/api/partner', { ...form, mark: sha(mark) });
    assert.equal(r.status, 200, JSON.stringify(r.data));
    assert.equal(published(env).index.partners[0].name, 'Nordline 2');
    const pack = JSON.parse(readZip(fs.readFileSync(path.join(published(env).dir, 'partner-nordline.zip'))).get('partner.json'));
    assert.deepEqual(pack.theme, { palette: { brand: ['#2F6BFF', '#FFB400'] }, background: { type: 'gradient', colors: ['#2F6BFF', '#FFB400'] }, layout: 'stickers' });
    await c.post('/api/partner/tab/remove', { rev: 4 });
    tab.pages[4].blocks.splice(3);
    for (const page of tab.pages) page.blocks[0].items = 'д'.repeat(2000);
    tab.pages.push({ id: 'more', name: 'Ещё', blocks: Array.from({ length: 16 }, (_, i) => ({ id: `b${i}`, kind: 'faq', w: 4, h: 1, items: 'д'.repeat(2000) })) });
    assert.match((await tryOut(5)).message, /занимают \d+ КБ, а можно 54/);
    assert.equal(published(env).index.partners[0].tab, undefined);
  } finally {
    await env.close();
    await sub.close();
  }
});
