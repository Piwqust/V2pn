// The blocks of a provider's tab: what each is called in the editor, how large it is, which fields it has, and how V2pn
// draws it (TabBlocksLive.cs, TabBlocksServers.cs, TabBlocksRest.cs: the same sizes, words and order of parts). Every word
// of a provider goes through esc(): nothing it writes becomes markup. What a press does is named in data-do and run by
// the player's host.
import { icon } from './icons.js';
import { big, bytes, checkOf, dateIn, instead, mainLabel, many, payment, renew } from './sample.js';

export const esc = (s) => String(s ?? '').replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[c]);
const clamp = (v, a, b) => Math.min(b, Math.max(a, v));

/** "a | b | c" lines as rows of trimmed cells, empty ones left out (V2pnTabReader.Rows). */
export const rowsOf = (text) => String(text ?? '').split('\n').map((l) => l.split('|').map((c) => c.trim())).filter((r) => r[0]).slice(0, 24);

let pen = null;
/** The width of <text> in <font>; without a page (tests) a rough guess. */
export function textWidth(text, font) {
  if (!pen && typeof document !== 'undefined') pen = document.createElement('canvas').getContext('2d');
  if (!pen) return text.length * 8;
  pen.font = font;
  return pen.measureText(text).width;
}
const linesOf = (text, font, room) => {
  let n = 1, line = '';
  for (const word of String(text).split(' ')) {
    const next = line ? `${line} ${word}` : word;
    if (line && textWidth(next, font) > room) { n++; line = word; } else line = next;
  }
  return n;
};

// ---------------------------------------------------------------- parts

const flag = (code, width = 24) => (code ? `<img class="pv-fl" src="/assets/tab/flags/${esc(code.toLowerCase())}.png" alt="" style="width:${width}px;height:${Math.round(width * 0.72)}px;border-radius:${width > 30 ? 5 : 3}px">` : '');
const bar = (share) => `<i class="pv-bar"><i style="width:${clamp(share, 0, 1) * 100}%"></i></i>`;
const push = (text, act, { height = 44, size = 14, quiet = false, wide = true } = {}) => `<button type="button" class="pv-push${quiet ? ' quiet' : ''}${wide ? ' wide' : ''}" data-do="${esc(act)}" style="height:${height}px;font-size:${size}px;--rr:${height / 2}px"><span>${esc(text)}</span></button>`;
const top = (c, remark = '') => (c.b.title || remark ? `<div class="pv-top"><b>${esc(c.b.title)}</b>${remark && c.w >= 330 ? `<span class="m">${esc(remark)}</span>` : ''}</div>` : '');
const column = (c, head, body, foot = '', cls = '') => `<div class="pv-col ${cls}" style="padding:${c.pad}px">${head}<div class="pv-body">${body}</div>${foot}</div>`;
const away = (c, text) => column(c, top(c), `<p class="m big">${esc(text)}</p>`, c.s.state.hasCabinet ? push('Открыть кабинет', 'cabinet', { wide: false }) : '');
/** A number as large as its place lets it be; <live> is refreshed every second, <words> stand after it in ordinary letters. */
const number = (c, { text = '', live = '', size, room = c.w - 2 * c.pad, words = null }) => `<b class="pv-num" data-size="${size.toFixed(1)}" data-room="${room.toFixed(0)}"${live ? ` data-live="${live}"` : ` data-text="${esc(text)}"`}${words == null ? '' : ` data-words="${esc(words)}"`}></b>`;

/** A place for what is drawn with characters (alive.js), <inset> pixels from the edges of the tile or filling what is left of a column. */
const sign = (name, inset = null, more = '') => `<div class="pv-sign${inset == null ? ' fills' : ''}"${inset == null ? '' : ` style="inset:${inset}px"`}${more}><canvas data-sign="${name}" aria-hidden="true"></canvas></div>`;
/** Words that may change as a cipher does (tab.look.cipher). */
const cipher = (key, text) => `data-cipher="${key}" data-says="${esc(text)}"`;

const signal = (ms) => `<i class="pv-sig" data-q="${ms <= 0 ? 0 : ms < 100 ? 3 : ms < 250 ? 2 : 1}"><i></i><i></i><i></i></i>`;
const phaseWord = (s, words) => (s.phase === 'on' ? words.on : s.phase === 'wait' ? words.wait : words.off);

// ---------------------------------------------------------------- the list

const TITLE = ['title', 'Заголовок', 'line', 60];

// What a new drawing starts with: a padlock whose keyhole lights up.
const LOCK = ['    ______', '   /      \\', '  |        |', '  |        |', ' _|________|_', '|############|', '|####****####|', '|####****####|', '|#####**#####|', '|#####**#####|', '|############|', ' \\__________/'];
const LOCK_LIT = ['', '', '', '', '', '', '000001111', '000001111', '00000011', '00000011'];

/**
 * name, icon; looks {key: name}; size [w, h] when added and least [w, h] (smaller loses its words); fill: what a new one
 * starts with; fields: [key, name, kind, limit]; about: where what it shows comes from. draw(c): c is {b, w, h, pad, tab,
 * paint, f, s}: the block, its size in pixels, the tab, its colours, this tile's fill and the moment.
 */
