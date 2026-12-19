// What V2pn draws with characters in a provider's tab, as V2pn draws it (TabSigns.cs, TabLever.cs, TabGlobe.cs, TabChain.cs,
// TabAscii.cs): a sheet of cells, V2pn's own drawings (assets/tab/signs.json), the globe. What moves and when is in alive.js.

/** Every character of Geist Mono is 0.6 as wide as it is high. */
export const WIDE = 0.6;
/** The tones of a cell. */
export const [INK, LAMP, QUIET, FAINT] = [0, 1, 2, 3];

const ANY = '#/\\|-_+*:.<>=%&';
export const noise = () => ANY[Math.floor(Math.random() * ANY.length)];
export const clamp = (v, a, b) => Math.min(b, Math.max(a, v));

/** Cells, each with a character and a tone. */
export class Sheet {
  constructor(cols = 0, rows = 0) { this.size(cols, rows); }

  size(cols, rows) {
    [cols, rows] = [clamp(Math.floor(cols) || 0, 0, 1000), clamp(Math.floor(rows) || 0, 0, 1000)];
    if (cols !== this.cols || rows !== this.rows) Object.assign(this, { cols, rows, signs: new Array(cols * rows), tones: new Uint8Array(cols * rows) });
    this.signs.fill(' ');
    return this;
  }

  at(x, y) { return x >= 0 && y >= 0 && x < this.cols && y < this.rows ? this.signs[y * this.cols + x] : ' '; }

  put(x, y, sign, tone = INK) {
    if (x < 0 || y < 0 || x >= this.cols || y >= this.rows) return;
    this.signs[y * this.cols + x] = sign;
    this.tones[y * this.cols + x] = tone;
  }

  copy(from) {
    this.size(from.cols, from.rows);
    from.signs.forEach((s, i) => { this.signs[i] = s; });
    this.tones.set(from.tones);
    return this;
  }

  /** Paints the sheet with its first cell at <x>, <y>, in cells <high> tall. */
  paint(g, x, y, high, tones) {
    const wide = high * WIDE, { cols, rows } = this;
    g.font = fontOf(high);
    g.textBaseline = 'middle';
    g.textAlign = 'left';
    for (let t = 0; t < tones.length; t++) {
      g.fillStyle = tones[t];
      for (let r = 0; r < rows; r++) {
        // In short runs, so that a character never drifts from its cell.
        for (let c = 0; c < cols;) {
          const i = r * cols + c;
          if (this.signs[i] === ' ' || this.tones[i] !== t) { c++; continue; }
          let text = '', n = c;
          while (n < cols && text.length < 24 && this.signs[r * cols + n] !== ' ' && this.tones[r * cols + n] === t) text += this.signs[r * cols + n++];
          g.fillText(text, x + c * wide, y + (r + 0.5) * high);
          c = n;
        }
      }
    }
  }
}

/** Characters lower than ten pixels are a step heavier: thin ones fade into a pale ground. */
export const fontOf = (high) => `${high < 10 ? 500 : 400} ${high}px "Geist Mono", monospace`;

// ---------------------------------------------------------------- signs.json

let art = null, coming = null;
/** V2pn's drawings; null until they have come. */
export const signArt = () => art;
export const loadSigns = () => (coming ??= fetch('/assets/tab/signs.json').then((r) => { if (!r.ok) throw new Error('signs.json'); return r.json(); })
  .then((data) => { art = readSigns(data); return art; }, (e) => { coming = null; throw e; }));
/** For tests and the build: the same from data that is there already. */
export const setSigns = (data) => { art = readSigns(data); return art; };

function readSigns(data) {
  const places = data.across * data.down, glyphs = [...data.signs].map((sign, i) => {
    const dark = [...data.dark.slice(i * places, (i + 1) * places)].map((d) => parseInt(d, 16) / 15), tone = dark.reduce((a, v) => a + v, 0) / places;
    return { sign, tone, shape: dark.map((v) => v - tone) };
  });
  const split = (d) => ({ ...d, lines: d.art.split('\n') });
  return {
    across: data.across, down: data.down, glyphs, coast: data.coast, order: [...glyphs].sort((a, b) => a.tone - b.tone).map((g) => g.sign),
    lever: { ...data.lever, frames: data.lever.frames.map(split) }, chain: data.chain.map(split),
  };
}

/** The character <steps> darker than <sign>. */
export function darker(sign, steps) {
  const i = art.order.indexOf(sign);
  return art.order[clamp((i < 0 ? art.order.length >> 1 : i) + steps, 0, art.order.length - 1)];
}

