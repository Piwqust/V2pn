// /providers/tab/ = the editor of a provider's own tab: screens, blocks, look, words and links without code, beside the
// tab itself drawn as V2pn draws it (player.js). The draft goes to the hub as it is made (PUT /api/partner/tab, with the
// revision this page has seen); «Опубликовать» sends it to V2pn at once. The list of mistakes is the hub's own
// (hub/lib/tab-check.mjs), so what the page lets through the hub takes too. Moderators open a partner's tab read-only
// with ?partner=<id>.
import { ApiError, api, me, isMod, toSignIn } from '../api.js';
import { $, $$, busy, confirmStep, date, esc, plural, toast, wireCopy } from '../hubui.js';
import { LINKS, WORDS, ownSite } from '../../../../hub/lib/tab-check.mjs';
import { readPicture, toSigns } from './ascii.js';
import { loadSigns } from './signs.js';
import { BLOCKS, TAPS, TONES, leastOf, lookOf } from './blocks.js';
import { icon } from './icons.js';
import { COLORS, COLUMNS_OF, FONTS, MAX_BLOCKS, MAX_ITEMS, MAX_PAGES, NAVS, PAGE_ICONS, Steps, addPage, cell, clone, complete, fromTemplate, nameOf, newBlock, readRows, review, setLook, shift, sized, tidy, weight, writeRows } from './model.js';
import { luminance, mix, paintOf } from './paint.js';
import { nameFor, prepare, tileOf } from './pictures.js';
import { Player, isDark, makeMoment } from './player.js';
import { CASES, instead, racers, renew } from './sample.js';
import { Saver } from './saver.js';
import { TEMPLATES } from './templates.js';

const ROOT = '/';
const SIZES = { m: ['1280 × 800', 1280, 800], s: ['980 × 700', 980, 700], l: ['1600 × 880', 1600, 880], xs: ['Узкое, 560 × 760', 560, 760] };
const MAX_WEIGHT = 5 * 1024 * 1024;
// What was not saved yet when the session ended, for the way through the sign-in page and back.
const KEPT = 'v2pn-tab-unsaved';
const LINK_ABOUT = {
  pay: 'Сюда ведут «Продлить» и «Перейти к оплате». Открывается в браузере.',
  reserve: 'Зеркало или бот. V2pn откроет его, если основной адрес не отвечает.',
  support: 'Сюда ведут «Написать» и «Чат».',
  cabinet: 'Сюда ведут «Открыть кабинет» и блок «Устройства».',
  mail: 'Адрес на вашем домене. Показывается в блоке «Связаться».',
};

/** What the page is about: the hub's answer, the tab being made, and where the person is in it. */
const S = {
  info: null, world: null, about: null, player: null, moment: null, readonly: false,
  data: null, pictures: {}, page: null, block: null, panel: 'block', live: false, size: 'm',
  sizes: new Map(), steps: new Steps(), checks: { problems: [], advice: [] }, zoom: 1,
};

// ---------------------------------------------------------------- the tab and its parts

const page = () => S.data.pages.find((p) => p.id === S.page) ?? S.data.pages[0];
const block = () => page()?.blocks.find((b) => b.id === S.block) ?? null;
const snapshot = () => JSON.stringify({ data: S.data, pictures: S.pictures, page: S.page, block: S.block });
const picUrl = (sha) => (S.readonly ? `/api/mod/pictures/${sha}` : `/api/partner/pictures/${sha}`);

/** One change of the tab: the step back is kept (changes under one <key> in a row are one step), everything is drawn again. */
function change(edit, { key = null, panel = true, slide = false } = {}) {
  S.steps.mark(snapshot(), key);
  edit();
  if (slide) S.player.slides = true;
  changed();
  draw({ panel });
}

function restore(text) {
  if (!text) return;
  Object.assign(S, JSON.parse(text));
  S.player.slides = true;
  changed();
  draw();
}

function select(id, { focus = false } = {}) {
  S.block = id;
  if (id) S.panel = 'block';
  draw();
  if (focus) $('#te-panel').focus({ preventScroll: true });
}

function openPage(id) {
  if (S.page === id && !S.block) return;
  Object.assign(S, { page: id, block: null });
  S.player.page = id;
  draw();
}

// ---------------------------------------------------------------- drawing

function draw({ panel = true } = {}) {
  if (!S.data.pages.some((p) => p.id === S.page)) S.page = S.data.pages[0]?.id ?? null;
  if (!block()) S.block = null;
  drawPreview();
  S.checks = review(S, { domains: S.info.partner.domains, room: S.info.room });
  if (S.readonly) return;
  drawLeft();
  if (panel) drawPanel();
  drawChecks();
  drawErrors();
  drawTop();
}

function drawPreview() {
  const { player } = S;
  player.mark = (b) => (!S.live && b.id === S.block ? ' sel' : '');
  player.show(S.data, S.page);
  $('#te-tab').classList.toggle('edit', !S.live);
  for (const el of player.grid.children) {
    const b = page().blocks.find((x) => x.id === el.dataset.b);
    if (S.live) { el.removeAttribute('tabindex'); el.removeAttribute('role'); el.removeAttribute('aria-label'); el.removeAttribute('aria-pressed'); } else {
      el.tabIndex = 0;
      el.setAttribute('role', 'button');
      el.setAttribute('aria-label', `Блок «${nameOf(b)}», ${b.w} на ${b.h}`);
      el.setAttribute('aria-pressed', String(b.id === S.block));
    }
    for (const child of el.children) child.inert = !S.live;
  }
  $('#te-window').classList.toggle('dark', isDark(player));
  const bar = `${S.about.mark ? logo() : `<i style="background:${esc(S.data.look.colors.accent)}"></i>`}${esc(S.about.name)}`;
  if ($('#te-bar-tab').innerHTML !== bar) $('#te-bar-tab').innerHTML = bar;
  for (const b of $$('#te-phase button')) b.setAttribute('aria-pressed', String(b.dataset.v === S.moment.phase));
  for (const b of $$('#te-mode button')) b.setAttribute('aria-pressed', String((b.dataset.v === 'live') === S.live));
  $('#te-phase').toggleAttribute('data-off', instead(S.player.s.state) != null);
  placeGrip();
}

const logo = () => `<img src="${esc(S.about.mark)}" alt=""${S.about.tile ? ` class="tile" style="background:${S.about.tile}"` : ''}>`;

function placeGrip() {
  const grip = $('#te-grip');
  const el = !S.live && S.block ? S.player.grid.querySelector(`[data-b="${S.block}"]`) : null;
  grip.hidden = !el;
  if (!el) return;
  const a = el.getBoundingClientRect(), f = $('#te-fit').getBoundingClientRect(), s = S.player.screen.getBoundingClientRect();
  grip.hidden = a.bottom > s.bottom + 4 || a.bottom < s.top;
  grip.style.translate = `${a.right - f.left - 14}px ${a.bottom - f.top - 14}px`;
}

function fitWindow() {
  const stage = $('#te-stage'), [, w, h] = SIZES[S.size];
  const room = [stage.clientWidth - 32, stage.clientHeight - 32];
  if (room[0] < 50) return;
  S.zoom = Math.min(1.15, room[0] / w, room[1] > 200 ? room[1] / h : Infinity);
  const win = $('#te-window');
  Object.assign(win.style, { width: `${w}px`, height: `${h}px`, transform: `scale(${S.zoom})` });
  Object.assign($('#te-fit').style, { width: `${w * S.zoom}px`, height: `${h * S.zoom}px` });
  if (S.data) { S.player.draw(); placeGrip(); }
}

const put = (el, html) => { if (el.was !== html) { el.innerHTML = html; el.was = html; return true; } return false; };

