// Puts a provider's tab on the page and keeps it there, as V2pn's window would (TabScene.cs, TabBoard.cs): the menu, the
// line over the screens, the tiles in V2pn's grid, the sign-in, the map and the graphs. A tile stays the same element
// while its words change, so it can slide to a new place. What a press means is the host's: player.onDo(name, value).
import { WIDE, signChart } from './ascii.js';
import { BLOCKS, esc, lookOf, rowsOf, textWidth } from './blocks.js';
import { icon } from './icons.js';
import { MINI, SLIM, acrossOf, boxes } from './layout.js';
import { luminance, mix, paintOf } from './paint.js';
import { HOME, instead, label, notice, serversOf, speed, stateOf } from './sample.js';

const SECONDS = 90;
const calm = typeof matchMedia !== 'undefined' && matchMedia('(prefers-reduced-motion: reduce)').matches;
const GB = 1024 ** 3;

/** What one preview knows of "now": the moment, the connection, what was pressed. <about> is {name, mark, names, picture(src)}. */
export function makeMoment(world, about) {
  const servers = serversOf(about.names, world);
  return {
    world, about, servers, kase: 'ok', phase: 'off', chosen: servers[0]?.id ?? null, since: 0, q: '', filter: 'all', faq: -1, tariff: 0, task: null, diag: -1,
    fav: new Set(servers.slice(1, 3).map((s) => s.id)), opts: new Set(['vpn', 'ru', 'next']), hidden: new Set(),
    down: 0, up: 0, speeds: new Array(SECONDS).fill(0), pings: new Array(SECONDS).fill(NaN),
    usage: [3.1, 2.2, 4.8, 1.2, 0.6, 3.9, 5.2, 2.7, 3.3, 6.1, 1.8, 2.4, 4.4, 2.9].map((v) => v * GB),
  };
}

export class Player {
  /** <root> is an empty element of the window's size; <moment> comes from makeMoment. */
  constructor(root, moment) {
    this.root = root;
    this.m = moment;
    this.tiles = new Map();
    this.tab = null;
    this.page = null;
    this.onDo = () => {};
    root.classList.add('pv');
    root.innerHTML = '<nav></nav><div class="pv-main"><div class="pv-strip" hidden></div><div class="pv-screen"><div class="pv-grid"></div><div class="pv-guest" hidden></div></div></div>';
    [this.nav, this.main] = root.children;
    [this.strip, this.screen] = this.main.children;
    [this.grid, this.guest] = this.screen.children;
    root.addEventListener('click', (e) => {
      const el = e.target.closest('[data-do]');
      if (!el || !el.dataset.do) return;
      const [name, ...rest] = el.dataset.do.split(':');
      this.onDo(name, rest.join(':'), el);
    });
    root.addEventListener('scroll', (e) => { if (e.target.classList?.contains('scroll')) fade(e.target); }, true);
    root.addEventListener('input', (e) => { if (e.target.dataset.in === 'q') { this.m.q = e.target.value; this.draw(); } });
  }

  /** Shows <tab> ({nav, look, words, links, pages}) on <page>; the same player takes the tab again after every change. */
  show(tab, page = this.page) {
    this.tab = tab;
    this.page = tab.pages.some((p) => p.id === page) ? page : tab.pages[0]?.id;
    this.draw();
  }

  /** A font has come: what was measured or painted with its stand-in is done again. */
  refont() {
    this.map = null;
    for (const el of this.root.querySelectorAll('.pv-num')) el.key = null;
    this.draw();
  }

  /** The moment as the blocks read it. */
  snapshot() {
    const { m, tab } = this;
    const state = stateOf(m.kase, tab.links ?? {}, m.phase === 'on');
    if (instead(state)) m.phase = 'off';
    const guest = state.sub === 'guest';
    return {
      ...m, state, name: m.about.name, servers: guest ? [] : m.servers, server: guest ? null : m.servers.find((s) => s.id === m.chosen) ?? m.servers[0] ?? null,
      works: m.phase === 'on', hasServers: tab.pages.some((p) => p.blocks.some((b) => b.kind === 'servers')), picture: m.about.picture,
    };
  }