const put = (sheet, lines, left, top, tone) => lines.forEach((line, y) => { for (let x = 0; x < line.length; x++) if (line[x] !== ' ') sheet.put(left + x, top + y, line[x], tone); });
const light = (sheet, spans, left = 0, sign = null) => { for (const [y, a, b] of spans) for (let x = a; x < b; x++) sheet.put(left + x, y, sign ? sign(x, y) : sheet.at(left + x, y), LAMP); };

/** The switch with its handle at <at> (-1 down, 1 up); <lamps> are three, true for a light that is on. */
export function leverSheet(sheet, at, lamps, knob) {
  const { cols, rows, frames, lamps: places } = art.lever, frame = frames[leverFrame(at)];
  sheet.size(cols, rows);
  put(sheet, frame.lines, 0, 0, INK);
  places.forEach((spans, i) => { if (lamps[i]) light(sheet, spans); });
  if (knob) light(sheet, frame.knob);
  return sheet;
}
export const leverFrame = (at) => clamp(Math.round(((at + 1) / 2) * (art.lever.frames.length - 1)), 0, art.lever.frames.length - 1);

// ---------------------------------------------------------------- the way to a site

const WIRE = 9;
/** The height of a character of the chain in a tile <w> by <h>. */
export const chainHigh = (w, h) => Math.min(h / Math.max(...art.chain.map((s) => s.rows)), w / WIDE / art.chain.length / (Math.max(...art.chain.map((s) => s.cols)) + WIRE));

/** <passed> have answered (-1 before anything was asked), <failed> did not (-1 for none); <now> in seconds, <reach> is how far the current is on its way to the next one. */
export function chainSheet(sheet, cols, { passed, failed, running, now, reach }) {
  const all = art.chain, rows = Math.max(...all.map((s) => s.rows)), middle = rows >> 1;
  sheet.size(cols, rows);
  const part = sheet.cols / all.length, left = (i) => Math.round(part * (i + 0.5) - all[i].cols / 2);
  all.forEach((station, i) => {
    const behind = failed >= 0 && i > failed, from = left(i);
    put(sheet, station.lines, from, 0, behind ? FAINT : INK);
    // The glass burns where the answer has come and blinks where it is awaited; at the break it goes out in crosses.
    if (failed === i || (i < passed && !behind) || (running && i === passed && Math.floor(now / 0.16) % 2 === 0)) light(sheet, station.lit, from, failed === i ? (x, y) => ((x + y) % 2 ? ' ' : 'x') : null);
    if (i + 1 < all.length) wire(i, from + station.cols + 1, left(i + 1) - 1);
  });
  return sheet;

  function wire(i, a, b) {
    const torn = failed === i + 1, alive = i < passed && (failed < 0 || i < failed), far = !alive ? 0 : i === passed - 1 && !torn ? reach : 1;
    for (let x = a; x < b; x++) {
      const k = (x - a + 0.5) / (b - a);
      if (torn && Math.abs(k - 0.5) < 0.2) continue;
      const on = k <= far, run = (((x - now * 16) % 8) + 8) % 8;
      sheet.put(x, middle, !on ? '-' : run < 1 ? '@' : run < 2 ? 'o' : '=', on ? LAMP : QUIET);
    }
    if (!torn) return;
    const at = (a + b) >> 1;
    for (const [dx, dy, sign] of [[0, 0, 'X'], [-2, -1, '\\'], [2, -1, '/'], [-2, 1, '/'], [2, 1, '\\'], [0, -2, '\''], [0, 2, '.']]) sheet.put(at + dx, middle + dy, sign, LAMP);
  }
}

// ---------------------------------------------------------------- graphs and numbers

const BODY = '.:;+xX%@';
/** The last minute and a half as a wave of characters (TabSignChart): its edge by shape, darker towards the foot. */
export function graphSheet(sheet, data, on, least) {
  const { cols, rows } = sheet, start = data.findIndex((v) => !Number.isNaN(v)), n = data.length;
  if (start < 0 || n - start < 2 || cols < 4 || rows < 2) return sheet;
  const first = Math.ceil((start * (cols - 1)) / (n - 1)), top = Math.max(least, ...data.slice(start)) * 1.15, levels = new Float64Array(cols * 2);
  for (let x = first * 2; x < cols * 2; x++) {
    const at = (x * (n - 1)) / (cols * 2 - 1), i = clamp(Math.floor(at), start, n - 2), k = clamp(at - i, 0, 1);
    levels[x] = 1 + ((data[i] + (data[i + 1] - data[i]) * k * k * (3 - 2 * k)) / top) * (rows * 4 - 2);
  }
  for (let x = first; x < cols; x++) {
    const [a, b] = [levels[x * 2], levels[x * 2 + 1]], full = Math.floor(Math.min(a, b) / 4);
    for (let y = 0; y < rows && y * 4 < Math.max(a, b); y++) {
      if (y < full) { sheet.put(x, rows - 1 - y, BODY[clamp(Math.floor((1 - (y + 0.5) / full) * 5) + 2, 0, BODY.length - 1)], on ? LAMP : FAINT); continue; }
      let bits = 0;
      for (let q = 0; q < 4; q++) { const level = y * 4 + 3 - q; bits |= (level < a ? 1 << (q * 2) : 0) | (level < b ? 2 << (q * 2) : 0); }
      sheet.put(x, rows - 1 - y, art.coast[bits], on ? INK : FAINT);
    }
  }
  return sheet;
}