export const BLOCKS = {
  connect: {
    name: 'Подключение', icon: 'power', looks: { panel: 'Панель', switch: 'Тумблер', round: 'Круглая', line: 'Строка', lever: 'Рубильник' }, size: [5, 4], least: { panel: [3, 3], switch: [3, 3], round: [3, 4], line: [6, 1], lever: [3, 5] }, fields: [],
    about: 'V2pn сам знает, включён ли VPN. Когда подключиться нельзя, кнопка предложит то, что поможет: продлить или войти. Слова меняются во вкладке «Вид».',
    draw: connect,
  },
  servers: {
    name: 'Серверы', icon: 'globe', looks: { table: 'Таблица', cards: 'Карточки', list: 'Список', race: 'С гонкой' }, size: [8, 8], least: [4, 3], fill: { title: 'Серверы' }, fields: [TITLE],
    about: 'Серверы приходят из подписки. Город и страну V2pn узнаёт по названию сервера, отклик меряет сам.',
    draw: servers,
  },
  map: {
    name: 'Карта', icon: 'map', looks: { map: 'Карта', globe: 'Глобус из символов' }, size: [7, 5], least: { map: [3, 2], globe: [3, 4] }, fields: [],
    about: 'Точки стоят там, где ваши серверы. Нажатие на точку подключает, на глобусе можно нажать и на страну. Глобус крутится мышью.',
    draw: (c) => (lookOf(c.b) === 'globe' ? sign('globe', c.pad, ' role="img" aria-label="Глобус с серверами"') : '<div class="pv-map"><canvas data-map></canvas><div class="pv-hits"></div></div>'),
  },
  route: {
    name: 'Путь трафика', icon: 'route', size: [12, 2], least: [5, 1], fields: [TITLE],
    about: 'Показывает, кто что видит. Меняется вместе с подключением.',
    draw: route,
  },
  speed: {
    name: 'График', icon: 'pulse', looks: { speed: 'Скорость', ping: 'Отклик', 'speed-ascii': 'Скорость в ASCII', 'ping-ascii': 'Отклик в ASCII', 'board-ascii': 'Табло скорости' }, size: [5, 3], least: [3, 2], fill: { title: 'Скорость' }, fields: [TITLE],
    about: 'V2pn меряет сам, последние полторы минуты.',
    draw: graph,
  },
  stat: {
    name: 'Одна цифра', icon: 'hash', looks: { left: 'Остаток', days: 'Дней', ping: 'Отклик', down: 'Скорость', time: 'Время' }, size: [3, 2], least: [2, 1], fields: [['title', 'Подпись под цифрой', 'line', 60]],
    about: 'Остаток и срок приходят из подписки, остальное V2pn меряет сам. Без своей подписи V2pn поставит свою.',
    draw: stat,
  },
  usage: {
    name: 'Расход по дням', icon: 'chart', size: [8, 4], least: [4, 2], fill: { title: 'Расход по дням' }, fields: [TITLE],
    about: 'V2pn считает по тому, что сообщает ваша панель. Первые дни появятся на следующий день.',
    draw: usage,
  },
  plan: {
    name: 'Подписка', icon: 'card', size: [4, 4], least: [3, 3], fields: [['title', 'Название тарифа', 'line', 60], ['button', 'Надпись на кнопке', 'line', 24]],
    about: 'Срок и трафик приходят из подписки. Кнопка ведёт на оплату, а если её нет, то в кабинет.',
    draw: plan,
  },
  tariffs: {
    name: 'Тарифы', icon: 'card', size: [8, 4], least: [4, 3],
    fill: { title: 'Тарифы', items: 'Месяц | 249 ₽ | 3 устройства\nПолгода | 1 190 ₽ | 5 устройств\nГод | 1 990 ₽ | 10 устройств' },
    fields: [TITLE, ['items', 'Тарифы', 'rows', 5], ['note', 'Примечание справа', 'line', 40], ['button', 'Надпись на кнопке', 'line', 24]],
    about: 'Цены вы пишете здесь, а платят на вашем сайте. Без ссылки на оплату блок станет кнопкой в кабинет.',
    draw: tariffs,
  },
  devices: {
    name: 'Устройства', icon: 'pc', size: [5, 4], least: [3, 2], fill: { title: 'Устройства' }, fields: [TITLE],
    about: 'Список устройств хранится у вас, поэтому здесь кнопка в кабинет.',
    draw: (c) => away(c, 'Список устройств хранится у провайдера.'),
  },
  modes: {
    name: 'Чем займёмся', icon: 'all', size: [7, 6], least: [4, 3],
    fill: { title: 'Чем займёмся?', items: 'Кино | film | best | без рывков\nИгры | game | best | самый быстрый\nЗвонки | phone | best | ровный отклик\nВсё сразу | all | best | сервер выберет V2pn' },
    fields: [TITLE, ['items', 'Плитки', 'rows', 6]],
    about: 'Нажатие подключает к самому быстрому серверу страны, которую вы выбрали.',
    draw: modes,
  },
  news: {
    name: 'Новости', icon: 'bell', size: [5, 4], least: [3, 2], fill: { title: 'Новости', items: 'Сегодня | Вкладка работает прямо в V2pn' }, fields: [TITLE, ['items', 'Новости', 'rows', 12]],
    about: 'Сверху встанет объявление из подписки (announce), если панель его присылает. Ниже то, что вы напишете здесь.',
    draw: news,
  },
  diag: {
    name: 'Проверка связи', icon: 'ok', looks: { list: 'Список', chain: 'Цепочка' }, size: [6, 5], least: { list: [4, 4], chain: [8, 3] }, fill: { title: 'Не работает? Проверим' }, fields: [TITLE],
    about: 'V2pn проверяет по порядку и называет, что сломалось. Если помочь можете только вы, кнопка ведёт в поддержку.',
    draw: diag,
  },
  help: {
    name: 'Связаться', icon: 'chat', size: [6, 3], least: [3, 2], fill: { title: 'Написать нам', note: 'обычно отвечаем за 10 минут' }, fields: [TITLE, ['note', 'Когда отвечаете', 'line', 40]],
    about: 'Чат и почта берутся из вкладки «Ссылки». Версию V2pn и ошибку человеку копировать не нужно, это делает V2pn.',
    draw: help,
  },
  faq: {
    name: 'Вопросы', icon: 'help', size: [12, 3], least: [4, 2],
    fill: { title: 'Частые вопросы', items: 'Как подключить телефон? | Откройте кабинет на телефоне, там есть инструкция.\nПочему упала скорость? | Вечером серверы заняты. Выберите другой.' },
    fields: [TITLE, ['items', 'Вопросы', 'rows', 12]], about: 'Открыт всегда один ответ.',
    draw: faq,
  },
  options: {
    name: 'Настройки', icon: 'gear', size: [6, 4], least: [4, 2], fill: { title: 'Настройки' }, fields: [TITLE],
    about: 'Четыре настройки самой V2pn, о которых чаще всего спрашивают.',
    draw: options,
  },
  text: {
    name: 'Текст', icon: 'text', size: [6, 2], least: [2, 1], fill: { title: 'Заголовок', body: 'Пара слов от вас.' }, fields: [TITLE, ['body', 'Текст', 'text', 400]],
    about: 'Ссылки в тексте не нажимаются. Для них есть блок «Кнопка».',
    draw: (c) => `<div class="pv-col scroll" style="padding:${c.pad}px"><div class="pv-text"><h2 style="font-size:${clamp(c.h * 0.22, 20, 34).toFixed(1)}px">${esc(c.b.title)}</h2><p class="m">${esc(c.b.body)}</p></div></div>`,
  },
  button: {
    name: 'Кнопка', icon: 'button', size: [4, 2], least: [2, 1], fill: { title: 'Открыть кабинет', tap: 'cabinet', tone: 'accent' }, fields: [['title', 'Надпись', 'line', 60], ['tap', 'Что делает', 'tap']],
    about: 'Вкладка может попросить V2pn только об этих пяти вещах.',
    draw: button,
  },
  picture: {
    name: 'Картинка', icon: 'image', size: [4, 4], least: [2, 1], fields: [['src', 'Картинка', 'picture'], ['title', 'Что на ней (для тех, кто не видит)', 'line', 60]],
    about: 'PNG или JPG. Картинка заполняет блок целиком, края могут обрезаться.',
    draw: (c) => { const url = c.s.picture(c.b.src); return url ? `<img class="pv-pic" src="${esc(url)}" alt="${esc(c.b.title)}">` : `<div class="pv-none">${icon('image', 28)}<span>Картинка не выбрана</span></div>`; },
  },
  ascii: {
    name: 'ASCII-рисунок', icon: 'hash', looks: { state: 'Загорается с VPN', always: 'Горит всегда', wires: 'С током по линиям', fly: 'Улетает в чат' }, size: [4, 5], least: [2, 2],
    fill: { title: 'Замок', art: LOCK.join('\n'), lit: LOCK_LIT.join('\n') },
    fields: [['art', 'Рисунок', 'art'], ['title', 'Что на нём (для тех, кто не видит)', 'line', 60]],
    about: 'Рисунок из обычных символов. V2pn рисует их сама: картинка весит пару килобайт, остаётся чёткой в любом размере и не обрезается. Цветные места берут ваш главный цвет. «С током» пускает ток по линиям рисунка, пока VPN включён. «Улетает» уносит рисунок через окно, когда человек открывает ваш чат.',
    draw: ascii,
  },
  qr: {
    name: 'QR-код', icon: 'mob', size: [3, 5], least: [3, 4], fill: { title: 'Подключить телефон' }, fields: [TITLE],
    about: 'В коде ссылка на подписку самого человека, её вставляет V2pn. Пока человек не нажмёт кнопку, код спрятан, а через минуту прячется снова. Здесь показан пример.',
    draw: (c) => column(c, top(c.b.title ? c : { ...c, b: { ...c.b, title: 'Подключить телефон' } }), sign('qr'), `<div style="margin-top:12px">${push(c.s.qr ? 'Спрятать' : 'Показать QR-код', 'qr')}</div>`, 'signs'),
  },
};
export const TAPS = { toggle: 'Включить или выключить VPN', best: 'Подключить к самому быстрому', pay: 'Открыть оплату', cabinet: 'Открыть кабинет', support: 'Написать в поддержку' };
export const TONES = { card: 'Карточка', ink: 'Цвет текста', accent: 'Главный цвет', extra: 'Второй цвет', none: 'Без фона' };
export const lookOf = (b) => b.look || Object.keys(BLOCKS[b.kind]?.looks ?? { '': 1 })[0];
export const leastOf = (b) => { const least = BLOCKS[b.kind]?.least ?? [2, 1]; return Array.isArray(least) ? least : least[lookOf(b)] ?? [2, 1]; };

