// What moves in a provider's tab, for one player: the switch that is pulled, the globe that turns, current in a drawing, the
// code for a phone, words that change as a cipher, the light that spreads over the window, a drawing that flies off
// (TabLever.cs, TabGlobe.cs, TabAscii.cs, TabQr.cs, TabChain.cs, TabLight.cs: the same numbers). The tiles have canvases with
// data-sign and words with data-cipher; blocks.js puts them there, player.js tells when something has changed.
import { alongOf, drawingOf, tonesOf } from './ascii.js';
import { luminance } from './paint.js';
import { HOME, instead } from './sample.js';
import { Earth, LAMP, INK, FAINT, QUIET, Sheet, WIDE, apart, between, chainHigh, chainSheet, clamp, darker, digits, fontOf, globeSheet, globeWay, graphSheet, leverFrame, leverSheet, loadSigns, lonLat, noise, project, signArt, toLonLat, under, vec } from './signs.js';

export const calm = typeof matchMedia !== 'undefined' && matchMedia('(prefers-reduced-motion: reduce)').matches;
/** How long what moves for beauty alone goes on after the last move of the mouse, ms. */
const PATIENCE = 60_000;

const dpr = () => Math.min(2, (typeof devicePixelRatio === 'undefined' ? 1 : devicePixelRatio) || 1);
/** The context of <canvas> cleared and ready to draw in pixels of the tab, <w> by <h>. */
export function ready(canvas, w, h) {
  const q = dpr() * (w < 1400 ? 1.5 : 1);
  if (canvas.width !== Math.round(w * q) || canvas.height !== Math.round(h * q)) { canvas.width = Math.round(w * q); canvas.height = Math.round(h * q); }
  Object.assign(canvas.style, { width: `${w}px`, height: `${h}px` });
  const g = canvas.getContext('2d');
  g.setTransform(q, 0, 0, q, 0, 0);
  g.clearRect(0, 0, w, h);
  return g;
}

const balls = new WeakMap();
const earthOf = (world) => { if (!balls.has(world)) balls.set(world, new Earth(world)); return balls.get(world); };

/** Where a server is as [lon, lat]; a pool "somewhere in Europe" stands in the middle of it. */
const placeOf = (v) => (v?.code === 'EU' ? [10, 50.5] : v?.at ? toLonLat(v.at) : null);
const turn = (d) => ((((d + 180) % 360) + 360) % 360) - 180;

/** How far a racer has run at <now> (ms), 0 to 1. Who has not answered yet comes ever nearer to the end and never reaches it. */
export function ran(race, id, now) {
  const answer = race.answers.get(id);
  const on = (at) => 0.9 * (1 - Math.exp(-(at - race.since) / 1000 / (1.6 + ((race.list.findIndex((v) => v.id === id) * 37) % 100) / 60)));
  if (!answer) return on(now);
  const k = clamp((now - answer.at) / 250, 0, 1), from = on(answer.at);
  return answer.ms > 0 ? from + (1 - from) * k : from * (1 - k);
}

// The sample of the code: the address of V2pn's site. In V2pn it is the person's own subscription.
const CODE = ['1111111001100000101111111', '1000001001010011001000001', '1011101011100011101011101', '1011101010110110001011101', '1011101010011000101011101', '1000001010001111101000001', '1111111010101010101111111', '0000000011000000100000000', '1011111001101111001111100', '0011000000101100110000010', '1000101001111111001011011', '1001100111111010100100001', '0111001000111110011110111', '1011100111101010110101010', '1001111011000101101111011', '1010110110110001001110001', '1010011100011111111110100', '0000000011111001100011000', '1111111001100010101010111', '1000001010010000100011000', '1011101011111101111110100', '1011101011010101111011111', '1011101010000110100001101', '1000001001111001110111001', '1111111011101111000111111'];

// TabLever: seconds a pull is believed, for the connection is not up the moment the handle is.
const BELIEVED = 2.5;
// TabAscii.
const GRAINS = [5, 4, 3, 2, 1], STEPS = 12, WAVE = 38, CREST = 4, RETURNS = 600, GLASS = 8, LARGEST = 22;
// TabGlobe, TabChain, TabLight.
const CELL = 7.5, REACHES = 0.4, ROW = 13, SPREADS = 950, FLIES = 1900, AHEAD = 26, BEHIND = 130;

export class Alive {
  constructor(player) {
    Object.assign(this, { player, root: player.root, states: new Map(), said: new Map(), touched: performance.now(), sheet: new Sheet(), raf: 0, wave: null, flight: null, pulled: false });
    const { root } = this;
    root.addEventListener('pointerdown', (e) => this.down(e));
    root.addEventListener('pointermove', (e) => this.move(e));
    for (const name of ['pointerup', 'pointercancel']) root.addEventListener(name, (e) => this.up(e));
    root.addEventListener('pointerleave', () => { for (const st of this.states.values()) st.pointer = null; this.paint(); });
    if (typeof document !== 'undefined') document.addEventListener('pointermove', () => { this.touched = performance.now(); if (!this.raf) this.run(); }, { passive: true });
  }