function drawLeft() {
  const pages = S.data.pages, bad = new Set(S.checks.problems.filter((p) => p.page != null).map((p) => p.page));
  put($('#te-pages'), pages.map((p, i) => `<button type="button" data-page="${esc(p.id)}" class="${p.id === S.page ? 'on' : ''}"${p.id === S.page ? ' aria-current="true"' : ''}>${icon(p.icon, 18)}<span>${esc(p.name) || 'Без названия'}</span>${bad.has(i) ? '<i title="Есть ошибки" aria-label="есть ошибки"></i>' : ''}</button>`).join(''));
  $('#te-add-page').hidden = pages.length >= MAX_PAGES;
  for (const b of $$('#te-nav button')) b.setAttribute('aria-pressed', String(b.dataset.v === S.data.nav));
  const full = page().blocks.length >= MAX_BLOCKS;
  $('#te-full').hidden = !full;
  for (const b of $$('#te-blocks button')) b.disabled = full;
}

// ---------------------------------------------------------------- the panel on the right

const field = (at, name, control, hint = '', cls = '') => `<div class="te-f ${cls}" data-at="${at}"><label>${esc(name)}${control}</label>${hint ? `<small>${hint}</small>` : ''}<em class="te-err" hidden></em></div>`;
const input = (attrs, value, most) => `<input type="text" ${attrs} value="${esc(value)}"${most ? ` maxlength="${most}"` : ''} autocomplete="off">`;
const options = (map, value) => Object.entries(map).map(([k, n]) => `<option value="${esc(k)}"${k === value ? ' selected' : ''}>${esc(n)}</option>`).join('');
const sect = (title, body, aside = '') => `<section><h3>${esc(title)}${aside ? `<span>${esc(aside)}</span>` : ''}</h3>${body}</section>`;
const step = (key, name, value, text, [down, up]) => `<div class="te-step"><span>${name}</span><button type="button" data-size="${key}:-1" aria-label="${name}: меньше"${down ? '' : ' disabled'}>−</button><b>${text}</b><button type="button" data-size="${key}:1" aria-label="${name}: больше"${up ? '' : ' disabled'}>+</button></div>`;

function drawPanel() {
  const b = block();
  for (const t of $$('#te-tabs button')) { const on = t.dataset.v === S.panel; t.setAttribute('aria-selected', String(on)); t.tabIndex = on ? 0 : -1; }
  $('#te-t-block').textContent = b ? 'Блок' : 'Экран';
  $('#te-panel').setAttribute('aria-labelledby', `te-t-${S.panel}`);
  const key = `${S.panel}/${S.page}/${S.block}`, box = $('#te-panel'), top = box.dataset.key === key ? box.scrollTop : 0;
  box.dataset.key = key;
  put(box, S.panel === 'look' ? lookPanel() : S.panel === 'links' ? linksPanel() : b ? blockPanel(b) : pagePanel());
  box.scrollTop = top;
}

function pagePanel() {
  const p = page(), i = S.data.pages.indexOf(p), n = S.data.pages.length;
  return `<section>${field('name', 'Название экрана', input('data-page-name', p.name, 16))}${field('icon', 'Значок в меню', `<select data-page-icon>${options(PAGE_ICONS, p.icon)}</select>`)}</section>
    ${sect('Место в меню', `<div class="te-row"><button type="button" class="te-b" data-page-move="-1"${i ? '' : ' disabled'}>Раньше</button><button type="button" class="te-b" data-page-move="1"${i < n - 1 ? '' : ' disabled'}>Позже</button><button type="button" class="te-b bad" data-page-delete${n > 1 ? '' : ' disabled'}>Удалить экран</button></div>`)}
    <section data-at="blocks"><p class="te-hint">${p.blocks.length ? 'Нажмите на блок в окне, чтобы его поменять. Перетащите, чтобы переставить, а за уголок растяните.' : 'Экран пуст. Добавьте блоки из списка слева.'}</p><em class="te-err" hidden></em></section>`;
}

function blockPanel(b) {
  const about = BLOCKS[b.kind], list = page().blocks, i = list.indexOf(b), look = lookOf(b), [lw, lh] = leastOf(b);
  const fills = paintOf(S.data.look).fills;
  return `<section class="te-head"><h2>${icon(about.icon)}${esc(about.name)}</h2><div class="te-row">
      <button type="button" class="te-ic" data-move="-1" aria-label="Переставить раньше" title="Раньше"${i ? '' : ' disabled'}>${icon('up')}</button><button type="button" class="te-ic" data-move="1" aria-label="Переставить позже" title="Позже"${i < list.length - 1 ? '' : ' disabled'}>${icon('down')}</button>
      <button type="button" class="te-ic" data-copy aria-label="Сделать копию" title="Копия"${list.length < MAX_BLOCKS ? '' : ' disabled'}>${icon('copy', 18)}</button><button type="button" class="te-ic bad" data-delete aria-label="Удалить блок" title="Удалить (Delete)">${icon('trash', 18)}</button></div></section>
    ${about.looks ? sect('Как выглядит', `<div class="te-seg te-seg--wrap" role="group" aria-label="Как выглядит">${Object.entries(about.looks).map(([k, n]) => `<button type="button" data-look="${k}" aria-pressed="${k === look}">${n}</button>`).join('')}</div>`) : ''}
    ${lacksLink(b)}
    ${about.fields.length ? `<section>${about.fields.map((f) => blockField(b, f)).join('')}</section>` : ''}
    ${b.kind === 'picture' || (b.kind === 'map' && look === 'map') ? '' : sect('Фон', `<div class="te-tones" role="group" aria-label="Фон">${Object.entries(TONES).map(([k, n]) => `<button type="button" data-tone="${k}" aria-pressed="${k === (b.tone || 'card')}" aria-label="${n}" title="${n}" style="background:${fills[k].ground};color:${fills[k].ink}">Аа</button>`).join('')}</div>`, TONES[b.tone || 'card'])}
    ${sect('Размер', step('w', 'Ширина', b.w, `${b.w} из 12`, [b.w > Math.min(lw, b.w), b.w < 12]) + step('h', 'Высота', b.h, `${b.h} из 8`, [b.h > Math.min(lh, b.h), b.h < 8]))}
    ${sect('Откуда данные', `<p class="te-hint">${esc(about.about)}</p>`)}`;
}

/** A block that shows less than the provider wrote until a link is there: said beside it, with the way to the link. */
function lacksLink(b) {
  const links = S.data.links ?? {}, tap = b.kind === 'button' ? b.tap || 'cabinet' : null;
  const text = b.kind === 'tariffs' && !links.pay ? 'Цены появятся, когда вы укажете ссылку на оплату. Пока её нет, блок отправляет людей в кабинет.'
    : b.kind === 'help' && !links.support && !links.mail ? 'Здесь появятся чат и почта, когда вы их укажете.'
      : (b.kind === 'devices' || tap === 'cabinet') && !links.cabinet ? 'Кнопка заработает, когда вы укажете ссылку на кабинет.'
        : tap === 'support' && !links.support ? 'Кнопка заработает, когда вы укажете чат поддержки.' : '';
  const to = b.kind === 'tariffs' ? 'pay' : b.kind === 'help' || tap === 'support' ? 'support' : 'cabinet';
  return text ? `<section class="te-lack"><p>${text}</p><button type="button" class="te-b" data-link-to="${to}">Указать ссылку</button></section>` : '';
}

function blockField(b, [key, name, kind, most]) {
  const value = b[key] ?? '';
  if (kind === 'line') return field(key, name, input(`data-f="${key}"`, value, most), '', value.length > most * 0.8 ? 'near' : '');
  if (kind === 'text') return field(key, name, `<textarea data-f="${key}" rows="4" maxlength="${most}">${esc(value)}</textarea>`);
  if (kind === 'tap') return field(key, name, `<select data-f="${key}">${options(TAPS, value || 'cabinet')}</select>`);
  if (kind === 'picture') return pictureField(b);
  if (kind === 'art') return artField(b);
  return rowsField(b, name, most);
}