// ---------------------------------------------------------------- the live ones

function connect(c) {
  const { s, tab } = c, w = tab.words, what = instead(s.state), look = lookOf(c.b);
  const says = what ? big(s.state) : phaseWord(s, w);
  const word = what ? mainLabel(what, w) : s.phase === 'on' ? w.stop : s.phase === 'wait' ? w.cancel : w.go;
  const act = what ?? 'toggle', quiet = !what && s.phase === 'on' && look !== 'switch' && look !== 'round';
  const size = look === 'line' ? 20 : what ? clamp(c.w * 0.1, 20, 44) : clamp(Math.min(c.w, c.h) * 0.11, 22, 44);
  const high = Math.ceil(size * 1.24);
  const words = `<b class="pv-says" ${cipher('big', says)} style="font-size:${size.toFixed(1)}px;line-height:${high}px">${esc(says)}</b>`;
  const v = s.server;
  if (look === 'lever') return lever(c, { what, word, act, says });
  const at = v ? `<button type="button" class="pv-at" data-do="${s.hasServers ? 'servers' : ''}">${flag(v.code)}<span>${esc(v.country && v.country !== v.city ? `${v.city}, ${v.country}` : v.city)}</span></button>` : '';
  const dot = `<i class="pv-dot" data-p="${s.works ? 'on' : s.phase}"></i>`;
  const time = '<span class="m tn" data-live="time"></span>';
  if (look === 'line') {
    return `<div class="pv-line" style="padding:0 ${c.pad}px">${dot}${words}${c.w >= 560 ? at : ''}<span class="sp"></span>${c.w >= 430 ? time : ''}${push(word, act, { wide: false, quiet, size: 16 })}</div>`;
  }
  if (look === 'switch') {
    const track = clamp(c.h * 0.34, 56, 110), way = c.w - 2 * c.pad - track;
    const x = what || s.phase === 'off' ? 0 : s.phase === 'on' ? way : way / 2;
    return `<div class="pv-sw" style="padding:${c.pad}px"><div>${words}${at}</div>
      <button type="button" class="pv-track${!what && s.phase === 'on' ? ' on' : ''}" data-do="${act}" aria-label="${esc(word)}" style="height:${track}px;border-radius:${track / 2}px"><i style="width:${track - 12}px;height:${track - 12}px;transform:translateX(${x.toFixed(1)}px)">${icon('power', 26)}</i></button>
      ${what ? push(word, act, { size: 16 }) : `<div class="pv-two"><span class="m">Время</span>${time}</div>`}</div>`;
  }
  if (look === 'round') {
    const side = Math.round(Math.max(80, Math.min(c.w - 2 * c.pad, c.h - 150)));
    return `<div class="pv-round" style="padding:${c.pad}px"><button type="button" class="pv-ring" data-p="${what ? 'off' : s.phase}" data-do="${act}" style="width:${side}px;height:${side}px"><svg viewBox="0 0 ${side} ${side}"><circle cx="${side / 2}" cy="${side / 2}" r="${side / 2 - 4}"/><circle class="go" cx="${side / 2}" cy="${side / 2}" r="${side / 2 - 4}" pathLength="100"/></svg><span style="font-size:${clamp(side * 0.1, 13, 22).toFixed(1)}px">${esc(word)}</span></button><div>${words}${at}</div></div>`;
  }
  const low = c.h < 300, gap = low ? 8 : 12, button = low ? 46 : 54;
  const above = 20 + (low ? 4 : 10) + linesOf(says, `600 ${size}px ${c.paint.head}`, c.w - 2 * c.pad) * high + gap + 22;
  const facts = c.h - 2 * c.pad - button - 12 - 3 * 42 - 16 >= above;
  const sees = s.phase === 'off' ? 'ваш адрес' : s.works ? '203.0.113.41' : '—';
  return `<div class="pv-tile" style="padding:${c.pad}px"><div class="pv-two start" style="margin-bottom:${low ? 4 : 10}px">${dot}${time}</div>${words}<div style="margin-top:${gap}px">${at}</div><span class="sp"></span>
    ${facts ? `<dl${what ? ' style="opacity:.45"' : ''}><div><dt>Сайты видят</dt><dd ${cipher('sees', sees)}>${sees}</dd></div><div><dt>Отклик</dt><dd data-live="pingms"></dd></div><div><dt>Скорость</dt><dd data-live="down"></dd></div></dl>` : ''}
    ${push(word, act, { height: button, size: 16, quiet })}</div>`;
}