  get active() { return performance.now() - this.touched < PATIENCE && !document.hidden; }

  state(key, fresh) { if (!this.states.has(key)) this.states.set(key, fresh()); return this.states.get(key); }

  // ---------------------------------------------------------------- the clock

  /** Something has changed: everything is drawn again now, and goes on by itself while it has to. */
  paint() {
    for (const st of this.states.values()) st.due = 0;
    this.speak();
    this.run();
  }

  run() {
    if (this.raf) return;
    const step = (now) => { this.raf = 0; if (this.draw(now)) this.raf = requestAnimationFrame(step); };
    this.raf = requestAnimationFrame(step);
  }

  /** Draws what is due; true while something is going to move. */
  draw(now) {
    const { player, root } = this;
    if (!root.isConnected || !player.tab) return false;
    let goes = false;
    const canvases = root.querySelectorAll('canvas[data-sign]');
    if (canvases.length && !signArt()) { loadSigns().then(() => this.paint(), () => {}); return false; }
    for (const canvas of canvases) {
      const box = canvas.parentElement, [w, h] = [box.clientWidth, box.clientHeight], [name, arg] = canvas.dataset.sign.split(':');
      const c = this.at(canvas);
      if (w < 8 || h < 8 || !c) continue;
      const { st } = c;
      if (now >= (st.due ?? 0)) {
        const pace = this[name]({ ...c, canvas, arg, w, h, now, t: now / 1000, s: player.s });
        st.due = pace && !calm ? now + pace : Infinity;
      }
      goes ||= st.due !== Infinity;
    }
    if (this.wave || this.flight) { this.over(now); goes = true; }
    return goes;
  }

  /** What <canvas> is about: its block, its tile's colours, and the state that outlives its element. */
  at(canvas) {
    const { player } = this, tile = canvas.closest('.pv-b'), block = player.tab.pages.find((p) => p.id === player.page)?.blocks.find((b) => b.id === tile?.dataset.b);
    if (!block) return null;
    const f = player.paint.fills[block.tone || 'card'] ?? player.paint.fills.card;
    return { b: block, f, tones: tonesOf(f), st: this.state(`${player.page}/${block.id}/${canvas.dataset.sign}`, () => ({})) };
  }

  // ---------------------------------------------------------------- words

  /** Words that change as a cipher being broken: signs first, then the letters, from left to right (TabCipher). */
  speak() {
    const { player } = this, cipher = player.tab?.look.cipher === true && !calm;
    for (const el of this.root.querySelectorAll('[data-cipher]')) {
      const key = `${player.page}/${el.closest('.pv-b')?.dataset.b}/${el.dataset.cipher}`, says = el.dataset.says, was = this.said.get(key);
      this.said.set(key, says);
      if (!cipher || !was || was === says || !says) continue;
      clearInterval(el.timer);
      const most = Math.max(was.length, says.length), pace = Math.min(1, 16 / most);
      let step = 0;
      const next = () => {
        step++;
        if (step > most * pace + 6 || !el.isConnected) { clearInterval(el.timer); el.textContent = says; return; }
        let line = '';
        for (let i = 0; i < most; i++) { const at = step - i * pace, after = says[i]; line += at < 0 ? was[i] ?? '' : at >= 6 ? after ?? '' : after === ' ' ? ' ' : after || at < 3 ? noise() : ''; }
        el.textContent = line;
      };
      el.textContent = was;
      el.timer = setInterval(next, 34);
    }
  }

  // ---------------------------------------------------------------- the switch