const DIGITS = {
  0: '01110 10001 10011 10101 11001 10001 01110', 1: '010 110 010 010 010 010 111', 2: '01110 10001 00001 00110 01000 10000 11111', 3: '01110 10001 00001 00110 00001 10001 01110',
  4: '00010 00110 01010 10010 11111 00010 00010', 5: '11111 10000 11110 00001 00001 10001 01110', 6: '01110 10000 10000 11110 10001 10001 01110', 7: '11111 00001 00010 00100 01000 01000 01000',
  8: '01110 10001 10001 01110 10001 10001 01110', 9: '01110 10001 10001 01111 00001 00001 01110', ',': '00 00 00 00 00 11 01', '.': '0 0 0 0 0 0 1', ' ': '0 0 0 0 0 0 0',
};
/** <text> in dots of two characters: {dots: Set of "x,y", cols}. */
export function digits(text) {
  const dots = new Set();
  let left = 0;
  for (const c of text) {
    const rows = (DIGITS[c] ?? DIGITS[' ']).split(' ');
    rows.forEach((row, y) => { for (let x = 0; x < row.length; x++) if (row[x] === '1') { dots.add(`${(left + x) * 2},${y}`); dots.add(`${(left + x) * 2 + 1},${y}`); } });
    left += rows[0].length + 1;
  }
  return { dots, cols: Math.max(0, (left - 1) * 2) };
}

// ---------------------------------------------------------------- the globe

const RAD = Math.PI / 180;
const [MAP_W, MAP_H] = [2400, 1540];
const north = (lat) => (-MAP_W / (2 * Math.PI)) * Math.log(Math.tan(Math.PI / 4 + (lat * RAD) / 2));
const TOP = north(83.5);
/** A point of the map (world.json) as [longitude, latitude]. */
export const toLonLat = ([x, y]) => [(x / MAP_W) * 360 - 180, (2 * Math.atan(Math.exp((-(y + TOP) * 2 * Math.PI) / MAP_W)) - Math.PI / 2) / RAD];

const SEA = 255, ICE = 254, [BALL_W, BALL_H] = [1440, 720];
/** Which country is where on the ball, read once from the map. */
export class Earth {
  constructor(world) {
    this.codes = Object.keys(world.countries).sort().slice(0, ICE);
    const flat = new Uint8Array(MAP_W * MAP_H).fill(SEA);
    this.codes.forEach((code, id) => fill(flat, world.countries[code].d, id));
    this.ball = new Uint8Array(BALL_W * BALL_H);
    for (let r = 0; r < BALL_H; r++) {
      const lat = 90 - ((r + 0.5) * 180) / BALL_H, y = Math.floor(north(lat) - TOP);
      for (let c = 0; c < BALL_W; c++) this.ball[r * BALL_W + c] = lat < -66 ? ICE : lat > 83.4 || y < 0 || y >= MAP_H ? SEA : flat[y * MAP_W + Math.floor(((c + 0.5) * MAP_W) / BALL_W)];
    }
  }

  /** What lies in a direction from the middle of the ball. */
  at(x, y, z) {
    const c = Math.floor((Math.atan2(y, x) / (2 * Math.PI) + 0.5) * BALL_W), r = Math.floor((0.5 - Math.asin(clamp(z, -1, 1)) / Math.PI) * BALL_H);
    return this.ball[Math.min(BALL_H - 1, r) * BALL_W + Math.min(BALL_W - 1, c)];
  }
}