  draw() {
    const { tab, root } = this;
    if (!tab) return;
    const s = this.s = this.snapshot();
    const paint = this.paint = paintOf(tab.look);
    const [W, H] = [root.clientWidth, root.clientHeight];
    const nav = tab.nav === 'left' && W < SLIM ? 'rail' : tab.nav || 'left';
    const set = { bg: paint.bg, page: paint.page, 'page-m': paint.pageMuted, card: paint.card, ink: paint.ink, accent: paint.accent, 'on-accent': paint.onAccent,
      r: `${paint.radius}px`, g: `${paint.gap}px`, ft: `"${paint.text}"`, fh: `"${paint.head}"`, edge: mix(paint.bg, paint.page, 0.12), lift: mix(paint.bg, paint.page, 0.07), 'nav-m': paint.fills.card.muted };
    for (const k in set) root.style.setProperty(`--${k}`, set[k]);
    root.dataset.nav = nav;
    root.dataset.p = s.phase;
    this.drawNav(nav, s, W);
    this.drawStrip(s, nav);
    const guest = s.state.sub === 'guest';
    this.guest.hidden = !guest;
    this.grid.hidden = guest;
    if (guest) put(this.guest, signIn(s.name, tab.links ?? {}));
    // The line over the screens takes its height first, the rows get what is left.
    const width = W - (nav === 'left' ? 196 : nav === 'rail' ? 64 : 0);
    const height = H - (nav === 'top' ? 58 : nav === 'bottom' && !guest ? 76 : 0) - (this.strip.hidden ? 0 : this.strip.offsetHeight + Math.max(paint.gap, 8));
    this.drawTiles(s, width, height);
    this.tick();
  }

  drawNav(nav, s, W) {
    const mark = s.about.mark ? `<img src="${esc(s.about.mark)}" alt=""${s.about.tile ? ` class="tile" style="background:${s.about.tile}"` : ''}>` : `<span class="lt">${esc((s.name || '?').charAt(0).toUpperCase())}</span>`;
    const links = this.tab.pages.map((p) => {
      const on = p.id === this.page, named = nav !== 'bottom' || W >= 640 || (on && W >= 430);
      return `<button type="button" class="${on ? 'on' : ''}" data-do="page:${esc(p.id)}" aria-label="${esc(p.name)}" title="${nav === 'rail' ? esc(p.name) : ''}">${nav === 'top' ? '' : icon(p.icon || 'list')}${nav === 'rail' || !named ? '' : `<span>${esc(p.name)}</span>`}</button>`;
    }).join('');
    put(this.nav, `${nav === 'bottom' ? '' : `<div class="nm">${mark}${nav === 'rail' || (nav === 'top' && W < MINI) ? '' : `<b>${esc(s.name)}</b>`}</div>`}<div class="lk"${s.state.sub === 'guest' ? ' hidden' : ''}>${links}</div>`);
    this.nav.hidden = nav === 'bottom' && s.state.sub === 'guest';
  }

  drawStrip(s, nav) {
    const n = notice(s.state);
    const key = `${this.m.kase}`;
    this.strip.hidden = !n || this.m.hidden.has(key);
    if (this.strip.hidden) return;
    const g = this.paint.gap;
    this.strip.dataset.tone = n.tone;
    this.strip.style.margin = `${Math.max(g, 8)}px ${Math.max(g, 8)}px 0 ${nav === 'left' || nav === 'rail' ? g : Math.max(g, 8)}px`;
    const button = (what, strong) => (what ? `<button type="button" class="${strong ? 'strong' : ''}" data-do="${what === 'hide' ? 'hide' : what}">${esc(label(what, this.tab.words, n.says))}</button>` : '');
    put(this.strip, `<i class="${n.busy ? 'busy' : ''}">${n.busy ? '' : icon(n.tone === 'ok' ? 'ok' : n.tone === 'info' ? 'bell' : 'stop', 22)}</i><div><b>${esc(n.title)}</b>${n.text ? `<span>${esc(n.text)}</span>` : ''}</div>${button(n.more, false)}${button(n.main, true)}`);
  }