  lever({ canvas, st, w, h, t, s, tones }) {
    const { lever } = signArt(), phase = instead(s.state) ? 'off' : s.phase;
    if (st.at == null) Object.assign(st, { at: phase === 'off' ? -1 : 1, speed: 0, last: t });
    if (st.phase !== phase) Object.assign(st, { phase, waits: t });
    if (st.follow && (t - st.follow.since > BELIEVED || st.follow.up === (phase !== 'off'))) st.follow = null;
    const to = st.follow ? (st.follow.up ? 1 : -1) : phase === 'off' ? -1 : 1;
    let left = Math.min(0.08, t - st.last);
    st.last = t;
    const moves = () => !st.held && (Math.abs(st.at - to) > 0.004 || Math.abs(st.speed) > 0.05);
    if (calm && !st.held) Object.assign(st, { at: to, speed: 0 });
    for (; left > 0 && moves(); left -= 0.01) {
      const dt = Math.min(0.01, left);
      st.speed += ((to - st.at) * 230 - st.speed * 15) * dt;
      st.at += st.speed * dt;
      // It hits the end of its slot and bounces a little.
      if (Math.abs(st.at) > 1) { st.at = clamp(st.at, -1, 1); st.speed *= Math.abs(st.speed) < 0.5 ? 0 : -0.34; }
    }
    const waited = t - st.waits, n = lever.lamps.length;
    const lamps = lever.lamps.map((_, i) => phase === 'on' || (phase === 'wait' && ((waited > (i + 1) * 0.6 && i < n - 1) || (i === Math.min(n - 1, Math.floor(waited / 0.6)) && Math.floor(waited / 0.16) % 2 === 0))));
    leverSheet(this.sheet, st.at, lamps, st.at > 0.55 && (phase !== 'off' || st.held?.moved));
    const high = Math.min(w / (lever.cols * WIDE), h / lever.rows, 16), [x, y] = [(w - lever.cols * high * WIDE) / 2, (h - lever.rows * high) / 2];
    this.sheet.paint(ready(canvas, w, h), x, y, high, tones);
    const knob = lever.frames[leverFrame(st.at)].knob, mean = (f) => knob.reduce((a, k) => a + f(k), 0) / Math.max(1, knob.length);
    Object.assign(st, { way: (high * lever.rows) / 4, knob: [x + mean((k) => (k[1] + k[2]) / 2) * high * WIDE, y + mean((k) => k[0] + 0.5) * high] });
    return moves() ? 30 : phase === 'wait' ? 160 : st.follow ? 200 : 0;
  }

  // ---------------------------------------------------------------- the globe

  globe({ canvas, st, f, w, h, now, t, s, tones }) {
    const earth = earthOf(s.world), off = instead(s.state) != null, phase = off ? 'off' : s.phase, { race } = s, base = Math.min(w, h) * 0.485;
    const home = toLonLat(HOME(s.world)), to = phase === 'off' ? null : placeOf(s.server);
    let want = null;
    if (race) {
      const places = race.list.map(placeOf).filter(Boolean), middle = (i) => places.map((p) => p[i]).sort((a, b) => a - b)[places.length >> 1];
      if (places.length) want = [middle(0), middle(1), base * 1.7];
    } else if (to) {
      const [a, b] = [vec(home), vec(to)], [lon, lat] = lonLat(between(a, b, 0.5));
      want = [lon, lat + 4, clamp((w * 0.56) / (2 * Math.sin(Math.max(apart(a, b), 0.12) / 2)), base, base * 1.9)];
    }
    if (st.view == null || st.size !== `${w}x${h}`) {
      const [lon, lat, r] = want ?? [st.view?.lon ?? 30, st.view?.lat ?? 24, base];
      Object.assign(st, { view: { lon, lat, r }, size: `${w}x${h}`, last: t, spin: 0, free: 0, way: to ? 1 : 0, to: s.server?.id });
    }
    const { view } = st, dt = clamp(t - st.last, 0, 0.15), free = st.drag || now < st.free;
    st.last = t;
    if (st.to !== s.server?.id) Object.assign(st, { to: s.server?.id, way: 0 });
    if (want && !free) {
      const k = calm ? 1 : 1 - Math.exp(-dt * 3.4);
      view.lon += turn(want[0] - view.lon) * k;
      view.lat += (want[1] - view.lat) * k;
      view.r += (want[2] - view.r) * k;
    } else if (!st.drag && !calm) {
      view.lon += dt * (free ? st.spin : 6);
      st.spin *= Math.exp(-dt * 1.6);
      if (!want) { view.r += (base - view.r) * (1 - Math.exp(-dt * 3)); if (!free) view.lat += (24 - view.lat) * (1 - Math.exp(-dt * 1.2)); }
    }
    st.way = !to ? 0 : calm ? 1 : Math.min(phase === 'on' ? 1 : 0.55, st.way + dt * 1.3);

    const over = st.pointer ? this.meant(st, earth, w, h, s) : null, served = new Set(s.servers.map((v) => v.code).filter(Boolean));
    const lit = race ? race.list.find((v) => v.id === race.first)?.code : to ? s.server.code : null;
    const key = [view.lon.toFixed(2), view.lat.toFixed(2), view.r.toFixed(1), w, h, lit, over?.code, f.ground, served.size].join();
    if (st.key !== key) {
      const spots = new Map(s.servers.filter((v) => v.code !== 'EU' && v.at).map((v) => [v.at.join(), vec(placeOf(v))]));
      globeSheet(st.land ??= new Sheet(), earth, view, w, h, CELL, { lit, hover: over?.code, served, spots: spots.values(), dark: luminance(f.ground) < 0.2 });
      st.key = key;
    }
    const sheet = this.sheet.copy(st.land), way = (b, o) => globeWay(sheet, view, w, h, CELL, { a: vec(home), b: vec(b), ...o });
    if (race) for (const v of race.list) { const end = placeOf(v); if (end) way(end, { grown: ran(race, v.id, now), tone: !race.first || race.first === v.id ? LAMP : QUIET }); }
    else if (to) way(to, { grown: st.way, flow: phase === 'on' && st.way >= 1 && !calm ? t : null });
    const g = ready(canvas, w, h);
    sheet.paint(g, (w - sheet.cols * CELL * WIDE) / 2, (h - sheet.rows * CELL) / 2, CELL, tones);
    this.marks(g, { st, f, w, h, s, home, to, race, over, tones });
    const flying = want && !free && (Math.abs(turn(want[0] - view.lon)) > 0.05 || Math.abs(want[1] - view.lat) > 0.05 || Math.abs(want[2] - view.r) > 0.5);
    return race || flying || free || (to && st.way < (phase === 'on' ? 1 : 0.55)) ? 33 : this.active ? (to ? 100 : 120) : 0;
  }