/** The switch on a wall (TabLeverBlock): the state over it, the address sites see under it. */
function lever(c, { what, word, act, says }) {
  const { s, tab } = c, w = tab.words, v = s.server, room = c.w - 2 * c.pad, place = v ? `${v.city}, ${v.ms} мс` : '';
  let px = clamp(Math.min(c.w, c.h) * 0.1, 20, 42);
  // The three words of the provider share one size; V2pn's own may take two lines.
  if (what) px = Math.min(px, 26); else for (const text of [w.on, w.off, w.wait]) { const wide = textWidth(text, `600 ${px}px "${c.paint.head}"`); if (wide > room) px = Math.max(16, Math.floor((px * room) / wide)); }
  const under = what ? place : s.race ? 'Ищем самый быстрый сервер' : s.phase === 'off' ? 'Потяните рубильник вверх' : place;
  const sees = s.phase === 'off' ? 'ваш адрес' : s.works ? '203.0.113.41' : '—';
  return `<div class="pv-lever" style="padding:${c.pad}px"><div class="pv-two start"><i class="pv-dot" data-p="${s.works ? 'on' : s.phase}"></i><span class="m tn" data-live="time"></span></div>
    <b class="pv-says" ${cipher('big', says)} style="font-size:${px.toFixed(1)}px;line-height:${Math.ceil(px * 1.22)}px">${esc(says)}</b>${c.h >= 260 ? `<span class="m pv-under" ${cipher('under', under)}>${esc(under)}</span>` : ''}
    <button type="button" class="pv-pull" data-do="${act}" aria-label="${esc(word)}">${sign('lever')}</button>
    ${what ? push(word, act, { height: 46, size: 15 }) : c.h >= 320 ? `<dl><div><dt>Сайты видят</dt><dd ${cipher('sees', sees)}>${sees}</dd></div></dl>` : ''}</div>`;
}