  drawTiles(s, width, height) {
    const { tab, grid, paint } = this;
    const page = tab.pages.find((p) => p.id === this.page) ?? { id: '', blocks: [] };
    const known = page.blocks.filter((b) => BLOCKS[b.kind]);
    const { boxes: places, bottom, column, row } = boxes(known, width, height, paint.gap);
    this.geometry = { width, height, column, row, across: acrossOf(width), places: new Map(known.map((b, i) => [b.id, places[i]])) };
    grid.style.height = `${bottom}px`;
    this.screen.classList.toggle('more', bottom > height + 1);
    const seen = new Set();
    known.forEach((b, i) => {
      const key = `${page.id}/${b.id}`, at = places[i], f = paint.fills[b.tone || 'card'] ?? paint.fills.card;
      seen.add(key);
      let el = this.tiles.get(key);
      const fresh = !el;
      if (!el) {
        el = document.createElement('div');
        el.dataset.b = b.id;
        this.tiles.set(key, el);
      }
      el.className = `pv-b k-${b.kind} l-${lookOf(b) ?? ''}${f.bare ? ' bare' : ''}${paint.lines && (b.tone || 'card') === 'card' ? ' lined' : ''}${this.mark?.(b) ?? ''}`;
      for (const [k, v] of Object.entries({ b: f.ground, c: f.ink, a: f.accent, oa: f.onAccent, m: f.muted, l: f.line, s: f.soft, st: f.step })) el.style.setProperty(`--${k}`, v);
      const from = !fresh && el.isConnected ? el.at : null;
      Object.assign(el.style, { left: `${at.x}px`, top: `${at.y}px`, width: `${at.w}px`, height: `${at.h}px`, zIndex: el.classList.contains('drag') ? 5 : '' });
      // Blocks slide to their new places instead of jumping.
      if (from && this.slides && !calm && (Math.abs(from.x - at.x) > 1 || Math.abs(from.y - at.y) > 1)) {
        el.animate([{ transform: `translate(${from.x - at.x}px, ${from.y - at.y}px)` }, { transform: 'none' }], { duration: 220, easing: 'cubic-bezier(.2,.8,.2,1)' });
      }
      el.at = at;
      const html = BLOCKS[b.kind].draw({ b, w: at.w, h: at.h, pad: f.bare ? 0 : 18, tab, paint, f, s });
      if (el.was !== html) {
        const held = el.contains(document.activeElement) && document.activeElement.dataset.in;
        const at0 = el.querySelector('.scroll')?.scrollTop;
        el.innerHTML = html;
        el.was = html;
        if (at0) { const box = el.querySelector('.scroll'); if (box) box.scrollTop = at0; }
        if (held) { const input = el.querySelector(`[data-in="${held}"]`); input?.focus(); input?.setSelectionRange(input.value.length, input.value.length); }
        if (b.kind === 'map') this.map = null;
      }
      if (grid.children[i] !== el) grid.insertBefore(el, grid.children[i] ?? null);
    });
    for (const el of [...grid.children]) {
      if (!seen.has(`${page.id}/${el.dataset.b}`) || this.tiles.get(`${page.id}/${el.dataset.b}`) !== el) el.remove();
    }
    for (const [key] of this.tiles) if (!tab.pages.some((p) => p.blocks.some((b) => `${p.id}/${b.id}` === key))) this.tiles.delete(key);
    this.slides = false;
    for (const el of grid.querySelectorAll('.scroll')) fade(el);
  }