  /** The server a press at the pointer means: the nearest place with one, else the country under it. */
  meant(st, earth, w, h, s) {
    const [px, py] = st.pointer, best = (list) => list.find((v) => v.id === s.server?.id) ?? [...list].sort((a, b) => a.ms - b.ms)[0];
    let near = null;
    for (const v of s.servers) {
      if (!v.at || v.code === 'EU') continue;
      const [x, y, seen] = project(st.view, w, h, vec(placeOf(v))), d = Math.hypot(x - px, y - py);
      if (seen && d < 13 && (!near || d < near.d)) near = { v, d };
    }
    const code = near?.v.code ?? under(earth, st.view, w, h, px, py);
    return code ? { code, server: near ? near.v : best(s.servers.filter((v) => v.code === code)) ?? null } : null;
  }

  marks(g, { st, f, w, h, s, home, to, race, over, tones }) {
    const marks = [], on = (p) => project(st.view, w, h, vec(p)), font = this.player.paint.text;
    const add = (place, text, strong, other = null) => { const [x, y, seen] = on(place); if (seen) marks.push({ x, y, text, strong, pin: true, other: other && on(other) }); };
    if (race) for (const v of [...race.list].filter((r) => race.answers.get(r.id)?.ms > 0).sort((a, b) => race.answers.get(a.id).ms - race.answers.get(b.id).ms)) { const p = placeOf(v); if (p) add(p, `${v.city} ${race.answers.get(v.id).ms}`, race.first === v.id); }
    else if (to) add(to, s.server.city, true, home);
    add(home, 'Вы', false, race ? null : to);
    if (over && !(to && over.code === s.server.code)) {
      const name = s.world.countries[over.code]?.ru ?? over.server?.city ?? over.code;
      marks.unshift({ x: st.pointer[0], y: st.pointer[1], text: over.server ? `${name}, ${over.server.ms} мс` : `${name}, серверов нет`, strong: false, pin: false, other: null });
    }
    const taken = [];
    g.textBaseline = 'middle';
    g.font = `600 13px "${font}", Geist, sans-serif`;
    for (const m of marks.sort((a, b) => b.strong - a.strong)) {
      if (m.x < 4 || m.y < 8 || m.x > w - 4 || m.y > h - 8) continue;
      const colour = tones[m.strong ? LAMP : INK], circle = (r, c) => { g.beginPath(); g.arc(m.x, m.y, r, 0, 7); g.fillStyle = c; g.fill(); };
      if (m.pin) { circle(7, f.ground); circle(4.5, colour); }
      const wide = g.measureText(m.text).width + 16, left = m.x - 11 - wide, right = m.x + 11;
      let [x, y] = [right + wide < w ? right : Math.max(2, left), m.y - 11];
      // The label stands on the side away from the other end, or under the point: on the way between them it would hide it.
      if (m.other && m.other[0] > m.x) [x, y] = left > 2 ? [left, y] : [clamp(m.x - 14, 2, Math.max(2, w - wide - 2)), m.other[1] <= m.y ? m.y + 12 : m.y - 34];
      y = clamp(y, 2, Math.max(2, h - 24));
      if (taken.some((b) => x < b[0] + b[2] && x + wide > b[0] && y < b[1] + 22 && y + 22 > b[1])) continue;
      taken.push([x, y, wide]);
      g.fillStyle = colour;
      g.beginPath();
      g.roundRect(x, y, wide, 22, 11);
      g.fill();
      g.fillStyle = m.strong ? f.onAccent : f.ground;
      g.fillText(m.text, x + 8, y + 11.5);
    }
  }

  // ---------------------------------------------------------------- the board, the lanes, the code, the way to a site