function pictureField(b) {
  const here = b.src && S.pictures[b.src];
  const others = [...new Set(Object.entries(S.pictures).filter(([n]) => n !== b.src).map(([n]) => n))].slice(0, 8);
  return `<div class="te-f" data-at="src"><span class="te-l">Картинка</span><div class="te-picture">${here ? `<img src="${esc(picUrl(here))}" alt="">` : `<span>${icon('image', 26)}</span>`}<div><button type="button" class="te-b" data-upload>${here ? 'Заменить' : 'Загрузить картинку'}</button>${here ? '<button type="button" class="te-b" data-unpicture>Убрать</button>' : ''}</div></div>
    ${others.length ? `<small>Уже загружены:</small><div class="te-thumbs">${others.map((n) => `<button type="button" data-use="${esc(n)}" aria-label="Взять эту картинку"><img src="${esc(picUrl(S.pictures[n]))}" alt=""></button>`).join('')}</div>` : ''}<em class="te-err" hidden></em></div>`;
}

// The pictures drawings were made from, by the drawing itself, kept while the page is open: "more detail" makes it anew.
// Not by the tile's id: ids repeat from screen to screen, and a drawing edited by hand is nobody's picture any more.
const drawn = new Map();
let source = null;

function artField(b) {
  const from = source = drawn.get(b.art) ?? null;
  return `<div class="te-f" data-at="art"><span class="te-l">Рисунок</span><button type="button" class="te-b" data-signs>${from ? 'Взять другую картинку' : 'Собрать из картинки'}</button>
    ${from ? `<label>Подробность<span class="te-range"><input type="range" data-detail min="20" max="160" step="2" value="${from.cols}"><output>${from.cols}</output></span></label>` : '<small>Подойдёт логотип, рисунок или фото предмета на ровном фоне. Цветное станет огоньками.</small>'}
    <textarea class="te-art" data-f="art" rows="10" spellcheck="false" wrap="off" aria-label="ASCII-рисунок">${esc(b.art ?? '')}</textarea><small>Символы можно править прямо здесь.</small><em class="te-err" hidden></em></div>`;
}

/** Where a tile of "modes" connects to: the fastest of all, or of a country the subscription has servers in. */
function places(value) {
  const map = { best: 'Самый быстрый из всех' };
  for (const s of S.moment.servers) if (s.code) map[s.code.toLowerCase()] = S.world.countries[s.code]?.ru ?? s.code;
  if (value && !map[value]) map[value] = `${S.world.countries[value.toUpperCase()]?.ru ?? value}, сервера нет`;
  return map;
}

function rowsField(b, name, most) {
  const cols = COLUMNS_OF[b.kind], rows = readRows(b.items, cols.length);
  const one = (r, i) => `<li><div class="te-cells${cols.length > 2 ? ' te-cells--2' : ''}">${cols.map(([key, label, max], j) => {
    const attrs = `data-cell="${i}:${j}" aria-label="${label}, строка ${i + 1}"`;
    if (key === 'icon') return `<select ${attrs}>${options(PAGE_ICONS, r[j] || 'all')}</select>`;
    if (key === 'place') return `<select ${attrs}>${options(places(r[j]), r[j] || 'best')}</select>`;
    return max > 100 ? `<textarea ${attrs} rows="2" maxlength="${max}" placeholder="${label}">${esc(r[j])}</textarea>` : `<input type="text" ${attrs} maxlength="${max}" placeholder="${label}" value="${esc(r[j])}" autocomplete="off">`;
  }).join('')}</div><div class="te-rowacts"><button type="button" class="te-ic" data-row="${i}:-1" aria-label="Строка ${i + 1}: выше"${i ? '' : ' disabled'}>${icon('up', 16)}</button><button type="button" class="te-ic" data-row="${i}:1" aria-label="Строка ${i + 1}: ниже"${i < rows.length - 1 ? '' : ' disabled'}>${icon('down', 16)}</button><button type="button" class="te-ic bad" data-row="${i}:x" aria-label="Строка ${i + 1}: удалить">${icon('cross', 16)}</button></div></li>`;
  return `<div class="te-f" data-at="items"><span class="te-l">${esc(name)}</span><ol class="te-rows">${rows.map(one).join('')}</ol>${rows.length < most ? '<button type="button" class="te-add" data-row-add>Добавить строку</button>' : `<small>Больше ${most} не поместится.</small>`}<em class="te-err" hidden></em></div>`;
}

/** Four whole palettes made from the main colour, for those who would rather not pick five. The brand's second colour stays. */
function palettes(accent) {
  const second = S.info.partner.brand?.[1]?.toUpperCase();
  return [
    ['Светлая', { bg: mix('#ECEEF1', accent, 0.05), card: '#FFFFFF', ink: '#14171C', extra: mix('#FFFFFF', accent, 0.22) }],
    ['Белая', { bg: '#FFFFFF', card: '#F2F3F5', ink: '#14171C', extra: mix('#FFFFFF', accent, 0.26) }],
    ['В цвет', { bg: mix('#FFFFFF', accent, 0.3), card: '#FFFFFF', ink: mix('#14171C', accent, 0.12), extra: mix('#14171C', accent, 0.3) }],
    ['Тёмная', { bg: mix('#121317', accent, 0.04), card: mix('#1F2127', accent, 0.05), ink: '#F1F2F5', extra: mix('#1F2127', accent, 0.42) }],
  ].map(([name, p]) => [name, second ? { ...p, extra: second } : p]);
}

/** The five colours of <set>: "colors" are the tab's, "off" those it has while the VPN is off. */
const colourRows = (set, c) => `<div class="te-colors">${Object.entries(COLORS).map(([k, n]) => `<div class="te-color" data-at="${set}.${k}"><input type="color" data-color="${k}" data-set="${set}" value="${esc(c[k].toLowerCase())}" aria-label="${n}"><span>${n}</span><input type="text" data-hex="${k}" data-set="${set}" value="${esc(c[k].toUpperCase())}" maxlength="7" spellcheck="false" aria-label="${n}, код цвета"></div>`).join('')}</div>`;
/** What the tab wears without the VPN to start from: the dark palette for a light tab, the light one for a dark tab. */
const nightOf = (c) => ({ ...c, ...palettes(c.accent)[luminance(c.bg) < 0.2 ? 0 : 3][1] });

function lookPanel() {
  const { look, words } = S.data, c = look.colors;
  const range = (key, name, most) => `<div class="te-f"><label>${name}<span class="te-range"><input type="range" data-shape="${key}" min="0" max="${most}" value="${look[key]}"><output>${look[key]}</output></span></label></div>`;
  return `${sect('Цвета', `<div class="te-palettes">${palettes(c.accent).map(([n, p], i) => `<button type="button" data-palette="${i}"><span>${[p.bg, p.card, c.accent, p.extra, p.ink].map((x) => `<i style="background:${x}"></i>`).join('')}</span>${n}</button>`).join('')}</div>
      ${colourRows('colors', c)}
      <p class="te-hint" id="te-colour-hint">Текст, который не читается на своём фоне, V2pn сам сделает светлее или темнее.</p>`)}
    ${sect('Пока VPN выключен', `<label class="te-check"><input type="checkbox" data-off${look.off ? ' checked' : ''}><span>Другие цвета</span></label>${look.off ? `${colourRows('off', look.off)}<p class="te-hint">Когда VPN включают, свет расходится по вкладке от кнопки. Посмотрите: нажмите «Выключено» и «Подключено» над окном.</p>` : '<p class="te-hint">Например, тёмная вкладка без VPN и светлая с ним.</p>'}`)}
    ${sect('Шрифты', field('head', 'Заголовки и цифры', `<select data-font="head">${options(FONTS, look.head)}</select>`) + field('text', 'Текст', `<select data-font="text">${options(FONTS, look.text)}</select>`))}
    ${sect('Форма', `${range('radius', 'Скругление', 40)}${range('gap', 'Расстояние между блоками', 24)}<label class="te-check"><input type="checkbox" data-lines${look.lines ? ' checked' : ''}><span>Тонкая рамка у карточек</span></label><label class="te-check"><input type="checkbox" data-cipher${look.cipher ? ' checked' : ''}><span>Слова меняются, как шифр</span></label>`)}
    ${sect('Слова о подключении', Object.entries(WORDS).map(([k, n]) => field(`words.${k}`, n, input(`data-word="${k}"`, words[k], 24))).join(''))}
    ${sect('Имя и логотип', `<div class="te-who">${S.about.mark ? logo() : ''}<b>${esc(S.about.name)}</b></div><p class="te-hint">Они общие для вкладки и страницы с кнопкой. Меняются в <a href="/providers/cabinet/">«Моём партнёре»</a>.</p>`)}`;
}