  /** One second of the connection's life: samples, clocks, numbers, graphs. */
  second() {
    const { m } = this;
    const on = m.phase === 'on';
    if (on) m.since++;
    const wave = Date.now() / 1000;
    m.down = on ? Math.max(0.15, 4.2 + 3.1 * Math.sin(wave / 4) + 1.4 * Math.sin(wave / 1.7)) * 1024 * 1024 : m.phase === 'wait' ? 24 * 1024 : 0;
    m.up = m.down * 0.14;
    m.speeds = [...m.speeds.slice(1), m.down];
    m.pings = [...m.pings.slice(1), this.ping()];
    this.tick();
  }

  ping() {
    const s = this.s?.server;
    return s ? Math.max(8, Math.round(s.ms + 5 * Math.sin(Date.now() / 2600) + 3 * Math.sin(Date.now() / 900))) : 0;
  }

  value(live) {
    const { m } = this, t = m.phase === 'off' ? 0 : m.since;
    switch (live) {
      case 'time': return t >= 3600 ? `${Math.floor(t / 3600)}:${String(Math.floor(t / 60) % 60).padStart(2, '0')}:${String(t % 60).padStart(2, '0')}` : `${Math.floor(t / 60)}:${String(t % 60).padStart(2, '0')}`;
      case 'ping': return this.s.server ? String(this.ping()) : '—';
      case 'pingms': return this.s.server ? `${this.ping()} мс` : '—';
      case 'down': return m.phase === 'off' ? (this.m.kase && live === 'down' ? speed(0) : '—') : speed(m.down);
      case 'downw': return speed(m.phase === 'off' ? 0 : m.down);
      case 'up': return `отдача ${speed(m.phase === 'off' ? 0 : m.up)}`;
      default: return '';
    }
  }

  /** The numbers, the graphs and the map of the screen on now. */
  tick() {
    if (!this.tab) return;
    for (const el of this.root.querySelectorAll('[data-live]:not(.pv-num)')) {
      const text = el.tagName === 'DD' && this.m.phase === 'off' && el.dataset.live === 'down' ? '—' : this.value(el.dataset.live);
      if (el.textContent !== text) el.textContent = text;
    }
    for (const el of this.root.querySelectorAll('.pv-num')) fit(el, el.dataset.live ? this.value(el.dataset.live) : el.dataset.text, this.paint);
    for (const c of this.root.querySelectorAll('canvas[data-graph]')) chart(c, c.dataset.graph === 'ping' ? this.m.pings : this.m.speeds, this.m.phase === 'on', c.dataset.graph === 'ping' ? 40 : 64 * 1024);
    for (const c of this.root.querySelectorAll('canvas[data-map]')) this.drawMap(c);
  }

  // ---- the map (TabMap): the person and the server together, the provider's servers as points, the way between them ----

  drawMap(canvas) {
    const box = canvas.parentElement, tile = canvas.closest('.pv-b'), s = this.s;
    const [w, h] = [box.clientWidth, box.clientHeight];
    if (!w || !h) return;
    const off = instead(s.state) != null, home = HOME(s.world), to = s.server?.at ?? null;
    const key = [w, h, s.server?.id, off ? 'off' : s.phase, s.servers.length, tile.style.getPropertyValue('--b'), tile.style.getPropertyValue('--c'), tile.style.getPropertyValue('--a'), this.hover].join();
    const want = wanted(w, h, home, to);
    const way = off ? 0 : s.phase === 'on' ? 1 : s.phase === 'wait' ? 0.4 : 0;
    if (!this.map || this.map.canvas !== canvas) this.map = { canvas, view: want, way, key: '' };
    const map = this.map;
    if (map.key === key) return;
    const glides = map.key && !calm && map.size === `${w}x${h}`;
    Object.assign(map, { key, size: `${w}x${h}`, from: map.view, to: want, wayFrom: map.way, wayTo: way, since: performance.now() });
    const hits = box.querySelector('.pv-hits');
    put(hits, spots(s).map((p) => `<button type="button" data-do="server:${p.id}" aria-label="${esc(p.name)}" data-spot="${p.id}"></button>`).join(''));
    const step = (now) => {
      if (this.map !== map || !canvas.isConnected || map.key !== key) return;
      const t = glides ? Math.min(1, Math.max(0, (now - map.since) / 900)) : 1, k = 1 - (1 - t) ** 3;
      map.view = map.from.map((v, i) => v + (map.to[i] - v) * k);
      map.way = map.wayFrom + (map.wayTo - map.wayFrom) * k;
      paintMap(canvas, hits, map, s, home, to, tile, this.paint.text, this.hover);
      if (t < 1) requestAnimationFrame(step);
    };
    step(performance.now());
    if (glides) requestAnimationFrame(step);
  }
}

