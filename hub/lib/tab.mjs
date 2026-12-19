// A provider's own tab, partner.json "tab": the whole inside of its tab in V2pn as data (blocks, colours, words, links).
// The rules are V2pn's reader's (ServiceLib/V2pn/V2pnTab.cs, V2pnTabReader), line for line and with its messages: what
// passes here is what V2pn shows. There is no field that takes code, markup or an address to load anything from.
import { COLOUR, HALF, TELEGRAM_HOSTS, linkAllowed } from './validate.mjs';

export const FORMAT = 2;
export const MAX_PAGES = 6;
export const MAX_BLOCKS = 16;
export const COLUMNS = 12;
export const MAX_ROWS = 8;
/** A drawing made of characters at most. */
export const MAX_ART = [160, 100];

/** A tab with its pictures at most (V2pnPartnerTrust.MaxTabZipBytes): the size V2pn asks the person about. */
export const MAX_TAB_ZIP = 5 * 1024 * 1024;

/** The mark beside the packs at most (V2pnPartnerTrust.MaxMarkBytes): V2pn fetches it before the person has said yes. */
export const MAX_MARK = 128 * 1024;

export const NAVS = ['left', 'top', 'bottom'];
export const FONTS = ['Geist', 'Inter', 'Spectral', 'Geist Mono'];
export const ICONS = ['home', 'globe', 'chart', 'card', 'help', 'users', 'game', 'film', 'phone', 'all', 'power', 'star', 'pc', 'mob', 'tv',
  'chat', 'mail', 'bell', 'gear', 'route', 'text', 'image', 'hash', 'pulse', 'list'];
export const TONES = ['card', 'ink', 'accent', 'extra', 'none'];
export const TAPS = ['toggle', 'best', 'cabinet', 'pay', 'support'];
export const KINDS = {
  connect: ['panel', 'switch', 'round', 'line', 'lever'],
  servers: ['table', 'cards', 'list', 'race'],
  map: ['map', 'globe'], route: [],
  speed: ['speed', 'ping', 'speed-ascii', 'ping-ascii', 'board-ascii'],
  stat: ['left', 'days', 'ping', 'down', 'time'],
  usage: [], plan: [], tariffs: [], devices: [], modes: [], news: [], diag: ['list', 'chain'], help: [], faq: [], options: [], text: [], button: [], picture: [],
  ascii: ['state', 'always', 'wires', 'fly'],
  qr: [],
};
const SECOND_LOOKS = ['lever', 'race', 'globe', 'chain', 'speed-ascii', 'ping-ascii', 'board-ascii'];

/** What came with the second format: a tab that has any of it says "v": 2, so that an older V2pn leaves it out instead of refusing the tab. */
export const isSecond = block => ['ascii', 'qr'].includes(block.kind) || SECOND_LOOKS.includes(block.look) || block.art != null || block.lit != null
  // A map and a check had no looks in the first format.
  || (['map', 'diag'].includes(block.kind) && block.look != null);
const SECOND_FIELDS = ['off', 'cipher'];
/** The format <tab> has to name. */
export const formatOf = tab => (SECOND_FIELDS.some(f => tab?.look?.[f] != null) || (tab?.pages ?? []).some(p => (p.blocks ?? []).some(isSecond)) ? 2 : 1);

const ID = /^[a-z0-9-]{1,20}$/;
const VERSION = /^[0-9A-Za-z][0-9A-Za-z.-]{0,11}$/;
const MAIL = /^[A-Za-z0-9_.+-]{1,40}@([A-Za-z0-9-]+\.)+[A-Za-z]{2,24}$/;
// Controls but the line break, and the marks that turn the direction of a line.
// eslint-disable-next-line no-control-regex
const NOT_TEXT = /[\u0000-\u0009\u000b-\u001f\u007f-\u009f\u202a-\u202e\u2066-\u2069]/;