function linksPanel() {
  const links = S.data.links ?? {}, site = ownSite(S.info.partner.domains);
  const hints = { pay: `https://${site}/pay`, reserve: 'https://t.me/ваш_бот', support: 'https://t.me/ваша_поддержка', cabinet: `https://${site}/`, mail: `help@${site}` };
  return `<section><p class="te-hint">Ссылки ведут только на ${esc(site)} и его поддомены или в Telegram. Так никто не отправит ваших людей на чужой сайт.</p>${['pay', 'reserve', 'support', 'cabinet', 'mail'].map((k) => field(`links.${k}`, LINKS[k], `<input type="text" inputmode="url" data-link="${k}" value="${esc(links[k] ?? '')}" placeholder="${esc(hints[k])}" maxlength="200" spellcheck="false" autocomplete="off">`, LINK_ABOUT[k])).join('')}</section>`;
}

// ---------------------------------------------------------------- checks

const sizeText = (n) => (n < 1024 * 1024 ? `${Math.max(1, Math.round(n / 1024))} КБ` : `${(n / 1048576).toFixed(1).replace('.', ',').replace(/,0$/, '')} МБ`);

/** Whether what is open on the right is about problem <p>. */
const openHere = (p) => (p.field.startsWith('links.') ? S.panel === 'links' : /^(colors|off|words)\./.test(p.field) ? S.panel === 'look'
  : S.panel === 'block' && p.page === S.data.pages.indexOf(page()) && (p.block == null ? !S.block : page().blocks[p.block]?.id === S.block));

function drawErrors() {
  for (const el of $$('#te-panel [data-at]')) {
    const p = S.checks.problems.find((x) => x.field === el.dataset.at && openHere(x)) ?? null;
    const err = $('.te-err', el);
    el.classList.toggle('bad', Boolean(p));
    if (err) { err.textContent = p?.text ?? ''; err.hidden = !p; }
    for (const c of $$('input, textarea, select', el)) c.toggleAttribute('aria-invalid', Boolean(p));
  }
}

function drawChecks() {
  const { problems, advice } = S.checks, heavy = weight(S, S.sizes, S.info.size);
  const list = [...problems.map((p) => ({ ...p, bad: true })), ...(heavy > MAX_WEIGHT ? [{ page: null, block: null, field: 'weight', bad: true, text: `Вкладка весит ${sizeText(heavy)}, а можно 5 МБ. Уберите картинку или две.` }] : []), ...advice];
  S.list = list;
  const bad = list.filter((p) => p.bad).length;
  const where = (p) => (p.page == null ? (p.field.startsWith('links.') ? LINKS[p.field.slice(6)] : p.field.startsWith('words.') ? WORDS[p.field.slice(6)] : '') : `${S.data.pages[p.page]?.name || 'Экран'}${p.block == null ? '' : `, ${BLOCKS[S.data.pages[p.page]?.blocks[p.block]?.kind]?.name.toLowerCase() ?? 'блок'}`}`);
  put($('#te-checks'), `<details${bad ? ' class="bad"' : ''}><summary><b>${bad ? `${bad} ${plural(bad, 'ошибка', 'ошибки', 'ошибок')}, публиковать рано` : 'Можно публиковать'}</b>${advice.length ? `<span>${advice.length} ${plural(advice.length, 'совет', 'совета', 'советов')}</span>` : ''}<span class="r">${sizeText(heavy)} из 5 МБ</span></summary><ul>${list.map((p, i) => `<li class="${p.bad ? 'bad' : ''}"><button type="button" data-go="${i}">${where(p) ? `<b>${esc(where(p))}</b> ` : ''}${esc(p.text)}</button></li>`).join('') || '<li>Всё в порядке.</li>'}</ul></details>`);
}

/** To the place <p> is about, with the field in focus. */
function go(p) {
  if (p.page != null) {
    const to = S.data.pages[p.page];
    Object.assign(S, { page: to.id, block: p.block == null ? null : to.blocks[p.block]?.id ?? null, panel: 'block' });
  } else S.panel = p.field.startsWith('links.') ? 'links' : /^(colors|off|words)\./.test(p.field) ? 'look' : S.panel;
  draw();
  const el = $(`#te-panel [data-at="${CSS.escape(p.field)}"]`);
  el?.scrollIntoView({ block: 'center' });
  $('input, textarea, select, button', el ?? document.createElement('i'))?.focus();
}

// ---------------------------------------------------------------- saving, publishing

const saver = new Saver({
  async send() {
    const res = await api.put('/api/partner/tab', { rev: S.info.rev, ...tidy(S) });
    S.info.rev = res.rev;
    say(saver.dirty ? 'Сохраняем…' : 'Черновик сохранён');
  },
  failed(e) {
    if (e.code === 'conflict') { void conflict(e.detail?.rev); return true; }
    if (e.code === 'unauthorized') {
      say('Вход закончился', true);
      toast('Вход закончился. Войдите снова, правки сохранятся.');
      setTimeout(() => { saver.dirty = !keep(); toSignIn(ROOT); }, 2500);
      return true;
    }
    say(e.code === 'offline' || e.code === 'timeout' || e.code === 'unavailable' ? 'Нет связи, сохраним позже' : e.message, true);
    return false;
  },
});
/** The tab on the page is no longer the one on the hub. */
function changed() {
  if (S.readonly) return;
  S.info.draft ??= {};
  say('Сохраняем…');
  saver.later();
}
function keep() {
  try { sessionStorage.setItem(KEPT, JSON.stringify({ id: S.info.partner.id, rev: S.info.rev, ...tidy(S) })); return true; } catch { return false; }
}
/** What keep() left for this partner, once; null when the tab was changed elsewhere meanwhile. */
function kept() {
  try {
    const was = JSON.parse(sessionStorage.getItem(KEPT));
    sessionStorage.removeItem(KEPT);
    return was && was.id === S.info.partner.id && was.rev === S.info.rev ? was : null;
  } catch { return null; }
}
function say(text, bad = false) { const el = $('#te-saved'); el.textContent = text; el.classList.toggle('bad', bad); }

/** The tab was changed in another window: theirs or this one's, the person says. */
async function conflict(rev) {
  const mine = await confirmStep({ title: 'Вкладку изменили в другом окне', text: 'Можно сохранить то, что на экране сейчас, поверх той версии. Или нажмите «Отмена», и здесь откроется она.', action: 'Оставить мою' });
  if (mine) {
    S.info.rev = rev;
    saver.stuck = false;
    saver.dirty = true;
    await saver.now();
  } else location.reload();
}

function drawTop() {
  const { info } = S, live = Boolean(info.published), draft = Boolean(info.draft);
  const badge = $('#te-state');
  badge.hidden = false;
  badge.className = `badge ${!live ? '' : draft ? 'badge--warn' : 'badge--ok'}`;
  badge.textContent = !live ? 'Не опубликована' : draft ? `Опубликована, есть правки` : `Опубликована, версия ${info.published.data.version ?? 1}`;
  $('#te-publish').disabled = !draft && live;
  $('#te-undo').disabled = !S.steps.past.length;
  $('#te-redo').disabled = !S.steps.next.length;
  $('[data-more="revert"]').disabled = !live || !draft;
  $('[data-more="remove"]').disabled = !live;
}

/** The hub's answer to a request that moved the revision. What was typed while it was on its way is a new draft, saved after it. */
function took(answer, message) {
  S.info = answer;
  for (const p of answer.pictures) S.sizes.set(p.sha256, p.size);
  saver.stuck = false;
  if (saver.dirty) changed(); else say(message);
}
/** The tab was changed in another window while this one asked for something. */
function elsewhere(e) {
  saver.stuck = true;
  void conflict(e.detail?.rev);
}