/** A list that goes on below its tile melts away instead of being cut. */
const fade = (el) => el.classList.toggle('goes-on', el.scrollHeight - el.scrollTop > el.clientHeight + 1);

function put(el, html) {
  if (el.was === html) return;
  el.innerHTML = html;
  el.was = html;
}

/** "62,4 ГБ": the number as large as it fits, its unit half as large, or words after it in ordinary letters (TabBlock.Number). */
function fit(el, text, paint) {
  const { size, room, words } = el.dataset, cut = words === undefined ? text.lastIndexOf(' ') : -1;
  let [a, b] = words !== undefined ? [text, words ? `\u2002${words}` : ''] : cut > 0 && !/\d/.test(text[cut + 1]) ? [text.slice(0, cut), text.slice(cut)] : [text, ''];
  // The speed's unit stands after its number in ordinary letters.
  if (el.dataset.live === 'downw') [a, b] = [text.slice(0, text.lastIndexOf(' ')), `\u2002${text.slice(text.lastIndexOf(' ') + 1)}`];
  const small = words === undefined, px = Number(size), full = Number(room);
  const extra = b ? (small ? textWidth(b, `600 ${px / 2}px "${paint.head}"`) : textWidth(b, `400 14px "${paint.text}"`)) : 0;
  const wide = textWidth(a, `600 ${px}px "${paint.head}"`), place = small ? full : Math.max(full * 0.4, full - extra), all = small ? wide + extra : wide;
  const now = all > place && all > 0 ? Math.max(12, Math.floor((px * place) / all)) : px;
  const key = `${a}|${b}|${now}`;
  if (el.key === key) return;
  el.key = key;
  el.style.fontSize = `${now}px`;
  el.innerHTML = `${esc(a)}${b ? (small ? `<small style="font-size:${now / 2}px">${esc(b)}</small>` : `<span class="m">${esc(b)}</span>`) : ''}`;
}

const dpr = () => Math.min(2, (typeof devicePixelRatio === 'undefined' ? 1 : devicePixelRatio) || 1);
function ready(canvas, w, h) {
  const q = dpr() * (w < 1400 ? 1.5 : 1);
  if (canvas.width !== Math.round(w * q) || canvas.height !== Math.round(h * q)) { canvas.width = Math.round(w * q); canvas.height = Math.round(h * q); }
  Object.assign(canvas.style, { width: `${w}px`, height: `${h}px` });
  const g = canvas.getContext('2d');
  g.setTransform(q, 0, 0, q, 0, 0);
  g.clearRect(0, 0, w, h);
  return g;
}

/** A soft line over a pale fill: the last minute and a half (TabChart). */
function chart(canvas, data, on, least) {
  const [w, h] = [canvas.parentElement.clientWidth, canvas.parentElement.clientHeight];
  if (!w || h <= 6) return;
  const g = ready(canvas, w, h), start = data.findIndex((v) => !Number.isNaN(v));
  if (canvas.dataset.signs) { signs(g, canvas, data, on, least, w, h); return; }
  if (start < 0 || data.length - start < 2) return;
  const style = getComputedStyle(canvas), peak = Math.max(least, ...data.slice(start)) * 1.15;
  const x = (i) => (w * i) / (data.length - 1), y = (i) => h - 3 - (data[i] / peak) * (h - 8);
  const line = () => { g.lineTo(x(start), y(start)); for (let i = start + 1; i < data.length; i++) { const m = (x(i - 1) + x(i)) / 2; g.bezierCurveTo(m, y(i - 1), m, y(i), x(i), y(i)); } };
  g.beginPath(); g.moveTo(x(start), h); line(); g.lineTo(w, h); g.closePath();
  g.globalAlpha = on ? 0.16 : 0.06; g.fillStyle = style.getPropertyValue('--a'); g.fill();
  g.beginPath(); g.moveTo(x(start), y(start)); line();
  g.globalAlpha = on ? 1 : 0.35; g.strokeStyle = style.getPropertyValue('--c'); g.lineWidth = 2.2; g.lineJoin = 'round'; g.stroke();
  g.globalAlpha = 1;
}