  board({ canvas, st, f, w, h, now, tones }) {
    const { m } = this.player, high = 8, on = m.phase === 'on', wide = high * WIDE;
    const said = this.player.value('downw'), cut = said.lastIndexOf(' '), [text, unit] = [said.slice(0, cut), said.slice(cut + 1)];
    if (st.text !== text) { const { dots, cols } = digits(text); Object.assign(st, { fresh: st.dots && !calm ? new Set([...dots].filter((d) => !st.dots.has(d))) : new Set(), since: now, text, dots, cols }); }
    if (now - st.since > 280) st.fresh.clear();
    const g = ready(canvas, w, h), sheet = graphSheet(this.sheet.size(w / wide, h / high), m.speeds, on, 64 * 1024);
    sheet.paint(g, (w - sheet.cols * wide) / 2, h - sheet.rows * high, high, tones);
    const cell = Number(canvas.dataset.cell), across = st.cols * cell * WIDE;
    g.font = `400 14px "${this.player.paint.text}", Geist, sans-serif`;
    // The number stands on clean ground, whatever the graph behind it does.
    g.fillStyle = f.ground;
    g.fillRect(0, 0, across + 8 + g.measureText(unit).width + 12, 7 * cell + 6);
    g.fillStyle = f.muted;
    g.textBaseline = 'alphabetic';
    g.fillText(unit, across + 8, 7 * cell - 3);
    sheet.size(st.cols, 7);
    for (const d of st.dots) { const [x, y] = d.split(',').map(Number); sheet.put(x, y, st.fresh.has(d) ? noise() : '#'); }
    sheet.paint(g, 0, 0, cell, tones);
    return st.fresh.size ? 50 : 0;
  }

  lane({ canvas, arg, w, h, now, s, tones }) {
    const high = 12, { sheet } = this;
    if (!s.race) return 0;
    sheet.size(w / (high * WIDE), 1);
    const at = Math.floor(ran(s.race, arg, now) * (sheet.cols - 1));
    for (let x = 0; x <= at; x++) sheet.put(x, 0, x === at ? '>' : '=', x > at - 4 ? LAMP : QUIET);
    sheet.paint(ready(canvas, w, h), 0, (h - high) / 2, high, tones);
    return 60;
  }

  chain({ canvas, st, w, h, t, s, tones }) {
    const { passed, failed, running } = s.check, high = chainHigh(w, h);
    if (st.passed !== passed) Object.assign(st, { passed, since: t });
    chainSheet(this.sheet, w / (high * WIDE), { passed, failed, running, now: t, reach: calm ? 1 : clamp((t - st.since) / REACHES, 0, 1) });
    this.sheet.paint(ready(canvas, w, h), (w - this.sheet.cols * high * WIDE) / 2, (h - this.sheet.rows * high) / 2, high, tones);
    return running || (passed > 0 && t - st.since < REACHES) ? 60 : passed > 0 && this.active ? 90 : 0;
  }

  qr({ canvas, st, w, h, s, tones }) {
    st.share = calm ? Number(s.qr) : clamp((st.share ?? Number(s.qr)) + (s.qr ? 0.045 : -0.07), 0, 1);
    const { share } = st, n = CODE.length, m = Math.max(1, Math.floor(Math.min(w, h) / (n + 4))), whole = m * (n + 4), [x0, y0] = [Math.floor((w - whole) / 2), Math.floor((h - whole) / 2)];
    const g = ready(canvas, w, h);
    if (share > 0) { g.globalAlpha = share; g.fillStyle = '#FFFFFF'; g.beginPath(); g.roundRect(x0, y0, whole, whole, 10); g.fill(); g.globalAlpha = 1; }
    g.font = fontOf(m);
    g.textAlign = 'center';
    g.textBaseline = 'middle';
    for (let y = 0; y < n; y++) {
      for (let x = 0; x < n; x++) {
        const dark = CODE[y][x] === '1', corner = (x < 8 && y < 8) || (x > n - 9 && y < 8) || (x < 8 && y > n - 9), [px, py] = [x0 + (x + 2) * m, y0 + (y + 2) * m];
        if (share > 0 && ((x * 73 + y * 151) % 89) / 89 < share * 1.02) { if (dark) { g.fillStyle = '#121211'; g.fillRect(px, py, m, m); } continue; }
        // Hidden, only its three corners are there; the rest is noise that keeps moving.
        if (corner ? !dark : Math.random() > 0.46) continue;
        g.fillStyle = corner ? (share > 0.5 ? '#121211' : tones[INK]) : tones[share > 0.5 ? QUIET : FAINT];
        g.fillText(corner ? '#' : noise(), px + m / 2, py + m / 2);
      }
    }
    return (s.qr && share < 1) || (!s.qr && share > 0) ? 33 : !s.qr && this.active ? 420 : 0;
  }

  // ---------------------------------------------------------------- a drawing