/** The race (TabRace): the rows are lanes until the answers are in, who has answered goes up. */
function lanes(c) {
  const { race } = c.s, ms = (v) => race.answers.get(v.id)?.ms ?? 0, order = (v) => (ms(v) > 0 ? ms(v) : ms(v) === 0 ? 1e6 : 2e6);
  return `<div class="pv-col" style="padding:${c.pad}px"><div class="pv-top"><b>Кто ответит первым</b></div><div class="pv-body scroll pv-rows"${c.f.bare ? ` style="--reach:${Math.min(12, Math.floor(c.paint.gap * 0.6))}px"` : ''}>${[...race.list].sort((a, b) => order(a) - order(b)).map((v) => `<div class="pv-row plain pv-lane${race.first === v.id ? ' on' : ''}">${flag(v.code) || '<span style="width:24px"></span>'}<span class="nm">${esc(v.city)}</span>${ms(v) ? `<span class="m tn">${ms(v) > 0 ? `${ms(v)} мс` : 'не отвечает'}</span>` : sign(`lane:${v.id}`)}</div>`).join('')}</div></div>`;
}

function servers(c) {
  if (lookOf(c.b) === 'race' && c.s.race) return lanes(c);
  const { s } = c, race = lookOf(c.b) === 'race', look = race ? 'list' : lookOf(c.b), narrow = c.w < 560, dim = instead(s.state) ? ' dim' : '';
  const find = s.q.trim().toLowerCase();
  const shown = s.servers.filter((v) => (s.filter === 'all' || s.fav.has(v.id)) && (!find || `${v.city} ${v.country ?? ''}`.toLowerCase().includes(find)));
  const on = (v) => (s.server?.id === v.id && !dim ? ' on' : '');
  const none = `<p class="m pv-empty">${s.filter === 'fav' && !find ? 'Отметьте сервер звёздочкой, и он появится здесь.' : 'Ничего не нашлось. Попробуйте другой город.'}</p>`;
  const chips = [['all', 'Все'], ['fav', 'Избранное']].map(([k, n]) => `<button type="button" class="pv-chip${s.filter === k ? ' on' : ''}" data-do="filter:${k}">${n}</button>`).join('');
  const tools = race ? `<button type="button" class="pv-push wide pv-find${dim}" data-do="race"${dim ? ' disabled' : ''}><span>Найти самый быстрый</span></button>` : look === 'list' ? '' : `<div class="pv-tools${c.w < 420 ? ' under' : ''}" style="--find:${narrow ? 170 : 260}px"><label>${icon('search', 16)}<input data-in="q" value="${esc(s.q)}" placeholder="Город или страна" aria-label="Город или страна"></label><span>${chips}</span></div>`;
  const ms = (v) => `${signal(v.ms)}<span class="tn">${v.ms} мс</span>`;
  let list;
  if (look === 'cards') {
    const room = c.w - 2 * c.pad, gap = c.paint.gap, across = Math.max(1, Math.floor((room + gap) / (Math.max(150, room * 0.2) + gap)));
    list = `<div class="pv-cards${dim}${c.f.bare ? ' bare' : ''}" style="gap:${gap}px;grid-template-columns:repeat(${across},minmax(0,1fr))">${shown.map((v) => `<button type="button" class="pv-card${on(v)}" data-do="server:${v.id}">${flag(v.code, 34)}<b>${esc(v.city)}</b><span class="m">${esc(v.country && v.country !== v.city ? v.country : '\u00a0')}</span><span class="pv-ms">${ms(v)}</span></button>`).join('')}</div>`;
  } else {
    const rows = shown.map((v, i) => {
      const line = i > 0 && !on(v) && !on(shown[i - 1]) ? ' ln' : '';
      if (look === 'list') return `<button type="button" class="pv-row plain${on(v)}${line}" data-do="server:${v.id}">${flag(v.code)}<span class="nm">${esc(v.city)}</span><span class="m tn">${v.ms} мс</span></button>`;
      return `<div class="pv-row${on(v)}${line}"><button type="button" class="hit" data-do="server:${v.id}" aria-label="${esc(v.city)}, ${v.ms} мс"></button><span class="pl">${flag(v.code)}<b>${esc(v.city)}</b>${narrow || !v.country || v.country === v.city ? '' : `<span class="m">${esc(v.country)}</span>`}</span><span class="pv-ms">${ms(v)}</span>${v.pool ? '' : `<button type="button" class="pv-star${s.fav.has(v.id) ? ' on' : ''}" data-do="fav:${v.id}" aria-label="В избранное">${icon('star', 17)}</button>`}</div>`;
    }).join('');
    const head = look === 'table' ? '<div class="pv-th m"><span>Сервер</span><span>Отклик</span></div>' : '';
    return `<div class="pv-col" style="padding:${c.pad}px">${top(c)}${tools}${narrow ? head.replace('pv-th', 'pv-th narrow') : head}<div class="pv-body scroll pv-rows${narrow ? ' narrow' : ''}${dim}"${c.f.bare ? ` style="--reach:${Math.min(12, Math.floor(c.paint.gap * 0.6))}px"` : ''}>${rows || none}</div></div>`;
  }
  return `<div class="pv-col" style="padding:${c.pad}px">${top(c)}${tools}<div class="pv-body scroll">${shown.length ? list : none}</div></div>`;
}