/** The same in characters: the line by its slope, what is under it filled (TabSignChart). */
function signs(g, canvas, data, on, least, w, h) {
  const high = 12, wide = high * WIDE, cols = Math.floor(w / wide), rows = Math.floor(h / high), chart = signChart(data, cols, rows, least);
  if (!chart) return;
  const css = (k) => getComputedStyle(canvas).getPropertyValue(`--${k}`), quiet = mix(css('b'), css('c'), 0.35), left = (w - cols * wide) / 2;
  g.font = `400 ${high}px "Geist Mono", monospace`;
  g.textBaseline = 'middle';
  for (const [lines, colour] of [[chart.under, canvas.dataset.signs], [chart.line, css('c')]]) {
    g.fillStyle = on ? colour : quiet;
    lines.forEach((line, y) => { for (let x = 0; x < cols; x++) if (line[x] !== ' ') g.fillText(line[x], left + x * wide, h - (rows - y - 0.5) * high); });
  }
}

function wanted(w, h, home, server) {
  const b = server ?? [1300, 705], a = home ?? b, pad = 70, dist = Math.hypot(a[0] - b[0], a[1] - b[1]);
  let wide = Math.max(300, Math.abs(a[0] - b[0]) + pad * 2), tall = Math.max(190, Math.abs(a[1] - b[1]) + dist * 0.1 + pad * 1.6);
  if (wide / tall < w / h) wide = (tall * w) / h; else tall = (wide * h) / w;
  return [(a[0] + b[0]) / 2 - wide / 2, (a[1] + b[1]) / 2 - tall / 2 - 8, wide, tall];
}

/** One point a place: the servers of one city stand together, the chosen one in front. */
function spots(s) {
  const list = new Map();
  for (const v of s.servers) {
    if (!v.at) continue;
    const key = v.at.map((x) => x.toFixed(0)).join('/'), on = v.id === s.server?.id, was = list.get(key);
    if (!was || on) list.set(key, { id: v.id, name: v.city, at: v.at, on: on || Boolean(was?.on) });
  }
  return [...list.values()];
}