async function publish() {
  if (S.list.some((p) => p.bad)) {
    $('#te-checks details').open = true;
    go(S.list.find((p) => p.bad));
    toast('Сначала поправьте отмеченное');
    return;
  }
  await busy($('#te-publish'), async () => {
    if (!(await saver.now())) { if (!saver.stuck) toast('Черновик ещё не сохранился. Проверьте связь и нажмите снова.'); return; }
    try {
      published(await saver.alone(async () => {
        const res = await api.post('/api/partner/tab/publish', { rev: S.info.rev }, { timeout: 45000 });
        took(res, 'Опубликовано');
        return res;
      }));
    } catch (e) {
      if (e.code === 'conflict') { elsewhere(e); return; }
      const first = e.detail?.problems?.[0];
      if (first && first.field !== 'tab') go(first);
      toast(e.message);
    }
  }, 'Публикуем');
  draw({ panel: false });
}

/** What comes after: the link and the button for the provider's site. */
function published(res) {
  const { partner } = res, dlg = document.createElement('dialog');
  dlg.className = 'dlg te-done';
  const late = partner.state === 'pending' ? 'Вкладка сохранена и выйдет, как только вы подтвердите домен в «Моём партнёре».'
    : partner.state === 'down' ? 'Вкладка сохранена, но партнёра снял модератор. Люди увидят её, когда он вернёт партнёра.'
      : res.live ? (Number(res.version) > 1 ? 'У людей, которые уже поставили вкладку, она обновится при следующем запуске V2pn.' : 'Осталось поставить кнопку на свой сайт, в бота или в письмо.') : 'Вкладка сохранена, но файлы на сервере ещё не обновились. Модераторы уже видят ошибку.';
  dlg.innerHTML = `<form method="dialog"><h2>Версия ${esc(res.version)} ${res.live ? 'опубликована' : 'сохранена'}</h2><p>${late} Вес ${sizeText(res.packSize)}.</p>
    <div class="te-l">Страница с кнопкой</div><div class="copyline"><code id="te-link">${esc(partner.page)}</code><button class="btn btn--secondary" type="button" data-copy-from="te-link">Скопировать</button></div>
    <details><summary>Код кнопки для своего сайта</summary><pre class="snippet snippet--wrap" id="te-html">${esc(partner.html)}</pre><button class="btn btn--secondary btn--sm" type="button" data-copy-from="te-html">Скопировать код</button></details>
    <div class="row"><a class="btn btn--secondary" href="${esc(partner.page)}" target="_blank" rel="noopener">Открыть страницу</a><button class="btn" value="ok">Готово</button></div></form>`;
  document.body.append(dlg);
  wireCopy(dlg);
  dlg.addEventListener('close', () => dlg.remove());
  dlg.showModal();
}

async function more(what) {
  $('#te-more').open = false;
  if (what === 'template') { showStart(true); return; }
  const ask = what === 'revert'
    ? { title: 'Вернуть опубликованную вкладку?', text: 'Все правки после публикации пропадут. Отменить это нельзя.', action: 'Вернуть', danger: true }
    : { title: 'Снять вкладку с публикации?', text: 'Новые люди не смогут её поставить, а у тех, кто поставил, останется обычный вид V2pn с вашим именем. Сама вкладка останется здесь черновиком.', action: 'Снять', danger: true };
  if (!(await confirmStep(ask))) return;
  await saver.now();
  try {
    const res = await saver.alone(async () => {
      const answer = await api.post(`/api/partner/tab/${what}`, { rev: S.info.rev });
      // Going back drops every change, the ones made meanwhile too.
      if (what === 'revert') saver.clean();
      took(answer, what === 'revert' ? 'Как опубликовано' : 'Вкладка снята');
      return answer;
    });
    if (saver.dirty) { draw(); return; }
    S.steps = new Steps();
    const now = res.draft ?? res.published;
    if (now) take(now); else showStart(false);
  } catch (e) {
    if (e.code === 'conflict') elsewhere(e); else toast(e.message);
  }
}

// ---------------------------------------------------------------- what a press in the window does

const leads = (what) => {
  const links = S.data.links ?? {};
  const to = what === 'pay' ? links[renew(S.player.s.state)] : what === 'reopen' ? links.pay : links[what];
  toast(to ? `Откроется ${to}` : 'Ссылки для этой кнопки нет');
};

/** A connection that has been up for a while: the graphs are full, the clock goes. */
function lively(m) {
  const ms = m.servers.find((s) => s.id === m.chosen)?.ms ?? 40;
  return Object.assign(m, {
    phase: 'on', task: null, since: m.since || 742, down: 4.2 * 1048576, up: 0.6 * 1048576,
    speeds: m.speeds.map((v, i) => v || (3.6 + 2.2 * Math.sin(i / 6) + 0.9 * Math.sin(i / 2.3)) * 1048576),
    pings: m.pings.map((v, i) => (Number.isNaN(v) ? ms + 5 * Math.sin(i / 5) + 3 * Math.sin(i / 1.9) : v)),
  });
}

let coming = 0;
function connect(id, task = null) {
  const m = S.moment;
  if (id) m.chosen = id;
  m.task = task;
  m.race = null;
  m.phase = 'wait';
  m.since = 0;
  clearTimeout(coming);
  coming = setTimeout(() => { if (m.phase === 'wait') { m.phase = 'on'; drawPreview(); } }, 1300);
}
/** The servers answer one after another, as they would; the first one is connected to. */
function race() {
  const m = S.moment, list = racers(m.servers);
  if (m.race || !list.length) return;
  clearTimeout(coming);
  if (m.phase !== 'off') m.phase = 'off';
  const run = m.race = { list, since: performance.now(), answers: new Map(), first: null }, mine = () => m.race === run;
  const real = list.map((v) => ({ id: v.id, ms: Math.max(9, v.ms + Math.round(Math.random() * 12 - 5)) })).sort((a, b) => a.ms - b.ms);
  for (const v of real) setTimeout(() => { if (!mine()) return; run.answers.set(v.id, { ms: v.ms, at: performance.now() }); drawPreview(); }, 500 + v.ms * 16);
  setTimeout(() => { if (mine()) { run.first = real[0].id; drawPreview(); } }, 900 + real[0].ms * 16 + 500);
  setTimeout(() => { if (mine()) { connect(real[0].id); drawPreview(); } }, 900 + real[0].ms * 16 + 1500);
}
const fastest = (list) => [...list].sort((a, b) => a.ms - b.ms)[0];

function press(name, value) {
  const m = S.moment;
  if (name === 'page') { openPage(value); return; }
  if (!S.live) return;
  const acts = {
    toggle: () => { if (m.phase === 'off') connect(); else { m.phase = 'off'; m.task = null; } m.race = null; },
    race,
    qr: () => { m.qr = !m.qr; },
    connect: () => { m.hidden.add(m.kase); connect(); },
    best: () => connect(fastest(m.servers)?.id),
    server: () => connect(value),
    mode: () => {
      const b = page().blocks.find((x) => x.kind === 'modes');
      const row = readRows(b?.items, 4).filter((r) => r[0])[Number(value)];
      const there = row[2] && row[2] !== 'best' ? m.servers.filter((s) => s.code?.toLowerCase() === row[2]) : m.servers;
      if (there.length) connect(fastest(there).id, row[0]); else toast('В подписке нет серверов в этой стране');
    },
    servers: () => { const p = S.data.pages.find((x) => x.blocks.some((b) => b.kind === 'servers')); if (p) openPage(p.id); },
    filter: () => { m.filter = value; },
    fav: () => { if (!m.fav.delete(value)) m.fav.add(value); },
    faq: () => { m.faq = m.faq === Number(value) ? -1 : Number(value); },
    tariff: () => { m.tariff = Number(value); },
    option: () => { if (!m.opts.delete(value)) m.opts.add(value); },
    hide: () => m.hidden.add(m.kase),
    diag: () => { m.diag = 0; const next = () => { if (m.diag >= 0 && m.diag < 5) { m.diag++; drawPreview(); setTimeout(next, 420); } }; setTimeout(next, 420); },
    check: () => toast('V2pn перечитает подписку'), stop: () => toast('V2pn перестанет ждать оплату'),
    signin: () => { m.kase = 'ok'; $('#te-case').value = 'ok'; toast('Здесь человек вставит свою ссылку на подписку'); },
    mail: () => leads('mail'), pay: () => leads('pay'), cabinet: () => leads('cabinet'), support: () => { if (S.player.alive.fly()) setTimeout(() => leads('support'), 700); else leads('support'); }, reopen: () => leads('reopen'),
  };
  acts[name]?.();
  drawPreview();
}

