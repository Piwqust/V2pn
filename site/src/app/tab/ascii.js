// A drawing made of characters, as V2pn draws it (TabAscii.cs): which of its characters are lamps, the way current goes
// along its lines, and how a picture becomes one. Nothing in here needs the page but readPicture.
import { MAX_ART } from '../../../../hub/lib/tab.mjs';
import { luminance, mix } from './paint.js';
import { WIDE, clamp, signArt } from './signs.js';

/** The accent as a light on <ground>: on a pale one a shade deeper, or thin characters would fade into it. */
export const lampOf = (accent, ground) => (luminance(ground) > 0.4 ? mix(accent, '#000000', 0.13) : accent);
/** The colours of the tones of a sheet (signs.js) on a tile with fill <f>. */
export const tonesOf = (f) => [f.ink, lampOf(f.accent, f.ground), mix(f.ground, f.ink, 0.52), mix(f.ground, f.ink, 0.28)];

/** The drawing as {lines, cols, rows, lamps: [[x, y]]}; the lamps stand in the order they light up in. */
export function drawingOf({ art, lit }) {
  const lines = String(art ?? '').split('\n').map((l) => l.trimEnd()), marks = String(lit ?? '').split('\n');
  const cols = Math.max(1, ...lines.map((l) => l.length)), lamps = [];
  lines.forEach((line, y) => { for (let x = 0; x < line.length; x++) if (line[x] !== ' ' && marks[y]?.[x] === '1') lamps.push([x, y]); });
  // A row of things lights up from left to right, anything else from the top.
  const across = cols * WIDE > lines.length * 2;
  lamps.sort((a, b) => (across ? a[0] - b[0] || a[1] - b[1] : a[1] - b[1] || a[0] - b[0]));
  return { lines, cols, rows: lines.length, lamps };
}

/** How far every character is from the drawing's largest light along the drawing itself, as {"x,y": steps}: the way current goes. */
export function alongOf({ lines, cols, rows, lamps }) {
  const there = (x, y) => (lines[y]?.[x] ?? ' ') !== ' ';
  const reach = (start, ok) => {
    const far = new Map(start.map(([x, y]) => [`${x},${y}`, 0])), queue = [...start];
    for (let i = 0; i < queue.length; i++) {
      const [x, y] = queue[i], n = far.get(`${x},${y}`) + 1;
      for (let dy = -1; dy <= 1; dy++) for (let dx = -2; dx <= 2; dx++) { const key = `${x + dx},${y + dy}`; if (!far.has(key) && ok(x + dx, y + dy, key)) { far.set(key, n); queue.push([x + dx, y + dy]); } }
    }
    return far;
  };
  const left = new Map(lamps.map((l) => [l.join(), l]));
  let largest = [];
  while (left.size) {
    const group = [...reach([left.values().next().value], (x, y, key) => left.has(key)).keys()];
    if (group.length > largest.length) largest = group.map((k) => left.get(k));
    for (const k of group) left.delete(k);
  }
  return reach(largest.length ? largest : [[cols >> 1, rows >> 1]], there);
}

/**
 * A picture ({data, width, height} as a canvas gives it) as a drawing <cols> characters wide: {art, lit}. What differs
 * from the backdrop is drawn, what is in colour becomes the lamps. Every character is the one whose shape is nearest to
 * what is in its cell (the table of V2pn's own drawings, signs.json). Null when there is nothing to draw.
 */
