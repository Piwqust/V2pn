// The tab as the editor changes it: partner.json "tab" with its pictures, the steps back, and what is worth telling the
// provider. No page in here: every change is a function of the tab, tested on its own (scripts/tab-editor.test.mjs). What
// V2pn would refuse is the hub's list (hub/lib/tab-check.mjs); here is only advice.
import { MAX_BLOCKS, MAX_PAGES, formatOf, tabPictures } from '../../../../hub/lib/tab.mjs';
import { tabProblems } from '../../../../hub/lib/tab-check.mjs';
import { BLOCKS, leastOf, lookOf } from './blocks.js';
import { moved } from './paint.js';

export { MAX_BLOCKS, MAX_PAGES };
export const MAX_ITEMS = 2000;
export const FONTS = { Geist: 'Geist, ровный', Inter: 'Inter, привычный', Spectral: 'Spectral, с засечками', 'Geist Mono': 'Geist Mono, моноширинный' };
export const COLORS = { bg: 'Фон окна', card: 'Карточки', ink: 'Текст', accent: 'Главный', extra: 'Второй' };
export const NAVS = { left: 'Слева', top: 'Сверху', bottom: 'Снизу' };
export const PAGE_ICONS = {
  home: 'Дом', globe: 'Глобус', chart: 'График', card: 'Карта оплаты', help: 'Вопрос', users: 'Люди', game: 'Игры', film: 'Кино', phone: 'Звонки', all: 'Всё сразу', power: 'Питание',
  star: 'Звезда', pc: 'Компьютер', mob: 'Телефон', tv: 'Телевизор', chat: 'Чат', mail: 'Почта', bell: 'Колокольчик', gear: 'Настройки', route: 'Маршрут', text: 'Текст', image: 'Картинка', hash: 'Цифры', pulse: 'Пульс', list: 'Список',
};
/** The columns of the blocks that are lists: [key, name, longest]. */
export const COLUMNS_OF = {
  tariffs: [['name', 'Название', 40], ['price', 'Цена', 24], ['note', 'Что входит', 60]],
  modes: [['name', 'Название', 30], ['icon', 'Значок', 0], ['place', 'Куда подключить', 0], ['note', 'Подпись', 50]],
  news: [['when', 'Дата', 24], ['text', 'Текст', 300]],
  faq: [['ask', 'Вопрос', 120], ['answer', 'Ответ', 400]],
};

export const clone = (v) => JSON.parse(JSON.stringify(v));
const newId = (list, start) => { for (let n = 1; ; n++) if (!list.some((x) => x.id === `${start}${n}`)) return `${start}${n}`; };

// ---------------------------------------------------------------- rows of a list, kept in the pack as "a | b | c" lines

/** "a | b" lines as rows of exactly <width> cells, empty rows included: the editor shows a row the moment it is added. */
export const readRows = (text, width) => (text ? text.split('\n') : []).map((line) => { const cells = line.split('|').map((c) => c.trim()); return Array.from({ length: width }, (_, i) => (i < width - 1 ? cells[i] : cells.slice(width - 1).join(' ').trim()) ?? ''); });
/** A cell holds one line and no bar: both split rows. */
export const cell = (text) => String(text).replace(/\s*[\r\n]+\s*/g, ' ').replace(/\|/g, '/');
export const writeRows = (rows) => rows.map((r) => { const cells = r.map((c) => cell(c).trim()); while (cells.length > 1 && !cells[cells.length - 1]) cells.pop(); return cells.join(' | '); }).join('\n');

// ---------------------------------------------------------------- changes

/** A block of <kind> as it is added: its usual size, words to start from. */
export function newBlock(blocks, kind) {
  const about = BLOCKS[kind];
  const block = { id: newId(blocks, 'b'), kind, w: about.size[0], h: about.size[1], ...about.fill };
  if (about.looks) block.look = Object.keys(about.looks)[0];
  return block;
}
/** A screen more, empty; null when there are six. */
export function addPage(tab) {
  if (tab.pages.length >= MAX_PAGES) return null;
  const page = { id: newId(tab.pages, 'page'), name: `Экран ${tab.pages.length + 1}`, icon: 'list', blocks: [] };
  tab.pages.push(page);
  return page;
}
/** <item> of <list> <by> places later (or earlier); false at the ends. */
export function shift(list, item, by) {
  const i = list.indexOf(item), j = i + by;
  if (i < 0 || j < 0 || j >= list.length) return false;
  list.splice(i, 1);
  list.splice(j, 0, item);
  return true;
}
/** The size [w, h] that <block> may take: V2pn's limits, and never so small that its words are lost. One already smaller may stay. */
export function sized(block, w, h) {
  const [lw, lh] = leastOf(block);
  return [Math.max(Math.min(lw, block.w), Math.min(12, w)), Math.max(Math.min(lh, block.h), Math.min(8, h))];
}
/** A look may need more room than the last one. */
export function setLook(block, look) {
  block.look = look;
  const [lw, lh] = leastOf(block);
  [block.w, block.h] = [Math.max(block.w, lw), Math.max(block.h, lh)];
}