// ---------------------------------------------------------------- moving and stretching with the mouse

function wirePointer() {
  const host = $('#te-tab'), grip = $('#te-grip');
  let drag = null;
  const start = (e, el, stretch) => {
    const b = block(), at = S.player.geometry.places.get(b.id);
    drag = { b, el, stretch, x: e.clientX, y: e.clientY, w: b.w, h: b.h, at, on: false, over: null };
    (stretch ? grip : host).setPointerCapture(e.pointerId);
  };
  host.addEventListener('pointerdown', (e) => {
    const el = e.target.closest('.pv-b');
    if (S.live || e.button || !el) { if (!S.live && !e.button && e.target.closest('.pv-screen') && !el && S.block) select(null); return; }
    if (S.block !== el.dataset.b) select(el.dataset.b);
    e.preventDefault();
    el.focus({ preventScroll: true });
    start(e, el, false);
  });
  grip.addEventListener('pointerdown', (e) => { if (!e.button) { e.preventDefault(); start(e, null, true); } });
  const move = (e) => {
    if (!drag) return;
    const { b } = drag, { column, row, across } = S.player.geometry, gap = S.data.look.gap;
    if (!drag.on) {
      if (Math.hypot(e.clientX - drag.x, e.clientY - drag.y) < 5) return;
      drag.on = true;
      S.steps.mark(snapshot());
      if (!drag.stretch) drag.el.classList.add('drag');
    }
    if (drag.stretch) {
      const w = across === 12 ? Math.round((drag.at.w + (e.clientX - drag.x) / S.zoom + gap) / (column + gap)) : b.w;
      const [nw, nh] = sized(b, w, Math.round((drag.at.h + (e.clientY - drag.y) / S.zoom + gap) / (row + gap)));
      if (nw === b.w && nh === b.h) return;
      [b.w, b.h] = [nw, nh];
      S.player.slides = true;
      draw();
      return;
    }
    const over = document.elementsFromPoint(e.clientX, e.clientY).find((x) => x.classList?.contains('pv-b') && host.contains(x));
    if (!over || over === drag.el) { drag.over = null; return; }
    if (drag.over === over) return;
    drag.over = over;
    const list = page().blocks, to = list.findIndex((x) => x.id === over.dataset.b);
    list.splice(list.indexOf(b), 1);
    list.splice(to, 0, b);
    S.player.slides = true;
    drawPreview();
    drag.el.classList.add('drag');
  };
  const end = () => {
    if (!drag) return;
    const { on } = drag;
    drag = null;
    if (on) { changed(); draw(); }
  };
  for (const el of [host, grip]) { el.addEventListener('pointermove', move); el.addEventListener('pointerup', end); el.addEventListener('pointercancel', end); }
  S.player.screen.addEventListener('scroll', placeGrip, { passive: true });
}

// ---------------------------------------------------------------- the page's own controls

const resize = (b, key, by) => { [b.w, b.h] = sized(b, b.w + (key === 'w' ? by : 0), b.h + (key === 'h' ? by : 0)); };
const removeBlock = () => change(() => { const list = page().blocks; list.splice(list.indexOf(block()), 1); S.block = null; }, { slide: true });
const copyBlock = () => { if (page().blocks.length >= MAX_BLOCKS) return; change(() => { const list = page().blocks, b = block(), twin = { ...clone(b), id: newBlock(list, b.kind).id }; list.splice(list.indexOf(b) + 1, 0, twin); S.block = twin.id; }, { slide: true }); };

function wire() {
  $('#te-undo').innerHTML = icon('undo', 18);
  $('#te-redo').innerHTML = icon('redo', 18);
  const undo = () => restore(S.steps.back(snapshot())), redo = () => restore(S.steps.forward(snapshot()));
  $('#te-undo').addEventListener('click', undo);
  $('#te-redo').addEventListener('click', redo);
  $('#te-publish').addEventListener('click', publish);
  $('#te-more').addEventListener('click', (e) => { const b = e.target.closest('[data-more]'); if (b) void more(b.dataset.more); });
  document.addEventListener('click', (e) => { if (!e.target.closest('#te-more')) $('#te-more').open = false; });

  $('#te-pages').addEventListener('click', (e) => { const b = e.target.closest('[data-page]'); if (b) { S.panel = 'block'; S.block = null; S.page = b.dataset.page; draw(); } });
  $('#te-add-page').addEventListener('click', () => { change(() => { const p = addPage(S.data); if (p) Object.assign(S, { page: p.id, block: null, panel: 'block' }); }); const name = $('[data-page-name]'); name?.focus(); name?.select(); });
  put($('#te-nav'), Object.entries(NAVS).map(([k, n]) => `<button type="button" data-v="${k}">${n}</button>`).join(''));
  $('#te-nav').addEventListener('click', (e) => { const b = e.target.closest('button'); if (b && b.dataset.v !== S.data.nav) change(() => { S.data.nav = b.dataset.v; }, { panel: false }); });
  put($('#te-blocks'), Object.entries(BLOCKS).map(([k, b]) => `<button type="button" data-kind="${k}">${icon(b.icon, 18)}<span>${b.name}</span></button>`).join(''));
  $('#te-blocks').addEventListener('click', (e) => {
    const kind = e.target.closest('[data-kind]')?.dataset.kind;
    if (!kind) return;
    change(() => { const list = page().blocks, b = newBlock(list, kind), at = S.block ? list.indexOf(block()) + 1 : list.length; list.splice(at, 0, b); Object.assign(S, { block: b.id, panel: 'block' }); }, { slide: true });
    S.player.grid.querySelector('.sel')?.scrollIntoView({ block: 'nearest', behavior: 'smooth' });
  });

  $('#te-mode').addEventListener('click', (e) => { const b = e.target.closest('button'); if (!b) return; S.live = b.dataset.v === 'live'; if (S.live) S.block = null; draw(); });
  $('#te-phase').addEventListener('click', (e) => {
    const b = e.target.closest('button');
    if (!b) return;
    clearTimeout(coming);
    if (b.dataset.v !== 'off' && instead(S.player.s.state)) { S.moment.kase = 'ok'; $('#te-case').value = 'ok'; }
    S.moment.race = null;
    if (b.dataset.v === 'on') lively(S.moment); else Object.assign(S.moment, { phase: b.dataset.v, task: null });
    drawPreview();
  });
  put($('#te-case'), options(Object.fromEntries(Object.entries(CASES).map(([k, c]) => [k, c.name])), 'ok'));
  $('#te-case').addEventListener('change', (e) => { Object.assign(S.moment, { kase: e.target.value, diag: -1, race: null }); S.moment.hidden.clear(); drawPreview(); });
  put($('#te-size'), options(Object.fromEntries(Object.entries(SIZES).map(([k, v]) => [k, v[0]])), S.size));
  $('#te-size').addEventListener('change', (e) => { S.size = e.target.value; fitWindow(); });

  $('#te-tabs').addEventListener('click', (e) => { const b = e.target.closest('button'); if (b) { S.panel = b.dataset.v; drawPanel(); drawErrors(); } });
  $('#te-tabs').addEventListener('keydown', (e) => {
    const step = { ArrowRight: 1, ArrowLeft: -1 }[e.key];
    if (!step) return;
    const list = $$('#te-tabs button'), next = list[(list.findIndex((x) => x.dataset.v === S.panel) + step + list.length) % list.length];
    next.click();
    next.focus();
  });
  $('#te-checks').addEventListener('click', (e) => { const b = e.target.closest('[data-go]'); if (b) go(S.list[Number(b.dataset.go)]); });

  wirePanel();
  wirePointer();
  S.player.onDo = press;

  document.addEventListener('keydown', (e) => {
    if ($('#te').hidden || document.querySelector('dialog[open]')) return;
    const typing = e.target.matches?.('input, textarea, select');
    if ((e.ctrlKey || e.metaKey) && e.code === 'KeyZ' && !(typing && e.target.type !== 'range' && e.target.type !== 'color')) { e.preventDefault(); if (e.shiftKey) redo(); else undo(); return; }
    if ((e.ctrlKey || e.metaKey) && e.code === 'KeyY' && !typing) { e.preventDefault(); redo(); return; }
    if (typing || S.live) return;
    const el = e.target.closest?.('.pv-b');
    if (el && (e.key === 'Enter' || e.key === ' ') && el.dataset.b !== S.block) { e.preventDefault(); select(el.dataset.b); return; }
    if (!block() || !(el || document.activeElement === document.body)) return;
    const arrow = { ArrowLeft: ['w', -1], ArrowRight: ['w', 1], ArrowUp: ['h', -1], ArrowDown: ['h', 1] }[e.key];
    if (e.key === 'Escape') select(null);
    else if (e.key === 'Delete' || e.key === 'Backspace') { e.preventDefault(); removeBlock(); } else if ((e.ctrlKey || e.metaKey) && e.code === 'KeyD') { e.preventDefault(); copyBlock(); } else if (arrow) {
      e.preventDefault();
      if (e.shiftKey) change(() => resize(block(), ...arrow), { slide: true, key: 'arrow-size' }); else change(() => shift(page().blocks, block(), arrow[1]), { slide: true, key: 'arrow-move' });
      S.player.grid.querySelector('.sel')?.focus({ preventScroll: true });
    }
  });
  addEventListener('beforeunload', (e) => { if (saver.dirty && !S.readonly) { void saver.now(); e.preventDefault(); e.returnValue = ''; } });
  addEventListener('online', () => void saver.now());
}