function route(c) {
  const { s } = c, v = s.server, on = s.works;
  const stop = (a, b, head = true) => `<div><b class="${head ? 'h' : ''}">${esc(a)}</b><span class="m">${esc(b)}</span></div>`;
  return column(c, top(c), `<div class="pv-route${on ? ' on' : ''}">${stop('Вы', 'ваш адрес')}<i>${c.w >= 460 && v ? `<em class="m tn">${v.ms} мс</em>` : ''}</i>${stop(v?.city ?? '—', on ? 'шифрует' : s.phase === 'wait' ? c.tab.words.wait : 'в стороне')}<i></i>${stop('Сайты', on ? 'видят сервер' : s.phase === 'off' ? 'видят вас' : '—')}</div>`, '', 'center');
}

function graph(c) {
  const look = lookOf(c.b);
  if (look === 'board-ascii') return column(c, top(c), sign('board').replace('<canvas', `<canvas data-cell="${(clamp(Math.min(c.h * 0.46, c.w * 0.2) / 7, 5, 13)).toFixed(2)}"`), '', 'signs');
  const ping = look.startsWith('ping'), signs = look.endsWith('-ascii'), size = clamp(Math.min(c.w, c.h) * 0.17, 26, 46), room = c.w - 2 * c.pad;
  const up = !ping && c.w >= 330 ? `<span class="m tn" data-live="up" style="margin-bottom:${Math.round((size - 14) * 0.25)}px"></span>` : '';
  return `<div class="pv-graph"><div style="padding:${c.pad}px ${c.pad}px 0">${top(c)}<div class="pv-two base">${number(c, ping ? { live: 'ping', size, room, words: c.w < 230 ? 'мс' : 'мс до сервера' } : { live: 'downw', size, room, words: '' })}${up}</div></div><div class="pv-chart"${signs ? ` style="margin:8px ${c.pad}px ${c.pad}px"` : ''}><canvas data-graph="${ping ? 'ping' : 'speed'}"${signs ? ' data-signs' : ''}></canvas></div></div>`;
}

function ascii(c) {
  if (!String(c.b.art ?? '').trim()) return `<div class="pv-none">${icon('hash', 28)}<span>Рисунка пока нет</span></div>`;
  return sign('ascii', c.pad, ` role="img" aria-label="${esc(c.b.title)}"`);
}

function stat(c) {
  const { s } = c, info = s.state.info, look = lookOf(c.b), room = c.w - 2 * c.pad;
  const size = c.h < 130 ? c.h * 0.36 : clamp(Math.min(c.h * 0.46, c.w * 0.24), 28, 92);
  const none = !info && (look === 'left' || look === 'days');
  const [value, words] = none ? [{ text: 'Нет\u00a0данных' }, look === 'left' ? 'Остаток трафика провайдер не прислал' : 'Срок подписки провайдер не прислал']
    : look === 'days' ? (info.days == null ? [{ text: '∞' }, 'срок не ограничен'] : info.days < 0 ? [{ text: '0' }, `подписка была до ${dateIn(info.days)}`] : [{ text: String(info.days) }, `${many(info.days, 'день', 'дня', 'дней')} до оплаты`])
      : look === 'ping' ? [{ live: 'ping' }, 'мс до сервера'] : look === 'down' ? [{ live: 'down' }, 'сейчас'] : look === 'time' ? [{ live: 'time' }, 'под защитой']
        : info.total ? [{ text: bytes(info.left) }, `осталось из ${bytes(info.total)}`] : [{ text: bytes(info.used) }, 'потрачено, лимита нет'];
  const share = look === 'left' && info?.share != null && c.h > 150 ? bar(info.share) : '';
  return `<div class="pv-stat" style="padding:${c.pad}px">${number(c, { ...value, size: none ? clamp(c.w * 0.12, 18, 30) : size, room })}<div>${share}<span class="m">${esc(none || !c.b.title ? words : c.b.title)}</span></div></div>`;
}