export function toSigns({ data, width, height }, cols, signs = signArt()) {
  const at = (x, y) => (y * width + x) * 4, lightOf = (r, g, b) => (r * 0.3 + g * 0.59 + b * 0.11) / 255;
  // The backdrop is what most of the border is; a see-through one needs no guess.
  const border = [];
  for (let x = 0; x < width; x += Math.max(1, width >> 5)) border.push(at(x, 0), at(x, height - 1));
  for (let y = 0; y < height; y += Math.max(1, height >> 5)) border.push(at(0, y), at(width - 1, y));
  const solid = border.filter((i) => data[i + 3] > 127);
  const middle = (k) => { const v = solid.map((i) => data[i + k]).sort((a, b) => a - b); return v[v.length >> 1]; };
  const back = solid.length * 2 >= border.length ? [middle(0), middle(1), middle(2)] : null;
  let [x0, y0, x1, y1] = [width, height, -1, -1], sum = 0, seen = 0;
  for (let y = 0; y < height; y++) {
    for (let x = 0; x < width; x++) {
      const i = at(x, y);
      if (data[i + 3] < 128 || (back && Math.abs(data[i] - back[0]) + Math.abs(data[i + 1] - back[1]) + Math.abs(data[i + 2] - back[2]) < 60)) continue;
      sum += lightOf(data[i], data[i + 1], data[i + 2]);
      seen++;
      if (x < x0) x0 = x;
      if (x > x1) x1 = x;
      if (y < y0) y0 = y;
      if (y > y1) y1 = y;
    }
  }
  if (x1 < x0) return null;
  // A pale thing cut out of its ground is drawn as if it lay on a dark one.
  const ground = back ?? (sum / seen > 0.62 ? [0, 0, 0] : [255, 255, 255]), dim = lightOf(...ground);
  const [w, h, nx, ny] = [x1 - x0 + 1, y1 - y0 + 1, signs.across, signs.down];
  const wide = Math.max(4, Math.min(cols, MAX_ART[0], Math.floor((MAX_ART[1] * w) / h / WIDE)));
  const tall = Math.max(1, Math.min(MAX_ART[1], Math.round((wide * h * WIDE) / w)));
  const [W, H] = [wide * nx, tall * ny], light = new Float32Array(W * H), hot = new Uint8Array(W * H);
  for (let y = 0; y < H; y++) {
    const [c, d] = [Math.floor(y0 + (y * h) / H), Math.max(Math.floor(y0 + (y * h) / H) + 1, Math.ceil(y0 + ((y + 1) * h) / H))];
    for (let x = 0; x < W; x++) {
      const [a, b] = [Math.floor(x0 + (x * w) / W), Math.max(Math.floor(x0 + (x * w) / W) + 1, Math.ceil(x0 + ((x + 1) * w) / W))];
      let [r, g, v, n] = [0, 0, 0, 0];
      for (let j = c; j < Math.min(height, d); j++) {
        for (let k = a; k < Math.min(width, b); k++) {
          const i = at(k, j), q = data[i + 3] / 255;
          r += data[i] * q + ground[0] * (1 - q);
          g += data[i + 1] * q + ground[1] * (1 - q);
          v += data[i + 2] * q + ground[2] * (1 - q);
          n++;
        }
      }
      light[y * W + x] = lightOf(r / n, g / n, v / n);
      hot[y * W + x] = Math.max(r, g, v) - Math.min(r, g, v) > 76 * n ? 1 : 0;
    }
  }
  const l = (x, y) => light[clamp(y, 0, H - 1) * W + clamp(x, 0, W - 1)], ink = new Float32Array(W * H);
  for (let y = 0; y < H; y++) {
    for (let x = 0; x < W; x++) {
      const v = l(x, y), edge = Math.min(1, Math.hypot((l(x + 1, y) - l(x - 1, y)) * 0.65, (l(x, y + 1) - l(x, y - 1)) / 2) * 5.5);
      const tone = Math.min(1, Math.abs(v - dim) / Math.max(dim, 1 - dim));
      // An edge counts on the thing itself and not on the ground beside it, or every thin line would grow thick.
      const full = hot[y * W + x] ? Math.max(0.45, 0.35 + 0.65 * (dim > 0.5 ? 1 - clamp((v - 0.35) / 0.6, 0, 1) : clamp(v / 0.6, 0, 1))) : Math.max(tone ** 0.8 * 0.95, edge * Math.min(1, tone * 6));
      ink[y * W + x] = full < 0.11 ? 0 : full;
    }
  }
  const { glyphs } = signs, darkest = Math.max(...glyphs.map((g) => g.tone)), places = nx * ny, shape = new Float32Array(places), art = [], lit = [];
  for (let gy = 0; gy < tall; gy++) {
    let line = '', lamps = '';
    for (let gx = 0; gx < wide; gx++) {
      let mean = 0, warm = 0;
      for (let p = 0; p < places; p++) { const i = (gy * ny + Math.floor(p / nx)) * W + gx * nx + (p % nx); shape[p] = ink[i]; mean += ink[i]; warm += hot[i]; }
      mean /= places;
      let [best, least] = [' ', Infinity];
      if (mean > 0.004) {
        for (const g of glyphs) {
          // The darkest character is the darkest a cell can be.
          let away = 5 * (mean * darkest - g.tone) ** 2 * places;
          for (let p = 0; p < places && away < least; p++) away += ((shape[p] - mean) * 0.9 - g.shape[p]) ** 2;
          if (away < least) [best, least] = [g.sign, away];
        }
      }
      line += best;
      lamps += best !== ' ' && warm > places * 0.35 ? '1' : '0';
    }
    art.push(line.trimEnd());
    lit.push(lamps.replace(/0+$/, ''));
  }
  while (art.length > 1 && !art.at(-1)) { art.pop(); lit.pop(); }
  return { art: art.join('\n'), lit: lit.join('\n').trimEnd() };
}

/** The picture of <file> small enough to look through quickly, as toSigns takes it; throws with a Russian message. */
export async function readPicture(file) {
  let image;
  try { image = await createImageBitmap(file); } catch { throw new Error('Не получилось открыть картинку. Нужен PNG, JPG или WebP.'); }
  try {
    const scale = Math.min(1, 1280 / Math.max(image.width, image.height));
    const canvas = document.createElement('canvas');
    canvas.width = Math.max(1, Math.round(image.width * scale));
    canvas.height = Math.max(1, Math.round(image.height * scale));
    const g = canvas.getContext('2d', { willReadFrequently: true });
    g.imageSmoothingQuality = 'high';
    g.drawImage(image, 0, 0, canvas.width, canvas.height);
    return g.getImageData(0, 0, canvas.width, canvas.height);
  } finally {
    image.close();
  }
}