/** The connection as colours <set> are for: the tab's own with the VPN, "off" without it. */
function worn(set) {
  const m = S.moment, phase = set === 'off' ? 'off' : 'on';
  if (m.phase === phase || instead(S.player.s.state)) return;
  clearTimeout(coming);
  m.race = null;
  if (phase === 'on') lively(m); else m.phase = 'off';
}

function wirePanel() {
  const box = $('#te-panel');
  box.addEventListener('input', (e) => {
    const t = e.target, d = t.dataset, type = (key, edit) => change(edit, { key, panel: false });
    if (d.f === 'art') {
      // Lamps stay under the characters they were on; a drawing pasted over the old one has none.
      type(`f/${S.block}/art`, () => { const b = block(); if (Math.abs(t.value.split('\n').length - String(b.art ?? '').split('\n').length) > 1) delete b.lit; b.art = t.value; });
    } else if (d.f) type(`f/${S.block}/${d.f}`, () => { block()[d.f] = t.value; });
    else if ('detail' in d) {
      const cols = Number(t.value), made = toSigns(source.image, cols);
      t.nextElementSibling.textContent = t.value;
      drawn.set(made.art, { image: source.image, cols });
      type(`detail/${S.block}`, () => { Object.assign(block(), made); });
      $('.te-art', box).value = block().art;
    }
    else if (d.cell) {
      const [i, j] = d.cell.split(':').map(Number);
      type(`cell/${S.block}/${d.cell}`, () => { const b = block(), rows = readRows(b.items, COLUMNS_OF[b.kind].length); rows[i][j] = cell(t.value); b.items = writeRows(rows); });
      if (/[\r\n|]/.test(t.value)) t.value = cell(t.value);
    } else if ('pageName' in d) type(`page/${S.page}`, () => { page().name = t.value; });
    else if (d.word) type(`word/${d.word}`, () => { S.data.words[d.word] = t.value; });
    else if (d.link) type(`link/${d.link}`, () => { S.data.links = { ...S.data.links, [d.link]: t.value.trim() }; });
    else if (d.color || (d.hex && /^#?[0-9a-f]{6}$/i.test(t.value.trim()))) {
      const key = d.color ?? d.hex, { set } = d, value = `#${t.value.trim().replace('#', '')}`.toUpperCase();
      // The window shows the moment these colours are for.
      if (S.data.look.off) worn(set);
      type(`color/${set}/${key}`, () => { S.data.look[set][key] = value; });
      const other = $(d.color ? `[data-hex="${key}"][data-set="${set}"]` : `[data-color="${key}"][data-set="${set}"]`, box);
      other.value = d.color ? value : value.toLowerCase();
    } else if (d.shape) { type(`shape/${d.shape}`, () => { S.data.look[d.shape] = Number(t.value); }); t.nextElementSibling.textContent = t.value; }
  });
  box.addEventListener('change', (e) => {
    const t = e.target, d = t.dataset;
    if ('pageIcon' in d) change(() => { page().icon = t.value; }, { panel: false });
    else if (d.font) change(() => { S.data.look[d.font] = t.value; }, { panel: false });
    else if ('lines' in d || 'cipher' in d) { const key = 'lines' in d ? 'lines' : 'cipher'; change(() => { if (t.checked) S.data.look[key] = true; else delete S.data.look[key]; }, { panel: false }); }
    else if ('off' in d) { const { look } = S.data; if (t.checked) worn('off'); change(() => { if (t.checked) look.off = nightOf(look.colors); else delete look.off; }); $('[data-off]', box)?.focus(); }
    else if (d.link && t.value.trim()) {
      // "t.me/x" as people type it.
      const full = d.link === 'mail' ? t.value.trim() : /^[a-z][a-z0-9+.-]*:/i.test(t.value.trim()) ? t.value.trim() : `https://${t.value.trim()}`;
      t.value = full;
      if (S.data.links[d.link] !== full) change(() => { S.data.links[d.link] = full; }, { key: `link/${d.link}`, panel: false });
    } else if (d.hex) t.value = S.data.look[d.set][d.hex].toUpperCase();
    else if (d.color || d.f === 'tap') drawPanel();
  });
  box.addEventListener('click', (e) => {
    const on = (name) => e.target.closest(`[data-${name}]`)?.dataset;
    let d;
    if ((d = on('look')) && block()) change(() => setLook(block(), d.look), { slide: true });
    else if ((d = on('tone'))) change(() => { block().tone = d.tone; });
    else if ((d = on('size'))) { const [k, by] = d.size.split(':'); change(() => resize(block(), k, Number(by)), { slide: true }); $(`[data-size="${d.size}"]`, box)?.focus(); } else if ((d = on('move'))) { change(() => shift(page().blocks, block(), Number(d.move)), { slide: true }); $(`[data-move="${d.move}"]`, box)?.focus(); } else if (on('copy')) copyBlock();
    else if (on('delete')) removeBlock();
    else if ((d = on('page-move'))) change(() => shift(S.data.pages, page(), Number(d.pageMove)));
    else if (on('page-delete')) change(() => { const i = S.data.pages.indexOf(page()); S.data.pages.splice(i, 1); Object.assign(S, { page: S.data.pages[Math.max(0, i - 1)].id, block: null }); });
    else if ((d = on('palette'))) change(() => { const c = S.data.look.colors; Object.assign(c, palettes(c.accent)[Number(d.palette)][1]); });
    else if (on('row-add')) { change(() => { const b = block(), width = COLUMNS_OF[b.kind].length, rows = readRows(b.items, width); rows.push(new Array(width).fill('')); b.items = `${writeRows(rows)}${rows.length === 1 ? ' ' : ''}`; }); const n = readRows(block().items, 2).length; $(`[data-cell="${n - 1}:0"]`, box)?.focus(); } else if ((d = on('row'))) {
      const [i, by] = d.row.split(':');
      change(() => { const b = block(), rows = readRows(b.items, COLUMNS_OF[b.kind].length), row = rows[Number(i)]; if (by === 'x') rows.splice(Number(i), 1); else shift(rows, row, Number(by)); b.items = writeRows(rows); });
    } else if (on('upload') || on('signs')) $('#te-file').click();
    else if (on('unpicture')) change(() => { delete block().src; });
    else if ((d = on('use'))) change(() => { block().src = d.use; });
    else if ((d = on('link-to'))) go({ page: null, block: null, field: `links.${d.linkTo}` });
  });
  $('#te-file').addEventListener('change', async (e) => {
    const file = e.target.files[0], id = S.block, at = S.page;
    e.target.value = '';
    if (!file || !id) return;
    if (block()?.kind === 'ascii') {
      try {
        const [image] = await Promise.all([readPicture(file), loadSigns().catch(() => { throw new Error('Не загрузились символы. Проверьте связь и попробуйте ещё раз.'); })]), cols = 96, made = toSigns(image, cols);
        if (!made) throw new Error('На картинке нечего рисовать: она одного цвета.');
        const b = S.data.pages.find((p) => p.id === at)?.blocks.find((x) => x.id === id);
        if (b) { drawn.set(made.art, { image, cols }); change(() => { Object.assign(b, made); if (b.title === BLOCKS.ascii.fill.title) b.title = ''; }); }
      } catch (err) { toast(err.message); }
      return;
    }
    const btn = $('[data-upload]', box);
    try {
      await busy(btn, async () => {
        const made = await prepare(file);
        const { picture } = await api.upload('/api/partner/upload?slot=tab', made.blob, { type: made.blob.type });
        S.sizes.set(picture.sha256, picture.size);
        change(() => { const name = nameFor(picture); S.pictures[name] = picture.sha256; const b = S.data.pages.find((p) => p.id === at)?.blocks.find((x) => x.id === id); if (b) b.src = name; });
      }, 'Загружаем');
    } catch (err) {
      toast(err instanceof ApiError ? err.fields?.file ?? err.message : err.message);
    }
    drawPanel();
    drawErrors();
  });
}

// ---------------------------------------------------------------- the start: what to begin with

let minis = [];
function showStart(back) {
  const brand = { brand: S.info.partner.brand, links: S.info.partner.links };
  for (const id of ['#te', '#te-acts', '#te-loading', '#te-error']) $(id).hidden = true;
  $('#te-start').hidden = false;
  $('#te-start-back').hidden = !back;
  put($('#te-cards'), TEMPLATES.map((t, i) => `<button type="button" class="te-card" data-template="${i}"><span class="te-mini"><span></span></span><b>${t.name}</b><span>${t.about}</span></button>`).join(''));
  minis = $$('.te-mini > span').map((root, i) => {
    const p = new Player(root, lively(makeMoment(S.world, S.about)));
    root.inert = true;
    p.show(fromTemplate(TEMPLATES[i].tab, brand));
    return p;
  });
  fitMinis();
}
function fitMinis() {
  for (const p of minis) { const box = p.root.parentElement; p.root.style.transform = `scale(${box.clientWidth / 1180})`; p.draw(); }
}

/** <now> ({data, pictures}) is the tab on the page from here on. */
function take(now, { picked = false } = {}) {
  Object.assign(S, { data: complete(now.data), pictures: { ...now.pictures }, block: null, panel: 'block' });
  S.page = S.data.pages[0].id;
  $('#te-start').hidden = true;
  $('#te-loading').hidden = true;
  $('#te').hidden = false;
  $('#te-acts').hidden = S.readonly;
  minis = [];
  $('#te-cards').innerHTML = '';
  $('#te-cards').was = null;
  fitWindow();
  if (picked) changed();
  draw();
}

// ---------------------------------------------------------------- loading

function fail(title, text, { cabinet = false } = {}) {
  for (const id of ['#te', '#te-acts', '#te-loading', '#te-start']) $(id).hidden = true;
  const box = $('#te-error');
  box.hidden = false;
  $('[data-title]', box).textContent = title;
  $('[data-text]', box).textContent = text;
  $('[data-cabinet]', box).hidden = !cabinet;
  $('[data-retry]', box).hidden = cabinet;
}

async function load() {
  $('#te-error').hidden = true;
  $('#te-loading').hidden = false;
  try {
    const who = await me(ROOT);
    const watch = new URLSearchParams(location.search).get('partner');
    S.readonly = Boolean(watch && isMod(who.account));
    const [info, world] = await Promise.all([S.readonly ? forModerator(watch) : api.get('/api/partner/tab'), fetch('/assets/tab/world.json').then((r) => { if (!r.ok) throw new ApiError('unavailable', 'Не загрузилась карта. Попробуйте ещё раз.'); return r.json(); })]);
    if (!info.partner) { fail('Сначала сохраните партнёра', 'Вкладке нужны ваше имя, цвет и ссылка на подписку. Они указываются в «Моём партнёре», это минута.', { cabinet: true }); return; }
    S.info = info;
    S.world = world;
    S.about = { name: info.partner.name, mark: info.partner.mark ? picUrl(info.partner.mark) : null, names: info.servers, picture: (name) => (name && S.pictures[name] ? picUrl(S.pictures[name]) : null) };
    if (S.about.mark) S.about.tile = await tileOf(S.about.mark);
    for (const p of info.pictures) S.sizes.set(p.sha256, p.size);
    S.moment = lively(makeMoment(world, S.about));
    $('#te-title').textContent = `Вкладка «${info.partner.name}»`;
    document.title = `Вкладка «${info.partner.name}» · V2pn`;
    if (!S.player) { S.player = new Player($('#te-tab'), S.moment); wire(); new ResizeObserver(fitWindow).observe($('#te-stage')); new ResizeObserver(fitMinis).observe($('#te-cards')); } else S.player.m = S.moment;
    document.documentElement.classList.toggle('te-watch', S.readonly);
    if (S.readonly) { S.live = true; $('.te-back').href = '/admin/'; $('.te-back').lastChild.textContent = 'Модерация'; }
    const unsaved = S.readonly ? null : kept();
    const now = unsaved ?? info.draft ?? info.published;
    if (now) take(now, { picked: Boolean(unsaved) }); else if (S.readonly) fail('Вкладки нет', 'У этого партнёра обычный вид V2pn.'); else showStart(false);
    if (!S.readonly && !info.servers && info.partner.subscription) void realServers(info.partner.subscription);
  } catch (e) {
    fail(e.code === 'offline' ? 'Нет связи' : 'Не загрузилось', e.message);
  }
}

/** A partner saved before the hub kept the names of servers: asked once, in the background. */
async function realServers(subscription) {
  try {
    const { check } = await api.post('/api/partner/check', { subscription }, { timeout: 40000 });
    if (!check.servers?.names?.length) return;
    S.about.names = check.servers.names;
    const fresh = makeMoment(S.world, S.about);
    Object.assign(S.moment, { servers: fresh.servers, chosen: fresh.chosen, fav: fresh.fav });
    if (!$('#te').hidden) draw();
  } catch { /* the sample stays */ }
}

async function forModerator(id) {
  const { partner } = await api.get(`/api/mod/partners/${encodeURIComponent(id)}`);
  const { look } = partner;
  return { partner: { id: partner.id, name: look.name || partner.name, state: partner.state, domains: partner.domains, brand: look.brand, mark: look.mark, links: look.links ?? {} }, servers: null, published: look.tab ?? null, draft: null, rev: 0, room: 8, size: 0, pictures: [] };
}

$('[data-retry]').addEventListener('click', load);
$('#te-start-back').addEventListener('click', () => { $('#te-start').hidden = true; $('#te').hidden = false; $('#te-acts').hidden = false; fitWindow(); });
$('#te-cards').addEventListener('click', (e) => {
  const card = e.target.closest('[data-template]');
  if (!card) return;
  if (S.data) S.steps.mark(snapshot());
  S.info.draft ??= {};
  take({ data: fromTemplate(TEMPLATES[Number(card.dataset.template)].tab, { brand: S.info.partner.brand, links: S.info.partner.links }), pictures: {} }, { picked: true });
});
document.fonts?.addEventListener('loadingdone', () => { for (const p of minis) p.refont(); if (S.data && !$('#te').hidden) S.player.refont(); });
setInterval(() => { if (!$('#te').hidden && S.data) S.player.second(); }, 1000);
load();