// ---------------------------------------------------------------- the subscription

function plan(c) {
  const { s, b } = c, info = s.state.info, what = instead(s.state), size = clamp(Math.min(c.w, c.h) * 0.17, 26, 46), room = c.w - 2 * c.pad;
  const over = info?.days != null && info.days < 0, count = info && info.days != null && !over;
  const [text, words] = !info ? ['Срок неизвестен', 'Провайдер его не прислал.'] : over ? ['Закончилась', null] : info.days == null ? ['Без срока', null] : [String(info.days), many(info.days, 'день остался', 'дня осталось', 'дней осталось')];
  const share = over ? null : info?.share ?? null;
  const does = payment(s.state) ?? (what && what !== 'check' ? what : renew(s.state));
  const word = does && (does === 'pay' && !what ? (info && info.days == null ? 'Сменить тариф' : b.button || 'Продлить') : mainLabel(does, c.tab.words));
  return column(c, `<div class="pv-top"><b>${esc(b.title || s.name)}</b>${count ? `<span class="m">до ${dateIn(info.days)}</span>` : ''}</div>`,
    `${number(c, count ? { text, size, room, words } : { text: text.replace(' ', '\u00a0'), size: clamp(c.w * 0.11, 20, 36), room, words: '' })}
    ${share != null && c.h >= 190 ? bar(share) : ''}${(share != null || (!count && words)) && c.h >= 220 ? `<span class="m">${share != null ? `Осталось ${bytes(info.left)} из ${bytes(info.total)}` : words}</span>` : ''}`,
    does ? push(word, does) : '', 'center spaced');
}

function tariffs(c) {
  const { s, b } = c, list = rowsOf(b.items).slice(0, 5);
  if (!c.tab.links?.pay || !list.length) return away(c, 'Тарифы и цены смотрите на сайте провайдера.');
  const side = (c.w - 2 * c.pad) / list.length >= 125, at = Math.min(s.tariff, list.length - 1), open = payment(s.state);
  return column(c, top(c, b.note || 'точная цена на сайте'),
    `<div class="pv-tariffs${side ? '' : ' rows'}">${list.map((r, i) => `<button type="button" class="${i === at ? 'on' : ''}" data-do="tariff:${i}"><span>${esc(r[0])}</span><b>${esc(r[1])}</b><span class="m">${esc(r[2])}</span></button>`).join('')}</div>`,
    push(open ? mainLabel(open, c.tab.words) : b.button || 'Перейти к оплате', open ?? 'pay', { wide: false }));
}

function usage(c) {
  const { s } = c;
  if (!s.state.info) return column(c, top(c), '<p class="m big">Провайдер не сообщает, сколько потрачено.</p>');
  const days = s.usage, peak = Math.max(...days), tight = c.w < 420, now = new Date();
  return column(c, top(c, `${bytes(days.reduce((a, v) => a + v, 0))} за 14 дней`),
    `<div class="pv-usage" style="gap:${tight ? 3 : 6}px;font-size:${tight ? 10 : 12}px">${days.map((v, i) => { const d = new Date(now - (13 - i) * 864e5); return `<div title="${d.getDate()}: ${bytes(v)}"><span><i class="${i === 13 ? 'on' : ''}" style="height:max(4px,${((v / peak) * 100).toFixed(1)}%)"></i></span><span class="m">${d.getDate()}</span></div>`; }).join('')}</div>`);
}

// ---------------------------------------------------------------- the provider's words

function modes(c) {
  const { s } = c, order = ['accent', 'ink', 'extra', 'card'], size = Math.min(c.w, c.h);
  const tiles = rowsOf(c.b.items).slice(0, 6).map((r, i) => {
    let f = c.paint.fills[order[i % 4]];
    if (f.ground === c.f.ground && !c.f.bare) f = { ...c.f, ground: c.f.soft };
    const on = s.task === r[0] && s.phase !== 'off';
    return `<button type="button" class="${on ? 'on' : ''}" data-do="mode:${i}" style="background:${f.ground};color:${f.ink};--m:${f.muted}">${icon(r[1] || 'all', clamp(size * 0.1, 26, 48), 1.8)}<span><b style="font-size:${clamp(c.w * 0.04, 17, 25).toFixed(1)}px">${esc(r[0])}</b><span class="m">${esc(on ? (s.phase === 'wait' ? c.tab.words.wait : c.tab.words.on) : r[3])}</span></span></button>`;
  });
  return column(c, top(c), `<div class="pv-modes" style="gap:${c.paint.gap}px">${tiles.join('')}</div>`);
}

function news(c) {
  const list = rowsOf(c.b.items).map((r) => (r.length > 1 ? r : ['', r[0]]));
  return `<div class="pv-col" style="padding:${c.pad}px">${top(c)}<div class="pv-body scroll pv-news">${list.map(([when, text]) => `<div>${when ? `<span class="m">${esc(when)}</span>` : ''}<p>${esc(text)}</p></div>`).join('') || '<p class="m">Новостей пока нет.</p>'}</div></div>`;
}