  ascii({ canvas, st, b, w, h, now, t, s, tones }) {
    const look = b.look || 'state', phase = look === 'always' || look === 'fly' || s.works ? 'on' : s.phase === 'wait' ? 'wait' : 'off';
    const about = `${b.art}\n\n${b.lit}`;
    if (st.about !== about) Object.assign(st, { about, d: drawingOf(b), far: null, focus: st.about == null && !calm && String(b.art).split('\n').length >= 12 ? 0 : GRAINS.length - 1, phase: null });
    const { d } = st, n = d.lamps.length;
    if (st.phase !== phase) {
      const first = st.phase == null;
      st.phase = phase;
      if (phase === 'off' || first || calm) Object.assign(st, { from: 0, to: phase === 'on' ? n : phase === 'wait' ? n >> 1 : 0 }); else if (phase === 'on') st.from = 0;
      st.stepped = now;
    }
    if (now - (st.stepped ?? 0) >= 85 && !calm) {
      st.stepped = now;
      const step = Math.max(1, Math.ceil(n / STEPS));
      if (st.focus < GRAINS.length - 1) st.focus++;
      else if (phase === 'on') st.to = Math.min(n, st.to + step);
      else if (phase === 'wait' && n) { const run = Math.max(step, Math.floor(n / 3)); st.to = st.to >= n + run ? step : st.to + step; st.from = Math.max(0, st.to - run); }
    }
    const every = GRAINS[st.focus], high = Math.min(w / (d.cols * WIDE), h / d.rows, LARGEST), { sheet } = this, g = ready(canvas, w, h);
    let [x0, y0] = [(w - d.cols * high * WIDE) / 2, (h - d.rows * high) / 2];
    Object.assign(st, { high, left: x0, top: y0 });
    if (this.flight?.st === st) return 0;
    const back = now - (st.back ?? -Infinity);
    if (back < RETURNS) { const k = (1 - back / RETURNS) ** 2; x0 -= k * w; y0 += k * h * 0.6; }
    const sign = (x, y) => d.lines[y]?.[x] ?? ' ';
    sheet.size(Math.ceil(d.cols / every), Math.ceil(d.rows / every));
    for (let y = 0; y < sheet.rows; y++) for (let x = 0; x < sheet.cols; x++) sheet.put(x, y, every === 1 ? sign(x, y) : coarse(sign, x * every, y * every, every));
    for (let i = Math.max(0, st.from); i < Math.min(st.to, n); i++) { const [x, y] = d.lamps[i].map((v) => Math.floor(v / every)); sheet.put(x, y, sheet.at(x, y), LAMP); }
    const flows = look === 'wires' && phase === 'on' && st.to >= n && !calm;
    if (every === 1 && flows) {
      st.far ??= [...alongOf(d)].map(([k, far]) => [...k.split(',').map(Number), far]);
      for (const [x, y, far] of st.far) if (far > 0 && (((far - t * 24) % WAVE) + WAVE) % WAVE > WAVE - CREST) sheet.put(x, y, darker(sign(x, y), 6), LAMP);
    }
    if (every === 1 && st.pointer) {
      // A lens under the pointer: the characters in it are darker, the middle of it burns.
      const [px, py] = [(st.pointer[0] - x0) / (high * WIDE), (st.pointer[1] - y0) / high];
      for (let y = Math.floor(py - GLASS); y <= py + GLASS; y++) for (let x = Math.floor(px - GLASS); x <= px + GLASS; x++) { const far = Math.hypot(x + 0.5 - px, (y + 0.5 - py) / WIDE) / GLASS; if (far < 1 && sign(x, y) !== ' ') sheet.put(x, y, darker(sign(x, y), Math.round((1 - far) * 14)), far < 0.72 ? LAMP : INK); }
    }
    sheet.paint(g, x0, y0, high * every, tones);
    return back < RETURNS ? 33 : st.focus < GRAINS.length - 1 || (n && (phase === 'wait' || (phase === 'on' && st.to < n))) ? 90 : flows && this.active ? 90 : 0;
  }

  // ---------------------------------------------------------------- over the whole window

  /** A picture of the tab as it is now, to lie over the next one while the light spreads; null where nothing is seen. */
  ghost() {
    const { root } = this;
    if (calm || !root.isConnected || !root.clientWidth || !root.offsetParent) return null;
    this.end();
    const ghost = root.cloneNode(true), old = root.querySelectorAll('canvas'), copies = ghost.querySelectorAll('canvas'), scrolled = [...root.querySelectorAll('.scroll, .pv-screen')].map((el) => el.scrollTop);
    old.forEach((c, i) => { if (c.width && c.height) copies[i].getContext('2d').drawImage(c, 0, 0); });
    ghost.removeAttribute('id');
    ghost.inert = true;
    ghost.classList.add('pv-ghost');
    return { el: ghost, scrolled };
  }

