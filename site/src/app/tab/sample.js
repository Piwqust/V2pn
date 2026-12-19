// What the preview shows in the place of a person's own data: the provider's servers by their real names (the hub reads
// them from the subscription), a made-up term and traffic, and the moments worth looking at. V2pn's words and rules:
// L.Tab.cs, V2pnTabRules.cs, MainWindow.Tab.cs (Named).

export const MONTHS = ['января', 'февраля', 'марта', 'апреля', 'мая', 'июня', 'июля', 'августа', 'сентября', 'октября', 'ноября', 'декабря'];
export const many = (n, one, few, rest) => { const x = Math.abs(n) % 100, y = x % 10; return x > 10 && x < 20 ? rest : y === 1 ? one : y > 1 && y < 5 ? few : rest; };
export const dateIn = (days) => { const d = new Date(Date.now() + days * 864e5); return `${d.getDate()} ${MONTHS[d.getMonth()]}`; };
const units = ['Б', 'КБ', 'МБ', 'ГБ', 'ТБ'];
const scaled = (n) => { let i = 0; while (n >= 1024 && i < 4) { n /= 1024; i++; } return [n, i]; };
/** "62,4 ГБ" and "8,6 МБ/с", as Fmt.Bytes and Fmt.Speed write them. */
export const bytes = (n) => { const [v, i] = scaled(n); return `${i ? String(Math.round(v * 10) / 10).replace('.', ',') : Math.round(v)} ${units[i]}`; };
export const speed = (n) => { const [v, i] = scaled(n); return `${!i || v >= 100 ? Math.round(v) : v.toFixed(1).replace('.', ',')} ${units[i]}/с`; };
const GB = 1024 ** 3;

// ---------------------------------------------------------------- servers

const SAMPLE = ['🇫🇮 Хельсинки', '🇩🇪 Франкфурт', '🇳🇱 Амстердам', '🇸🇪 Стокгольм', '🇵🇱 Варшава', '🇹🇷 Стамбул', '🇺🇸 Нью-Йорк', '🇯🇵 Токио'];
const FLAG = /[\u{1F1E6}-\u{1F1FF}]{2}/u;
// Two-letter words of server names that are protocols and tags more often than countries (CountryResolver).
const NOT_CODES = new Set(['WS', 'TV', 'AI', 'ID', 'IP', 'IO', 'VC', 'CC', 'TO', 'IN', 'IS', 'IT', 'AS', 'AT', 'BY', 'NO', 'ME', 'MY', 'SO', 'TM', 'PM', 'AM', 'UM']);
const letter = /\p{L}/u;

/** Where <word> stands in <text> as a whole word, or -1. */
function wordAt(text, word) {
  for (let i = text.indexOf(word); i >= 0; i = text.indexOf(word, i + 1)) {
    if (!(i > 0 && letter.test(text[i - 1])) && !letter.test(text[i + word.length] ?? ' ')) return i;
  }
  return -1;
}

// A pool: "AUTO · 1/54" … "54/54" is one row in V2pn (TabServerList.cs). The hub sends one name of each.
const POOL = /^(.+?)\s*[·•|]\s*\d{1,3}\s*\/\s*(\d{1,3})\s*$/;

/** The names with a pool as one: [{raw, pool}], pool is how many servers it has or 0. */
function rows(names) {
  const seen = new Set(), list = [];
  for (const name of names) {
    const [, base, total] = POOL.exec(name) ?? [];
    const pool = Number(total) >= 3 ? Number(total) : 0;
    if (pool && seen.has(`${pool} ${base}`)) continue;
    seen.add(`${pool} ${base}`);
    list.push({ raw: pool ? base : name, pool });
  }
  return list;
}