/** Fills an outline ("M1,2L3,4…Z", many of them) by the lines of the picture, the holes left out. */
function fill(flat, d, id) {
  const rows = new Map();
  let start = null, last = null;
  const edge = ([x0, y0], [x1, y1]) => {
    for (let y = Math.max(0, Math.ceil(Math.min(y0, y1) - 0.5)); y < MAP_H && y + 0.5 < Math.max(y0, y1); y++) {
      if (!rows.has(y)) rows.set(y, []);
      rows.get(y).push(x0 + ((y + 0.5 - y0) * (x1 - x0)) / (y1 - y0));
    }
  };
  for (const [, command, rest] of d.matchAll(/([MLZ])([^MLZ]*)/g)) {
    if (command === 'Z') { if (last && start) edge(last, start); continue; }
    const at = rest.split(',').map(Number);
    if (command === 'M') start = at; else edge(last, at);
    last = at;
  }
  for (const [y, row] of rows) {
    row.sort((a, b) => a - b);
    for (let i = 0; i + 1 < row.length; i += 2) flat.fill(id, y * MAP_W + clamp(Math.ceil(row[i] - 0.5), 0, MAP_W), y * MAP_W + clamp(Math.ceil(row[i + 1] - 0.5), 0, MAP_W));
  }
}

export const vec = ([lon, lat]) => [Math.cos(lat * RAD) * Math.cos(lon * RAD), Math.cos(lat * RAD) * Math.sin(lon * RAD), Math.sin(lat * RAD)];
export const lonLat = ([x, y, z]) => [Math.atan2(y, x) / RAD, Math.atan2(z, Math.hypot(x, y)) / RAD];
const dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
export const apart = (a, b) => Math.acos(clamp(dot(a, b), -1, 1));
export function between(a, b, t) {
  const w = apart(a, b);
  if (w < 1e-4) return a;
  const [p, q] = [Math.sin((1 - t) * w) / Math.sin(w), Math.sin(t * w) / Math.sin(w)];
  return a.map((v, i) => v * p + b[i] * q);
}
/** East, north and towards the eye for a ball looked at from over <lon>, <lat>. */
function axes({ lon, lat }) {
  const [sl, cl, sb, cb] = [Math.sin(lon * RAD), Math.cos(lon * RAD), Math.sin(lat * RAD), Math.cos(lat * RAD)];
  return [[-sl, cl, 0], [-sb * cl, -sb * sl, cb], [cb * cl, cb * sl, sb]];
}
/** Where direction <v> stands in a tile <w> by <h>, <up> radii over the ground: [x, y, seen]. */
export function project(view, w, h, v, up = 0) {
  const [e, n, o] = axes(view), x = dot(v, e), y = dot(v, n);
  return [w / 2 + x * view.r * (1 + up), h / 2 - y * view.r * (1 + up), dot(v, o) > 0 || Math.hypot(x, y) * (1 + up) > 1];
}
/** The country under a point of the tile, or null. */
export function under(earth, view, w, h, px, py) {
  const x = (px - w / 2) / view.r, y = (h / 2 - py) / view.r, rest = 1 - x * x - y * y;
  if (rest <= 0) return null;
  const [e, n, o] = axes(view), z = Math.sqrt(rest);
  return earth.codes[earth.at(...[0, 1, 2].map((i) => x * e[i] + y * n[i] + z * o[i]))] ?? null;
}