/** The tab as it goes to the hub: nothing empty, rows without a first cell gone, pictures only those that are shown. */
export function tidy({ data, pictures }) {
  const tab = clone(data);
  if (tab.links) { for (const k of Object.keys(tab.links)) if (!String(tab.links[k] ?? '').trim()) delete tab.links[k]; if (!Object.keys(tab.links).length) delete tab.links; }
  for (const page of tab.pages) {
    for (const block of page.blocks) {
      for (const k of ['title', 'items', 'body', 'button', 'note', 'src', 'art', 'lit']) if (block[k] != null && !String(block[k]).trim()) delete block[k];
      if (block.items) block.items = block.items.split('\n').filter((l) => l.split('|')[0].trim()).join('\n');
      if (block.items === '') delete block.items;
      // These two had no looks in the first format: the usual one is told by its absence, so that older versions still take the tab.
      if ((block.kind === 'map' && block.look === 'map') || (block.kind === 'diag' && block.look === 'list')) delete block.look;
      if (block.art) block.art = block.art.split('\n').map((l) => l.trimEnd()).join('\n').replace(/\n+$/, '');
    }
  }
  if (!tab.look.cipher) delete tab.look.cipher;
  if (!tab.look.off) delete tab.look.off;
  // Only a tab that has something new in it asks for a newer V2pn.
  tab.v = formatOf(tab);
  return { data: tab, pictures: Object.fromEntries(tabPictures(tab).filter((n) => pictures[n]).map((n) => [n, pictures[n]])) };
}

/** A tab from anywhere (the hub, an import) with everything the editor counts on. */
export function complete(data) {
  const tab = clone(data);
  tab.nav ||= 'left';
  tab.look.text ||= 'Geist';
  tab.look.head ||= tab.look.text;
  tab.links ||= {};
  for (const page of tab.pages) page.icon ||= 'list';
  return tab;
}

/** A template in the provider's colours: its main colour is the brand's, the second one is the brand's too or a shade of the template. */
export function fromTemplate(template, { brand = [], links = {} }) {
  const tab = complete(template);
  if (brand[0]) tab.look.colors.accent = brand[0].toUpperCase();
  if (brand[1]) tab.look.colors.extra = brand[1].toUpperCase();
  tab.links = {};
  if (links.cabinet) tab.links.cabinet = links.cabinet;
  if (links.support) tab.links.support = links.support;
  return tab;
}

/** Steps back and forward over snapshots of text. Changes of one field in a row are one step. */
export class Steps {
  constructor(most = 100) { Object.assign(this, { most, past: [], next: [], key: null, at: 0 }); }
  /** Before a change: <now> is the state as it is, <key> names the field when it is being typed into. */
  mark(now, key = null, time = Date.now()) {
    if (key && key === this.key && time - this.at < 1500) { this.at = time; return; }
    [this.key, this.at] = [key, time];
    this.past.push(now);
    if (this.past.length > this.most) this.past.shift();
    this.next.length = 0;
  }
  back(now) { if (!this.past.length) return null; this.next.push(now); this.key = null; return this.past.pop(); }
  forward(now) { if (!this.next.length) return null; this.past.push(now); this.key = null; return this.next.pop(); }
}

// ---------------------------------------------------------------- what is wrong, what could be better

/** {problems, advice}: the first keep the tab from being published, the second do not. Both are [{page, block, field, text}]. */
export function review({ data, pictures }, { domains, room }) {
  const tidied = tidy({ data, pictures });
  const problems = tabProblems(tidied.data, domains, (name) => Object.hasOwn(pictures, name), room);
  const advice = [];
  const say = (field, text, page = null, block = null) => advice.push({ page, block, field, text });
  const links = tidied.data.links ?? {};
  const kinds = new Set(data.pages.flatMap((p) => p.blocks.map((b) => b.kind)));
  if (!links.pay) say('links.pay', links.cabinet ? 'Нет ссылки на оплату: «Продлить» откроет кабинет.' : links.support ? 'Нет ссылки на оплату и на кабинет: «Продлить» откроет чат поддержки.' : 'Нет ссылки на оплату: продлить подписку из вкладки будет нельзя.');
  else if (!links.reserve) say('links.reserve', 'Добавьте запасной адрес оплаты: когда срок вышел, VPN не работает и сайт может не открыться.');
  if (!links.support) say('links.support', 'Нет чата поддержки: V2pn возьмёт его из подписки, если панель его присылает.');
  if (!kinds.has('servers') && !kinds.has('map')) say('servers', 'Нет блока «Серверы»: выбрать сервер в этой вкладке будет нельзя.');
  if (!links.cabinet && kinds.has('devices')) say('links.cabinet', 'В блоке «Устройства» не будет кнопки: нет ссылки на кабинет.');
  data.pages.forEach((p, i) => p.blocks.forEach((b, j) => {
    const list = COLUMNS_OF[b.kind];
    if (list && !readRows(b.items, list.length).some((r) => r[0])) say('items', b.kind === 'news' ? 'Новостей нет, блок так и напишет.' : 'Список пуст.', i, j);
    const taps = { pay: 'pay', cabinet: 'cabinet', support: 'support' }[b.kind === 'button' ? b.tap || 'cabinet' : ''];
    if (taps && !links[taps] && !(taps === 'pay' && (links.cabinet || links.support))) say('tap', 'Кнопка никуда не ведёт: нет ссылки.', i, j);
  }));
  for (const m of moved(data.look)) say(`${m.set}.${m.key}`, `Текст ${m.from} на карточках${m.set === 'off' ? ' без VPN' : ''} плохо читается, V2pn возьмёт ${m.to}.`);
  return { problems, advice };
}

/** How much the pack will weigh: the words, the pictures of the blocks, and <rest> (the mark and what else the pack carries). */
export function weight({ data, pictures }, sizes, rest = 0) {
  const tidied = tidy({ data, pictures });
  return new TextEncoder().encode(JSON.stringify(tidied.data)).length + 400 + rest + [...new Set(Object.values(tidied.pictures))].reduce((n, sha) => n + (sizes.get(sha) ?? 0), 0);
}

export const nameOf = (block) => { const about = BLOCKS[block.kind]; const look = about?.looks?.[lookOf(block)]; return about ? (look ? `${about.name}, ${look.toLowerCase()}` : about.name) : block.kind; };