const CHECKS = ['Интернет на компьютере', 'Подписка действует', 'Серверы отвечают', 'Адреса сайтов находятся', 'Сайты открываются через VPN'];
// The stations of the chain: the name, what it says when it is fine and when it is not, the trouble in one sentence (L.TabChain).
const CHAIN = [['Интернет', 'есть', 'пропал', 'На компьютере нет интернета.'], ['Подписка', 'действует', 'не действует', 'Подписка не действует.'], ['Сервер', 'отвечает', 'не отвечает', 'Серверы не отвечают.'], ['Адреса сайтов', 'находятся', 'не находятся', 'Адреса сайтов не находятся.'], ['Сайты', 'открываются', 'не открываются', 'Сайты не открываются через VPN.']];
function diag(c) {
  const { s } = c, what = instead(s.state), { passed, failed, running } = s.check ?? checkOf(s.state, s.diag), helps = failed >= 0 && what && what !== 'check';
  const word = running ? 'Проверяем' : failed >= 0 ? (helps ? mainLabel(what, c.tab.words) : s.state.hasSupport ? 'Написать' : 'Проверить ещё раз') : passed >= CHECKS.length ? 'Всё в порядке, ещё раз' : 'Проверить';
  const press = (o) => push(word, helps ? what : 'diag', o);
  if (lookOf(c.b) === 'chain' && c.w >= 620 && c.h >= 170) {
    const verdict = failed >= 0 ? CHAIN[failed][3] : running ? '' : passed >= CHECKS.length ? 'Всё в порядке.' : 'V2pn пройдёт весь путь и покажет, где обрыв.';
    const says = (i) => (failed === i ? CHAIN[i][2] : failed >= 0 && i > failed ? 'не дошли' : i < passed ? CHAIN[i][1] : running && i === passed ? 'смотрим' : '\u00a0');
    return `<div class="pv-col" style="padding:${c.pad}px"><div class="pv-chead"><b class="h">${esc(c.b.title || 'Сайты не открываются?')}</b><span class="m" ${cipher('verdict', verdict)}>${verdict}</span>${press({ wide: false })}</div>${sign('chain')}
      <div class="pv-steps">${CHAIN.map(([name], i) => `<div${failed >= 0 && i > failed ? ' class="m"' : ''}><b>${name}</b><span class="m" ${cipher(`step${i}`, says(i))}>${says(i)}</span></div>`).join('')}</div></div>`;
  }
  return `<div class="pv-col" style="padding:${c.pad}px">${top(c)}<div class="pv-body scroll pv-diag">${CHECKS.map((t, i) => { const st = i === failed ? 'no' : i < passed ? 'ok' : running && i === passed ? 'now' : ''; return `<div class="${st}" style="min-height:${clamp(c.h * 0.115, 34, 58).toFixed(0)}px"><i>${st === 'no' ? icon('cross', 14, 3) : st === 'ok' ? icon('ok', 14, 3) : ''}</i>${t}</div>`; }).join('')}</div><div style="margin-top:10px">${press()}</div></div>`;
}

function help(c) {
  const links = c.tab.links ?? {}, ways = [];
  if (c.s.state.hasSupport) ways.push(['chat', 'Чат', 'версию и ошибку для сообщения V2pn скопирует сам', 'support']);
  if (links.mail) ways.push(['mail', 'Почта', links.mail, 'mail']);
  if (!ways.length) return column(c, top(c), '<p class="m">Провайдер не оставил контактов.</p>');
  return column(c, top(c, c.b.note), `<div class="pv-ways">${ways.map(([i, name, about, act]) => `<button type="button" data-do="${act}">${icon(i, 26)}<span><b>${name}</b><span class="m">${esc(about)}</span></span></button>`).join('')}</div>`);
}

function faq(c) {
  return `<div class="pv-col" style="padding:${c.pad}px">${top(c)}<div class="pv-body scroll pv-faq">${rowsOf(c.b.items).map((r, i) => `<div class="${c.s.faq === i ? 'on' : ''}"><button type="button" data-do="faq:${i}" aria-expanded="${c.s.faq === i}"><span>${esc(r[0])}</span>${icon('down', 16)}</button>${c.s.faq === i ? `<p class="m">${esc(r[1])}</p>` : ''}</div>`).join('')}</div></div>`;
}

const OPTIONS = { vpn: 'Все программы через VPN', ru: 'Российские сайты напрямую', next: 'Менять сервер, если он упал', start: 'Запускать вместе с компьютером' };
function options(c) {
  return `<div class="pv-col" style="padding:${c.pad}px">${top(c)}<div class="pv-body scroll pv-options">${Object.entries(OPTIONS).map(([k, n]) => `<button type="button" role="switch" aria-checked="${c.s.opts.has(k)}" data-do="option:${k}" style="min-height:${clamp(c.h * 0.18, 42, 58).toFixed(0)}px"><span>${n}</span><i></i></button>`).join('')}</div></div>`;
}

function button(c) {
  const { state } = c.s, tap = c.b.tap || 'cabinet';
  const leads = tap === 'cabinet' ? state.hasCabinet : tap === 'pay' ? renew(state) != null : tap === 'support' ? state.hasSupport : true;
  return `<button type="button" class="pv-tap" data-do="${tap}" style="padding:${c.pad}px"${leads ? '' : ' disabled'}><b style="font-size:${clamp(Math.min(c.w * 0.07, c.h * 0.3), 18, 28).toFixed(1)}px">${esc(c.b.title || 'Открыть сайт')}</b>${icon('right', 28)}</button>`;
}