const OWN = ':=+xoX8%', OTHER = '.,:;!|i?', CHOSEN = 'xXX88%%@', ids = new Int16Array(8);
/** The ball in cells <high> tall. <lit> is the country that glows, <hover> the one under the pointer, <served> a Set of those with servers, <spots> the directions of the servers. */
export function globeSheet(sheet, earth, view, w, h, high, { lit, hover, served, spots, dark }) {
  sheet.size(w / (high * WIDE), h / high);
  const { cols, rows } = sheet, { r } = view, [[ex, ey, ez], [nx, ny, nz], [ox, oy, oz]] = axes(view);
  const own = earth.codes.map((c) => served.has(c)), [litId, hoverId] = [earth.codes.indexOf(lit), earth.codes.indexOf(hover)];
  const cut = r > Math.min(w, h) / 2 + 2, stepX = (high * WIDE) / 2 / r, stepY = high / 4 / r, rim = 1 - (high * 0.4) / r, net = (high * WIDE * 30) / r;
  const off = (d) => Math.abs((((d % 20) + 30) % 20) - 10);
  for (let row = 0; row < rows; row++) {
    const top = ((rows / 2 - row) * high) / r;
    for (let col = 0; col < cols; col++) {
      const left = ((col - cols / 2) * high * WIDE) / r;
      let edge = 0, count = 0, first = -1, mixed = false;
      for (let i = 0; i < 8; i++) {
        const x = left + ((i % 2) + 0.5) * stepX, y = top - ((i >> 1) + 0.5) * stepY, rest = 1 - x * x - y * y;
        ids[i] = SEA;
        if (rest <= 0) continue;
        if (rest < 1 - rim * rim) edge |= 1 << i;
        const z = Math.sqrt(rest), id = ids[i] = earth.at(x * ex + y * nx + z * ox, x * ey + y * ny + z * oy, x * ez + y * nz + z * oz);
        if (id === SEA) continue;
        count++;
        if (first < 0) first = id; else if (first !== id) mixed = true;
      }
      let sign = ' ', tone = QUIET;
      const mx = left + stepX, my = top - 2 * stepY, rest = 1 - mx * mx - my * my;
      if (edge) {
        [sign, tone] = [art.coast[edge], INK];
      } else if (count) {
        // Light from the upper left: on a dark tile what is lit is dense, on a pale one what is in the shade.
        const bright = clamp((mx * -0.5 + my * 0.5 + Math.sqrt(Math.max(0, rest)) * 0.75) * 0.85 + 0.05, 0, 0.999), mine = own[first];
        const ramp = first === litId ? CHOSEN : first === hoverId || mine ? OWN : OTHER;
        tone = first === litId ? LAMP : mine ? INK : QUIET;
        sign = ramp[Math.floor((dark ? bright : 0.999 - bright) * ramp.length)];
        if (count < 8 || mixed) {
          let part = 0;
          for (let i = 0; i < 8; i++) if (ids[i] === first) part |= 1 << i;
          sign = art.coast[part];
        } else if (first === hoverId && first !== litId) sign = darker(sign, 8);
      } else if (rest > 0) {
        // The sea is a net of meridians and parallels: without it a turning ball would not look as if it turned.
        const z = Math.sqrt(rest), [lon, lat] = lonLat([mx * ex + my * nx + z * ox, mx * ey + my * ny + z * oy, mx * ez + my * nz + z * oz]);
        if (off(lon) * Math.cos(lat * RAD) < net || off(lat) < net * 1.6) [sign, tone] = ['.', FAINT];
      }
      // A ball larger than its tile melts away at the edges.
      if (cut && sign !== ' ') {
        const far = Math.min(Math.min(col + 1, cols - col) / 9, Math.min(row + 1, rows - row) / 5);
        if (far < 1 && ((col * 7919 + row * 104729) % 97) / 97 > far) sign = ' ';
      }
      if (sign !== ' ') sheet.put(col, row, sign, tone);
    }
  }
  for (const v of spots) {
    const [x, y, seen] = project(view, w, h, v);
    if (!seen) continue;
    const c = Math.floor((x - (w - cols * high * WIDE) / 2) / (high * WIDE)), l = Math.floor((y - (h - rows * high) / 2) / high);
    sheet.put(c - 1, l, ' ');
    sheet.put(c + 1, l, ' ');
    sheet.put(c, l, 'O');
  }
  return sheet;
}

/** A way over the ground from <a> to <b>, as far as it has grown; with <flow> (seconds) the traffic runs along it. */
export function globeWay(sheet, view, w, h, high, { a, b, grown, flow = null, tone = LAMP }) {
  const parts = 260, lift = Math.min(0.3, 0.07 + apart(a, b) * 0.16), cells = new Map(), wide = high * WIDE;
  const [x0, y0] = [(w - sheet.cols * wide) / 2, (h - sheet.rows * high) / 2];
  for (let i = 0; i <= parts * grown; i++) {
    const t = i / parts, [px, py, seen] = project(view, w, h, between(a, b, t), Math.sin(Math.PI * t) * lift);
    if (!seen) continue;
    const x = (px - x0) / wide, y = (py - y0) / high, [cx, cy] = [Math.floor(x), Math.floor(y)], key = `${cx},${cy}`;
    const bit = 1 << (Math.floor((y - cy) * 4) * 2 + Math.floor((x - cx) * 2)), was = cells.get(key);
    if (was) was.bits |= bit; else cells.set(key, { x: cx, y: cy, bits: bit, t });
  }
  // The way is read over the land: the cells beside it are cleared first.
  for (const c of cells.values()) { sheet.put(c.x - 1, c.y, ' '); sheet.put(c.x + 1, c.y, ' '); }
  for (const c of cells.values()) {
    const near = flow == null ? 1 : (((c.t * 3 - flow * 0.55) % 1) + 1) % 1;
    sheet.put(c.x, c.y, flow != null && near > 0.93 ? '@' : flow != null && near > 0.82 ? 'O' : flow != null && near > 0.74 ? 'o' : art.coast[c.bits], tone);
  }
}
