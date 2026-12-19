// What keeps a provider's tab from being published, in words for the provider and with the place of each mistake. The
// editor on the site shows the same list as the provider works (it bundles this file), the hub asks it before it
// publishes. The last word is readTab's (tab.mjs), V2pn's own rules: what it refuses is never published, even when
// nothing here has a friendlier name for it.
import { COLOUR, HALF, TELEGRAM_HOSTS, linkAllowed, partnerSite } from './validate.mjs';
import { ICONS, MAX_ART, MAX_BLOCKS, MAX_PAGES, readTab, tabPictures } from './tab.mjs';

/** Pictures one pack may hold, the mark and the logos with them (V2pnPartnerTrust.MaxAssets). */
export const MAX_ASSETS = 8;

export const WORDS = { off: 'Когда выключено', wait: 'Пока подключается', on: 'Когда подключено', go: 'Кнопка включения', cancel: 'Кнопка отмены', stop: 'Кнопка выключения' };
export const LINKS = { pay: 'Оплата', reserve: 'Запасной адрес оплаты', support: 'Чат поддержки', cabinet: 'Кабинет', mail: 'Почта' };
const TEXTS = { title: ['Заголовок', 60], items: ['Строки', 2000], body: ['Текст', 400], button: ['Надпись на кнопке', 24], note: ['Примечание', 40] };

/** The tab itself at most, in bytes: partner.json with all of the provider's words is at most 64 KB (V2pnPartnerTrust.MaxPackBytes). */
export const MAX_TAB = 54 * 1024;

/** The blocks a person can turn the VPN on with. */
export const CONNECTS = new Set(['connect', 'servers', 'map', 'modes']);

// Controls but the line break, and the marks that turn the direction of a line (tab.mjs has the same list).
// eslint-disable-next-line no-control-regex
const NOT_TEXT = /[\u0000-\u0009\u000b-\u001f\u007f-\u009f\u202a-\u202e\u2066-\u2069]/;
const object = v => Boolean(v) && typeof v === 'object' && !Array.isArray(v);

/** Why <art> is not a drawing made of characters; null when it is. */
export function artProblem(art) {
  if (typeof art !== 'string' || !art.trim()) return 'Вставьте рисунок или соберите его из картинки.';
  const lines = art.replace(/\r\n/g, '\n').split('\n').map(l => l.trimEnd());
  if (lines.some(l => !/^[ -~]*$/.test(l))) return 'Только латиница, цифры и знаки с обычной клавиатуры.';
  if (lines.length > MAX_ART[1]) return `До ${MAX_ART[1]} строк, сейчас ${lines.length}.`;
  const wide = Math.max(...lines.map(l => l.length));
  return wide > MAX_ART[0] ? `До ${MAX_ART[0]} знаков в строке, сейчас ${wide}.` : null;
}

/** "example.com": where the provider's links may lead besides Telegram. */
export function ownSite(domains) {
  const first = domains[0] ?? '';
  return partnerSite(first) ?? first.replace(/^\*\./, '');
}

function textProblem(value, max, must) {
  if (value == null || value === '') return must ? 'Напишите хоть что-нибудь.' : null;
  if (typeof value !== 'string') return 'Это не текст.';
  const text = value.replace(/\r\n/g, '\n');
  if (must && !text.trim()) return 'Напишите хоть что-нибудь.';
  if (text.length > max) return `До ${max} знаков, сейчас ${text.length}.`;
  return NOT_TEXT.test(text) || HALF.test(text) ? 'Есть невидимые знаки. Сотрите и напишите заново.' : null;
}