const land = new Map();
function paintMap(canvas, hits, map, s, home, to, tile, font, hover) {
  const [w, h] = [canvas.parentElement.clientWidth, canvas.parentElement.clientHeight];
  if (!w || !h) return;
  const css = (k) => tile.style.getPropertyValue(`--${k}`), ground = tile.classList.contains('bare') ? css('b') : css('b'), ink = css('c'), accent = css('a'), earth = mix(ground, ink, 0.09);
  const g = ready(canvas, w, h), [vx, vy, vw] = map.view, k = w / vw;
  const on = (p) => [(p[0] - vx) * k, (p[1] - vy) * k];
  g.fillStyle = ground; g.fillRect(0, 0, w, h);
  g.save(); g.scale(k, k); g.translate(-vx, -vy);
  g.fillStyle = earth; g.strokeStyle = ground; g.lineWidth = 1.4 / k; g.lineJoin = 'round';
  for (const [code, c] of Object.entries(s.world.countries)) {
    const [x0, y0, x1, y1] = c.box;
    if (x1 < vx || y1 < vy || x0 > vx + vw || y0 > vy + h / k) continue;
    if (!land.has(code)) land.set(code, new Path2D(c.d));
    g.fill(land.get(code)); g.stroke(land.get(code));
  }
  g.restore();
  const me = on(home);
  if (to && map.way > 0.01) {
    const b = on(to), bend = [(me[0] + b[0]) / 2, Math.min(me[1], b[1]) - Math.hypot(me[0] - b[0], me[1] - b[1]) * 0.22];
    const mid = (p, q, t) => [p[0] + (q[0] - p[0]) * t, p[1] + (q[1] - p[1]) * t], first = mid(me, bend, map.way), end = mid(first, mid(bend, b, map.way), map.way);
    g.beginPath(); g.moveTo(...me); g.quadraticCurveTo(...first, ...end);
    g.strokeStyle = accent; g.lineWidth = 2.5; g.lineCap = 'round'; g.stroke();
  }
  const dot = (p, r, fillStyle, stroke, line) => { g.beginPath(); g.arc(...p, r, 0, 7); g.fillStyle = fillStyle; g.fill(); if (stroke) { g.strokeStyle = stroke; g.lineWidth = line; g.stroke(); } };
  dot(me, 5.5, ink);
  const list = spots(s);
  for (const p of list) if (!p.on) dot(on(p.at), 5, ground, ink, 2);
  if (to) dot(on(to), 9, accent, ground, 3);
  // Each name goes to the right of its point, or to the left where the tile ends; one that would lie on another is left out.
  const taken = list.map((p) => { const [x, y] = on(p.at); return [x - 7, y - 7, x + 7, y + 7]; });
  g.textBaseline = 'middle'; g.lineJoin = 'round';
  for (const p of [...list].sort((a, b) => (b.id === hover) - (a.id === hover) || b.on - a.on)) {
    const strong = p.on || p.id === hover;
    g.font = `${strong ? 600 : 500} 13px "${font}", Geist, sans-serif`;
    const [x, y] = on(p.at), wide = g.measureText(p.name).width, gap = p.on ? 15 : 11;
    const free = (r) => r[0] > 6 && r[2] < w - 6 && r[1] > 2 && r[3] < h - 2 && !taken.some((t) => t[0] < r[2] && t[2] > r[0] && t[1] < r[3] && t[3] > r[1]);
    const right = [x + gap, y - 8, x + gap + wide, y + 8], left = [x - gap - wide, y - 8, x - gap, y + 8];
    const at = free(right) ? right : free(left) ? left : p.on ? (right[2] < w - 6 ? right : left) : null;
    if (!at) continue;
    taken.push(at);
    g.globalAlpha = strong ? 1 : 0.8;
    g.strokeStyle = earth; g.lineWidth = 3; g.strokeText(p.name, at[0], y);
    g.fillStyle = ink; g.fillText(p.name, at[0], y);
    g.globalAlpha = 1;
  }
  for (const b of hits.children) { const p = list.find((q) => q.id === b.dataset.spot); if (p) { const [x, y] = on(p.at); b.style.transform = `translate(${x - 15}px, ${y - 15}px)`; } }
}

/** The sign-in V2pn shows while there is no subscription; nothing of it is the provider's but the colours. */
function signIn(name, links) {
  return `<h2>${esc(name)}: вход</h2><div class="cols"><section><b>По ссылке на подписку</b><p class="m">Она есть в кабинете провайдера или в его сообщении.</p><span class="field">https://</span><button type="button" class="pv-push" data-do="signin">Добавить</button></section>
    ${links.pay || links.cabinet ? `<section><b>Подписки ещё нет</b><p class="m">${links.pay ? 'Выберите тариф' : 'Получите её'} на сайте провайдера и вернитесь сюда.</p><button type="button" class="pv-push quiet" data-do="${links.pay ? 'pay' : 'cabinet'}">${links.pay ? 'Выбрать тариф' : 'Открыть сайт'}</button></section>` : ''}</div>`;
}

/** Whether the title bar over <tab> is dark: V2pn's own bar follows the tab's ground. */
export const isDark = (tab) => luminance(tab.look.colors.bg) < 0.2;
export { rowsOf };