  /** The new tab is under the old one now, and a hole grows in the old one from the switch. */
  shine({ el, scrolled }) {
    const { root } = this, lever = [...root.querySelectorAll('canvas[data-sign="lever"]')].map((c) => [c, this.at(c)?.st.knob])[0], tile = root.querySelector('.k-connect');
    const spot = (node, [x, y]) => { const [a, r, k] = [node.getBoundingClientRect(), root.getBoundingClientRect(), this.zoom]; return [(a.left - r.left) / k + x, (a.top - r.top) / k + y]; };
    const [w, h] = [root.clientWidth, root.clientHeight], from = lever?.[1] ? spot(...lever) : tile ? spot(tile, [tile.clientWidth / 2, tile.clientHeight / 2]) : [w / 2, 0];
    Object.assign(el.style, { left: `${root.offsetLeft}px`, top: `${root.offsetTop}px`, width: `${w}px`, height: `${h}px` });
    root.after(el);
    el.querySelectorAll('.scroll, .pv-screen').forEach((box, i) => { box.scrollTop = scrolled[i] ?? 0; });
    this.wave = { el, from, since: null, far: Math.max(...[[0, 0], [w, 0], [0, h], [w, h]].map(([x, y]) => Math.hypot(x - from[0], y - from[1]))) + AHEAD, tones: tonesOf(this.player.paint.fills.none) };
    this.run();
  }

  end() { this.wave?.el.remove(); this.wave = null; }

  get zoom() { return this.root.getBoundingClientRect().width / Math.max(1, this.root.offsetWidth); }

  /** Lets the drawing that can fly off go; false when the screen has none. */
  fly() {
    if (calm || this.flight) return false;
    for (const canvas of this.root.querySelectorAll('canvas[data-sign="ascii"]')) {
      const c = this.at(canvas);
      if (c?.b.look !== 'fly' || !c.st.d) continue;
      const [a, r, k] = [canvas.getBoundingClientRect(), this.root.getBoundingClientRect(), this.zoom];
      this.flight = { st: c.st, since: null, x: (a.left - r.left) / k + c.st.left, y: (a.top - r.top) / k + c.st.top, high: c.st.high, tones: tonesOf(this.player.paint.fills.none) };
      this.paint();
      return true;
    }
    return false;
  }

  over(now) {
    const { root, wave, flight } = this, [w, h] = [root.clientWidth, root.clientHeight];
    if (!this.fx) { this.fx = document.createElement('canvas'); this.fx.className = 'pv-fx'; this.fx.setAttribute('aria-hidden', 'true'); }
    if (!this.fx.isConnected) (wave?.el ?? root).after(this.fx);
    Object.assign(this.fx.style, { left: `${root.offsetLeft}px`, top: `${root.offsetTop}px` });
    const g = ready(this.fx, w, h), { sheet } = this;
    if (wave) {
      wave.since ??= now;
      const k = Math.min(1, (now - wave.since) / SPREADS), [cx, cy] = wave.from, wide = ROW * WIDE;
      // In steps of a row: the edge moves as characters do.
      const r = Math.round(((k < 0.5 ? 2 * k * k : 1 - (2 - 2 * k) ** 2 / 2) * wave.far) / ROW) * ROW;
      wave.el.style.clipPath = `path(evenodd, "M0 0H${w}V${h}H0Z M${cx + r} ${cy}A${r} ${r} 0 1 0 ${cx - r} ${cy}A${r} ${r} 0 1 0 ${cx + r} ${cy}Z")`;
      sheet.size(Math.ceil(w / wide), Math.ceil(h / ROW));
      for (let y = 0; y < sheet.rows; y++) {
        for (let x = 0; x < sheet.cols; x++) {
          const d = Math.hypot((x + 0.5) * wide - cx, (y + 0.5) * ROW - cy) - r;
          if (d < -BEHIND || d > AHEAD || Math.random() > (d > 0 ? 1 - d / AHEAD : 1 + d / BEHIND) * 0.8) continue;
          sheet.put(x, y, noise(), d > -34 ? LAMP : Math.random() < 0.5 ? INK : QUIET);
        }
      }
      sheet.paint(g, 0, 0, ROW, wave.tones);
      if (k >= 1) this.end();
    }
    if (flight) {
      flight.since ??= now;
      const k = (now - flight.since) / FLIES, { d } = flight.st, { high } = flight, wide = high * WIDE, go = (v) => v ** 1.8 * 1.12;
      const x = flight.x + go(k) * (w - flight.x + 80), y = flight.y - go(k) * (flight.y + d.rows * high + 60) + Math.sin(k * 7) * 10 * (1 - k);
      sheet.size(d.cols, d.rows);
      // All of it glows in the air: it passes over tiles of every colour.
      d.lines.forEach((line, r) => { for (let c = 0; c < line.length; c++) if (line[c] !== ' ') sheet.put(c, r, line[c], LAMP); });
      sheet.paint(g, Math.round(x / wide) * wide, Math.round(y / high) * high, high, flight.tones);
      g.font = fontOf(high * 1.6);
      g.fillStyle = flight.tones[LAMP];
      for (let back = 0.03; back < 0.3; back += 0.03) if (k > back) g.fillText('--', flight.x + go(k - back) * (w - flight.x + 80), flight.y + d.rows * high * 0.8 - go(k - back) * (flight.y + d.rows * high + 60));
      if (k >= 1) { flight.st.back = now; this.flight = null; this.paint(); }
    }
    if (!this.wave && !this.flight) this.fx.remove();
  }