/** The servers of a subscription by their names, as V2pn shows them: [{id, city, country, code, at, ms, pool}]; a sample when there are none. */
export function serversOf(names, world) {
  const list = rows(names?.length ? names : SAMPLE).slice(0, 40).map(({ raw, pool }, i) => {
    const text = raw.toLowerCase();
    const flag = FLAG.exec(raw)?.[0];
    const cities = world.cities.filter((c) => c[4].some((alias) => wordAt(text, alias) >= 0));
    let code = flag ? [...flag].map((ch) => String.fromCharCode(ch.codePointAt(0) - 0x1f1e6 + 65)).join('') : cities[0]?.[0];
    code ??= Object.keys(world.countries).find((k) => [world.countries[k].ru, world.countries[k].en].some((n) => n && wordAt(text, n.toLowerCase()) >= 0));
    code ??= (raw.match(/(?<![\p{L}])[A-Z]{2}(?![\p{L}])/gu) ?? []).find((k) => world.countries[k] && !NOT_CODES.has(k));
    const land = world.countries[code];
    const own = raw.replace(new RegExp(FLAG, 'gu'), '').replace(/^[^\p{L}\p{N}]+/u, '').trim() || raw;
    const city = cities.find((c) => c[0] === code);
    let rest = own;
    if (land) {
      for (const n of [land.ru, land.en, code]) {
        const at = wordAt(rest.toLowerCase(), n.toLowerCase());
        if (at >= 0) rest = (rest.slice(0, at) + rest.slice(at + n.length)).replace(/^[\s\-_|,.#·]+|[\s\-_|,·]+$/g, '');
      }
    }
    const shown = city ? city[3] : land?.ru ?? own;
    return { pool, id: `s${i}`, city: shown, country: city ? land?.ru ?? null : land && rest && rest !== own ? rest : null, own: rest || own, code: land || code === 'EU' ? code : null, at: city ? [city[1], city[2]] : land?.at ?? null };
  });
  const seen = new Map();
  for (const s of list) seen.set(`${s.city}/${s.country}`, (seen.get(`${s.city}/${s.country}`) ?? 0) + 1);
  // The farther, the longer: made up, the same on every visit.
  const home = HOME(world);
  return list.map((s, i) => ({
    ...s, country: [seen.get(`${s.city}/${s.country}`) > 1 && s.own !== s.city ? s.own : s.country === s.city ? null : s.country, s.pool ? `${s.pool} ${many(s.pool, 'сервер', 'сервера', 'серверов')}` : null].filter(Boolean).join(', ') || null,
    ms: Math.round(16 + (s.at ? Math.hypot(s.at[0] - home[0], s.at[1] - home[1]) / 6 : 40) + ((i * 37) % 11)),
  }));
}

/** A race (TabRace.Pick): one server of each country, the quickest first; servers that name no country race where none is named, pools only against pools. */
export function racers(servers) {
  const placed = servers.filter((v) => v.code && v.code !== 'EU'), single = servers.filter((v) => !v.pool), seen = new Set();
  return [...(placed.length > 1 ? placed : single.length > 1 ? single : servers)].sort((a, b) => a.ms - b.ms).filter((v) => { const key = v.code ?? v.id; return !seen.has(key) && seen.add(key); }).slice(0, 10);
}

/** The person on the map: Moscow, as most of the providers' people. */
export const HOME = (world) => { const m = world.cities.find((c) => c[3] === 'Москва'); return m ? [m[1], m[2]] : [1450.8, 645.9]; };

// ---------------------------------------------------------------- moments

/** The moments of the list over the window: key, name and what differs from "all is well". */
export const CASES = {
  ok: { name: 'Всё хорошо' },
  soon: { name: 'Подписка скоро закончится', days: 2 },
  low: { name: 'Мало трафика', left: 0.04 },
  over: { name: 'Срок вышел', sub: 'over', days: -1 },
  out: { name: 'Трафик вышел', sub: 'out', left: 0 },
  wait: { name: 'Ждём оплату', days: 2, payment: 'wait' },
  paid: { name: 'Оплата пришла', days: 94, payment: 'done' },
  blind: { name: 'Панель не прислала срок и трафик', blind: true },
  free: { name: 'Без срока и лимита', free: true },
  limit: { name: 'Слишком много устройств', sub: 'limit' },
  offline: { name: 'Нет интернета', offline: true },
  guest: { name: 'Подписки ещё нет', sub: 'guest' },
};

/** The state of moment <key> for a tab with <links>: what V2pnTabState holds, with the subscription's numbers. */
export function stateOf(key, links, connected) {
  const c = CASES[key] ?? CASES.ok;
  const total = c.free ? 0 : 100 * GB;
  const left = c.left ?? 0.624;
  return {
    online: !c.offline, sub: c.sub ?? 'ok', payment: c.payment ?? null, connected: connected && !c.sub && !c.offline,
    info: c.blind ? null : { days: c.free ? null : c.days ?? 23, total, left: total * left, used: total ? total * (1 - left) : 37.6 * GB, share: total ? left : null },
    hasPay: Boolean(links.pay), hasCabinet: Boolean(links.cabinet), hasSupport: Boolean(links.support),
  };
}

/** How far the check has gone (<n> places have answered, -1 before it was asked for) and where it stops in this moment. */
export function checkOf(state, n) {
  const stops = !state.online ? 0 : ['over', 'out', 'limit', 'guest'].includes(state.sub) ? 1 : -1, failed = stops >= 0 && n >= stops && n >= 0 ? stops : -1;
  return { passed: failed >= 0 ? failed : n, failed, running: n >= 0 && n < 5 && failed < 0 };
}

/** Where "Renew" leads: the payment page, else the cabinet, else support; null when the provider gave none of them. */
export const renew = (s) => (s.hasPay ? 'pay' : s.hasCabinet ? 'cabinet' : s.hasSupport ? 'support' : null);
export const payment = (s) => (s.payment === 'wait' ? 'reopen' : null);

/** What the main button does instead of connecting, when connecting cannot help (V2pnTabRules.Instead). */
export function instead(s) {
  if (s.connected) return null;
  if (!s.online) return 'check';
  if (s.sub === 'guest') return 'signin';
  if (s.sub === 'over' || s.sub === 'out') return payment(s) ?? renew(s) ?? 'check';
  if (s.sub === 'limit') return s.hasCabinet ? 'cabinet' : s.hasSupport ? 'support' : 'check';
  return null;
}

const BIG = { guest: 'Нужен вход', over: 'Срок вышел', out: 'Трафик вышел', limit: 'Лимит устройств' };
export const big = (s) => (!s.online ? 'Нет интернета' : BIG[s.sub] ?? 'Не защищено');
const LABELS = { pay: 'Продлить', cabinet: 'Открыть кабинет', support: 'Написать', check: 'Проверить ещё раз', signin: 'Войти', reopen: 'Открыть ещё раз', stop: 'Передумал', hide: 'Скрыть' };
export const label = (what, words, says) => (what === 'connect' ? words.go : what === 'check' && (says === 'over' || says === 'out') ? 'Уже оплачено' : LABELS[what]);
/** The label in the main place, where the payment that is open is named. */
export const mainLabel = (what, words) => (what === 'reopen' ? 'Открыть оплату' : label(what, words));

/** The one line over the screens, the most important first (V2pnTabRules.Notice, TabSay.Notice); null when all is well. */
export function notice(s) {
  if (s.sub === 'guest') return null;
  if (!s.online) return { tone: 'stop', title: 'Нет интернета', text: 'Проверьте Wi-Fi или кабель. Когда сеть вернётся, V2pn продолжит сам.' };
  if (s.payment === 'done') return { tone: 'ok', title: `Оплата пришла, подписка до ${dateIn(s.info.days)}`, text: s.connected ? null : 'Можно подключаться.', main: s.connected ? 'hide' : 'connect', more: s.connected ? null : 'hide' };
  if (s.payment === 'wait') return { tone: 'info', busy: true, title: 'Ждём оплату', text: 'Страница открыта в браузере. Когда деньги дойдут, срок обновится сам.', main: 'reopen', more: 'stop' };
  if (s.sub === 'over') return { says: 'over', tone: 'stop', title: `Подписка закончилась ${dateIn(s.info.days)}`, text: 'VPN выключен, сайты видят ваш адрес.', main: renew(s) ?? 'check', more: renew(s) ? 'check' : null };
  if (s.sub === 'out') return { says: 'out', tone: 'stop', title: `Трафик закончился: ${bytes(s.info.total)} из ${bytes(s.info.total)}`, text: 'Когда придёт новый, знает провайдер.', main: renew(s) ?? 'check', more: renew(s) ? 'check' : null };
  if (s.sub === 'limit') {
    const where = s.hasCabinet ? 'cabinet' : s.hasSupport ? 'support' : null;
    return { tone: 'stop', title: 'Подписка уже на всех разрешённых устройствах', text: 'Отвяжите лишнее на сайте провайдера и проверьте ещё раз.', main: where ?? 'check', more: where ? 'check' : null };
  }
  if (s.info && s.info.days != null && s.info.days <= 3) return { tone: 'warn', title: `Подписка закончится через ${s.info.days} ${many(s.info.days, 'день', 'дня', 'дней')}, ${dateIn(s.info.days)}`, main: renew(s), more: 'hide' };
  if (s.info?.share != null && s.info.share <= 0.1) return { tone: 'warn', title: `Осталось ${bytes(s.info.left)} из ${bytes(s.info.total)}`, main: renew(s), more: 'hide' };
  return null;
}