const clip = text => (text.length <= 40 ? text : `${text.slice(0, 40)}…`);
const fail = message => { throw new Error(message); };
const object = (v, at) => (v && typeof v === 'object' && !Array.isArray(v) ? v : fail(`${at} is missing or not a set of fields`));
const keys = (o, known, at) => {
  const stray = Object.keys(o).find(k => !known.includes(k));
  if (stray !== undefined) fail(`${at}.${clip(stray)} is not a field V2pn knows`);
};
const int = (v, min, max, at) => (Number.isInteger(v) && v >= min && v <= max ? v : fail(`${at} is not a whole number from ${min} to ${max}`));
const oneOf = (v, allowed, at) => {
  if (v != null && !allowed.includes(v)) fail(`${at} "${clip(String(v))}" is not one of ${allowed.join(', ')}`);
};
const words = (v, max, at) => {
  if (v == null) return '';
  if (typeof v !== 'string' || HALF.test(v) || v.replace(/\r\n/g, '\n').length > max) fail(`${at} is not a text of up to ${max} characters`);
  if (NOT_TEXT.test(v.replace(/\r\n/g, '\n'))) fail(`${at} has characters that are not text`);
  return v.trim();
};
/** Lines of printable ASCII, or of "0" and "1" for the lamps. The spaces at their start are part of the drawing. */
const drawing = (v, lamps, at) => {
  if (v == null) return;
  const lines = typeof v === 'string' ? v.replace(/\r\n/g, '\n').split('\n').map(l => l.replace(/ +$/, '')) : null;
  const [cols, rows] = MAX_ART;
  if (!lines || lines.length > rows || lines.some(l => l.length > cols || !(lamps ? /^[01 ]*$/ : /^[ -~]*$/).test(l))) {
    fail(`${at} is not a drawing of up to ${cols} by ${rows} ${lamps ? 'zeros and ones' : 'ASCII characters'}`);
  }
};
const newId = (v, before, at) => {
  if (typeof v !== 'string' || !ID.test(v) || before.has(v)) fail(`${at}.id is not 1 to 20 lowercase letters, digits and dashes, or is there twice`);
  before.add(v);
};

/**
 * Checks "tab" of a pack; throws with the place of the first mistake. <isPicture>(name) tells a picture of the pack, <domains> are
 * the partner's. Returns what the index says of the tab: {screens, accent}.
 */
export function readTab(tab, domains, isPicture) {
  object(tab, 'tab');
  if (tab.v != null) int(tab.v, 1, FORMAT, 'tab.v');
  keys(tab, ['v', 'version', 'nav', 'look', 'words', 'links', 'pages'], 'tab');
  if (tab.version != null && (typeof tab.version !== 'string' || !VERSION.test(tab.version))) fail('tab.version is not up to 12 letters, digits, dots and dashes');
  oneOf(tab.nav, NAVS, 'tab.nav');

  const look = object(tab.look, 'tab.look');
  keys(look, ['colors', 'off', 'text', 'head', 'radius', 'gap', 'lines', 'cipher'], 'tab.look');
  if ((tab.v ?? 1) < 2) for (const f of SECOND_FIELDS) if (look[f] != null) fail(`tab.look.${f} is of the second format: tab.v has to be 2`);
  readColors(look.colors, 'tab.look.colors');
  if (look.off != null) readColors(look.off, 'tab.look.off');
  oneOf(look.text, FONTS, 'tab.look.text');
  oneOf(look.head, FONTS, 'tab.look.head');
  int(look.radius, 0, 40, 'tab.look.radius');
  int(look.gap, 0, 24, 'tab.look.gap');
  for (const f of ['lines', 'cipher']) if (look[f] != null && typeof look[f] !== 'boolean') fail(`tab.look.${f} is not true or false`);

  const said = object(tab.words, 'tab.words');
  const states = ['off', 'wait', 'on', 'go', 'cancel', 'stop'];
  keys(said, states, 'tab.words');
  for (const name of states) if (!words(said[name], 24, `tab.words.${name}`)) fail(`tab.words.${name} is empty`);

  if (tab.links != null) {
    const links = object(tab.links, 'tab.links');
    keys(links, ['pay', 'reserve', 'support', 'mail', 'cabinet'], 'tab.links');
    for (const name of ['pay', 'reserve', 'support', 'cabinet']) {
      if (links[name] == null) continue;
      if (typeof links[name] !== 'string' || links[name].length > 200 || !linkAllowed(links[name], domains)) {
        fail(`tab.links.${name} is not an https address on ${domains[0]} or in Telegram`);
      }
    }
    if (links.mail != null) {
      const host = typeof links.mail === 'string' && MAIL.test(links.mail) ? links.mail.slice(links.mail.indexOf('@') + 1).toLowerCase() : null;
      if (!host || TELEGRAM_HOSTS.includes(host) || !linkAllowed(`https://${host}/`, domains)) fail(`tab.links.mail is not an address on ${domains[0]}`);
    }
  }

  if (!Array.isArray(tab.pages) || tab.pages.length < 1 || tab.pages.length > MAX_PAGES) fail(`tab.pages needs 1 to ${MAX_PAGES} screens`);
  const pageIds = new Set();
  tab.pages.forEach((page, i) => {
    const at = `tab.pages[${i}]`;
    object(page, at);
    keys(page, ['id', 'name', 'icon', 'blocks'], at);
    newId(page.id, pageIds, at);
    if (!Array.isArray(page.blocks) || page.blocks.length > MAX_BLOCKS) fail(`${at}.blocks is not a list of up to ${MAX_BLOCKS} blocks`);
    const blockIds = new Set();
    page.blocks.forEach((block, j) => readBlock(block, blockIds, isPicture, tab.v ?? 1, `${at}.blocks[${j}]`));
    if (!words(page.name, 16, `${at}.name`)) fail(`${at}.name is empty`);
    oneOf(page.icon, ICONS, `${at}.icon`);
  });
  return { screens: tab.pages.length, accent: look.colors.accent.toUpperCase() };
}