/** Why the link <name> of a tab does not go; null when it does (an empty one does: it is left out). */
export function linkProblem(name, value, domains) {
  if (value == null || value === '') return null;
  const site = ownSite(domains);
  if (name === 'mail') {
    const host = typeof value === 'string' && /^[A-Za-z0-9_.+-]{1,40}@([A-Za-z0-9-]+\.)+[A-Za-z]{2,24}$/.test(value) ? value.slice(value.indexOf('@') + 1).toLowerCase() : null;
    if (!host) return `Нужен адрес вида help@${site}.`;
    return TELEGRAM_HOSTS.includes(host) || !linkAllowed(`https://${host}/`, domains) ? `Почта должна быть на ${site}.` : null;
  }
  if (typeof value !== 'string' || value.length > 200) return 'До 200 знаков.';
  if (!/^https:\/\//i.test(value)) return 'Ссылка начинается с https://.';
  return linkAllowed(value, domains) ? null : `Ссылка ведёт только на ${site} или в Telegram (t.me).`;
}

/**
 * Every mistake of <tab>: [{page, block, field, text}], page and block are indexes or null. <domains> are the partner's,
 * <isPicture>(name) tells a picture that is there, <room> is how many pictures the tab may show. Takes any JSON.
 */
export function tabProblems(tab, domains, isPicture, room = MAX_ASSETS) {
  const list = [];
  const add = (field, text, page = null, block = null) => { if (text) list.push({ page, block, field, text }); };
  const read = () => { try { readTab(tab, domains, isPicture); return null; } catch (e) { return e.message; } };
  if (!object(tab)) return [{ page: null, block: null, field: 'tab', text: 'Вкладка пуста.' }];

  const colors = object(tab.look) && object(tab.look.colors) ? tab.look.colors : {};
  for (const name of ['bg', 'card', 'ink', 'accent', 'extra']) if (typeof colors[name] !== 'string' || !COLOUR.test(colors[name])) add(`colors.${name}`, 'Цвет в виде #RRGGBB.');
  if (object(tab.look) && tab.look.off != null) {
    const off = object(tab.look.off) ? tab.look.off : {};
    for (const name of ['bg', 'card', 'ink', 'accent', 'extra']) if (typeof off[name] !== 'string' || !COLOUR.test(off[name])) add(`off.${name}`, 'Цвет в виде #RRGGBB.');
  }
  const words = object(tab.words) ? tab.words : {};
  for (const name of Object.keys(WORDS)) add(`words.${name}`, textProblem(words[name], 24, true));
  const links = object(tab.links) ? tab.links : {};
  for (const name of Object.keys(LINKS)) add(`links.${name}`, linkProblem(name, links[name], domains));

  const pages = Array.isArray(tab.pages) ? tab.pages.filter(object) : [];
  if (!pages.length) add('pages', 'Добавьте хотя бы один экран.');
  if (pages.length > MAX_PAGES) add('pages', `Экранов не больше ${MAX_PAGES}.`);
  const blocks = page => (Array.isArray(page.blocks) ? page.blocks.filter(object) : []);
  pages.forEach((page, i) => {
    add('name', textProblem(page.name, 16, true), i);
    if (page.icon != null && !ICONS.includes(page.icon)) add('icon', 'Такого значка нет.', i);
    if (!blocks(page).length) add('blocks', 'На экране нет блоков.', i);
    if (blocks(page).length > MAX_BLOCKS) add('blocks', `Блоков на экране не больше ${MAX_BLOCKS}.`, i);
    blocks(page).forEach((block, j) => {
      for (const [field, [, max]] of Object.entries(TEXTS)) add(field, textProblem(block[field], max, false), i, j);
      if (block.kind === 'ascii') add('art', artProblem(block.art), i, j);
      if (block.kind === 'picture' && !block.src) add('src', 'Выберите картинку.', i, j);
      else if (block.src != null && (typeof block.src !== 'string' || !isPicture(block.src))) add('src', 'Картинки нет среди загруженных. Загрузите её заново.', i, j);
    });
  });
  if (pages.length && !pages.some(p => blocks(p).some(b => CONNECTS.has(b.kind) || (b.kind === 'button' && ['toggle', 'best'].includes(b.tap))))) {
    add('connect', 'Подключиться нечем: добавьте блок «Подключение».');
  }
  const shown = pages.length ? tabPictures({ pages: pages.map(p => ({ blocks: blocks(p) })) }).length : 0;
  if (shown > room) add('pictures', `Картинок в блоках не больше ${room}, сейчас ${shown}.`);

  const bytes = new TextEncoder().encode(JSON.stringify(tab)).length;
  if (bytes > MAX_TAB) add('size', `Тексты и рисунки из символов занимают ${Math.ceil(bytes / 1024)} КБ, а можно ${MAX_TAB / 1024}. Сократите тексты или сделайте рисунки менее подробными.`);

  if (!list.length) {
    const refused = read();
    if (refused) add('tab', `V2pn не откроет эту вкладку: ${refused}.`);
  }
  return list;
}

/** "Экран «Обзор», блок 2. Заголовок: до 60 знаков." for a list without the editor beside it. */
export function sayProblem(p, tab) {
  const name = p.page == null ? null : tab?.pages?.[p.page]?.name;
  const [group, key] = p.field.split('.');
  const what = group === 'words' ? WORDS[key] : group === 'links' ? LINKS[key] : p.block != null ? TEXTS[p.field]?.[0] : p.field === 'name' ? 'Название' : null;
  const place = p.page == null ? '' : `Экран ${name ? `«${name}»` : p.page + 1}${p.block == null ? '' : `, блок ${p.block + 1}`}. `;
  return `${place}${what ? `${what}: ${p.text.charAt(0).toLowerCase()}${p.text.slice(1)}` : p.text}`;
}