  // ---------------------------------------------------------------- the mouse

  /** The canvas of <name> under the event with the point in it, in pixels of the tab. */
  hit(e, names) {
    const canvas = e.target.closest?.('.pv-sign')?.querySelector('canvas[data-sign]');
    if (!canvas || !names.includes(canvas.dataset.sign)) return null;
    const a = canvas.getBoundingClientRect();
    return { canvas, st: this.at(canvas)?.st, at: [(e.clientX - a.left) / this.zoom, (e.clientY - a.top) / this.zoom] };
  }

  down(e) {
    const hit = e.button ? null : this.hit(e, ['lever', 'globe']);
    this.pulled = false;
    if (!hit?.st) return;
    this.held = { ...hit, x: e.clientX, y: e.clientY };
    hit.canvas.parentElement.setPointerCapture(e.pointerId);
    if (hit.canvas.dataset.sign === 'lever') hit.st.held = { at: hit.st.at, moved: false };
    else Object.assign(hit.st, { drag: { ...hit.st.view, moved: false, x: e.clientX, t: performance.now() }, spin: 0 });
  }

  move(e) {
    const { held } = this;
    if (held) {
      const { st } = held, [dx, dy] = [(e.clientX - held.x) / this.zoom, (e.clientY - held.y) / this.zoom], now = performance.now();
      if (st.held) {
        if (Math.abs(dy) > 4) st.held.moved = true;
        if (st.held.moved) Object.assign(st, { at: clamp(st.held.at - dy / st.way, -1, 1), speed: 0 });
      } else if (st.drag) {
        const k = 57 / st.view.r, { drag } = st;
        if (Math.hypot(dx, dy) > 4) drag.moved = true;
        if (drag.moved) {
          Object.assign(st.view, { lon: drag.lon - dx * k, lat: clamp(drag.lat + dy * k, -60, 80) });
          st.spin = clamp(((-(e.clientX - drag.x) / this.zoom) * k * 1000) / Math.max(8, now - drag.t), -160, 160);
          Object.assign(drag, { x: e.clientX, t: now });
        }
        st.pointer = null;
      }
      st.due = 0;
      this.run();
      return;
    }
    const hit = this.hit(e, ['globe', 'ascii']);
    for (const st of this.states.values()) if (st.pointer && st !== hit?.st) { st.pointer = null; st.due = 0; }
    if (hit?.st) {
      Object.assign(hit.st, { pointer: hit.at, due: 0 });
      if (hit.st.view) hit.canvas.style.cursor = this.meant(hit.st, earthOf(this.player.s.world), hit.canvas.clientWidth, hit.canvas.clientHeight, this.player.s)?.server ? 'pointer' : 'grab';
    }
    this.run();
  }

  up(e) {
    const { held, player } = this;
    if (!held) return;
    this.held = null;
    const { st } = held, done = e.type === 'pointerup';
    if (st.held) {
      const { moved } = st.held;
      st.held = null;
      if (moved) {
        this.pulled = true;
        const up = st.at > 0;
        if (done) { st.follow = { up, since: performance.now() / 1000 }; if (up !== (player.m.phase !== 'off')) player.onDo('toggle', ''); }
      }
    } else if (st.drag) {
      const { moved } = st.drag;
      st.drag = null;
      if (moved) st.free = performance.now() + 4000;
      else if (done) {
        st.pointer = held.at;
        const to = this.meant(st, earthOf(player.s.world), held.canvas.clientWidth, held.canvas.clientHeight, player.s)?.server;
        if (to) player.onDo('server', to.id);
      }
    }
    this.paint();
  }

  /** The press that ends a pull is no press: told once. */
  swallow() { const { pulled } = this; this.pulled = false; return pulled; }
}

/** One character for a square of them: the one there is most of, or nothing where the square is mostly empty. */
function coarse(sign, x0, y0, every) {
  const count = new Map();
  let all = 0;
  for (let y = y0; y < y0 + every; y++) for (let x = x0; x < x0 + every; x++) { const c = sign(x, y); if (c !== ' ') { count.set(c, (count.get(c) ?? 0) + 1); all++; } }
  return all * 5 >= every * every * 2 ? [...count].reduce((a, b) => (b[1] > a[1] ? b : a))[0] : ' ';
}