function readColors(value, at) {
  const colors = object(value, at), names = ['bg', 'card', 'ink', 'accent', 'extra'];
  keys(colors, names, at);
  for (const name of names) if (typeof colors[name] !== 'string' || !COLOUR.test(colors[name])) fail(`${at}.${name} is not a #RRGGBB colour`);
}

function readBlock(block, before, isPicture, format, at) {
  object(block, at);
  keys(block, ['id', 'kind', 'look', 'tone', 'w', 'h', 'title', 'items', 'body', 'button', 'note', 'tap', 'src', 'art', 'lit'], at);
  newId(block.id, before, at);
  const looks = typeof block.kind === 'string' && Object.hasOwn(KINDS, block.kind) ? KINDS[block.kind] : fail(`${at}.kind "${clip(String(block.kind ?? ''))}" is not a block V2pn has`);
  if (block.src != null && (typeof block.src !== 'string' || !isPicture(block.src))) fail(`${at}.src "${clip(String(block.src))}" is not a picture of the pack`);
  if (looks.length) oneOf(block.look, looks, `${at}.look`);
  else if (block.look != null) fail(`${at}.look: ${block.kind} has no looks`);
  if (format < 2 && isSecond(block)) fail(`${at} is of the second format: tab.v has to be 2`);
  oneOf(block.tone, TONES, `${at}.tone`);
  int(block.w, 2, COLUMNS, `${at}.w`);
  int(block.h, 1, MAX_ROWS, `${at}.h`);
  for (const [field, max] of [['title', 60], ['items', 2000], ['body', 400], ['button', 24], ['note', 40]]) words(block[field], max, `${at}.${field}`);
  oneOf(block.tap, TAPS, `${at}.tap`);
  drawing(block.art, false, `${at}.art`);
  drawing(block.lit, true, `${at}.lit`);
}

/** The names of the pictures the blocks of <tab> show. */
export function tabPictures(tab) {
  return [...new Set((tab?.pages ?? []).flatMap(p => p.blocks ?? []).map(b => b.src).filter(Boolean))];
}

/** The name the mark of partner <id> has beside the packs (V2pnPartnerTrust.MarkName); <picture> is its name in the pack. */
export const markName = (id, picture) => `mark-${id}${/\.[a-z0-9]+$/i.exec(picture)[0].toLowerCase()}`;
