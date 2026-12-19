// A drawing made of characters, as V2pn draws it (TabAscii.cs): how large it stands in its tile, which of its characters
// are lamps, and how a picture becomes one. Nothing in here needs the page but readPicture.
import { MAX_ART } from '../../../../hub/lib/tab.mjs';
import { luminance, mix } from './paint.js';

/** Every character of Geist Mono is 0.6 as wide as it is high. */
export const WIDE = 0.6;
const LARGEST = 22;

/** The accent as a light on <ground>: on a pale one a shade deeper, or thin characters would fade into it. */
export const lampOf = (accent, ground) => (luminance(ground) > 0.4 ? mix(accent, '#000000', 0.13) : accent);

/** The drawing as lines of runs: [[{text, lit}]], and the height of one character in a place <w> by <h>. */
export function drawingOf({ art, lit }, w, h) {
  const lines = String(art ?? '').split('\n').map((l) => l.trimEnd()), lamps = String(lit ?? '').split('\n');
  const cols = Math.max(1, ...lines.map((l) => l.length));
  const rows = lines.map((line, y) => {
    const runs = [];
    for (let x = 0; x < line.length; x++) {
      const on = line[x] !== ' ' && lamps[y]?.[x] === '1', last = runs.at(-1);
      if (last && last.lit === on) last.text += line[x]; else runs.push({ text: line[x], lit: on });
    }
    return runs;
  });
  return { rows, cols, high: Math.max(1, Math.min(w / (cols * WIDE), h / lines.length, LARGEST)) };
}

/** A character by the direction of the edge that runs through its cell: <angle> in degrees, 0 is level, y goes down. */
function edgeSign(angle, low) {
  const a = ((angle % 180) + 180) % 180;
  if (a < 22.5 || a >= 157.5) return low ? '_' : '-';
  if (a < 67.5) return '\\';
  return a < 112.5 ? '|' : '/';
}

// A cell is looked at as 6 by 10 points, the shape of a character.
const SX = 6, SY = 10;

/**
 * A picture ({data, width, height} as a canvas gives it) as a drawing <cols> characters wide: {art, lit}. What differs
 * from the backdrop is drawn, edges by their direction and fills with "#"; what is in colour becomes the lamps. Null
 * when there is nothing to draw.
 */
export function toSigns({ data, width, height }, cols) {
  const at = (x, y) => (y * width + x) * 4;
  // The backdrop is what most of the border is; a see-through one needs no guess.
  const border = [];
  for (let x = 0; x < width; x += Math.max(1, width >> 5)) border.push(at(x, 0), at(x, height - 1));
  for (let y = 0; y < height; y += Math.max(1, height >> 5)) border.push(at(0, y), at(width - 1, y));
  const solid = border.filter((i) => data[i + 3] > 127);
  const middle = (k) => { const v = solid.map((i) => data[i + k]).sort((a, b) => a - b); return v[v.length >> 1]; };
  const back = solid.length * 2 >= border.length ? [middle(0), middle(1), middle(2)] : null;
  const ink = new Uint8Array(width * height), hot = new Uint8Array(width * height);
  let [x0, y0, x1, y1] = [width, height, -1, -1];
  for (let y = 0; y < height; y++) {
    for (let x = 0; x < width; x++) {
      const i = at(x, y);
      if (data[i + 3] < 128) continue;
      const [r, g, b] = [data[i], data[i + 1], data[i + 2]];
      if (back && Math.abs(r - back[0]) + Math.abs(g - back[1]) + Math.abs(b - back[2]) < 110) continue;
      ink[y * width + x] = 1;
      if (Math.max(r, g, b) - Math.min(r, g, b) > 90) hot[y * width + x] = 1;
      if (x < x0) x0 = x;
      if (x > x1) x1 = x;
      if (y < y0) y0 = y;
      if (y > y1) y1 = y;
    }
  }
  if (x1 < x0) return null;
  const [w, h] = [x1 - x0 + 1, y1 - y0 + 1];
  const wide = Math.max(4, Math.min(cols, MAX_ART[0], Math.floor((MAX_ART[1] * w) / h / WIDE)));
  const tall = Math.max(1, Math.min(MAX_ART[1], Math.round((wide * h * WIDE) / w)));
  const share = (mask, gx, gy, nx, ny) => {
    const [a, b] = [x0 + (gx * w) / nx, x0 + ((gx + 1) * w) / nx], [c, d] = [y0 + (gy * h) / ny, y0 + ((gy + 1) * h) / ny];
    let sum = 0, n = 0;
    for (let y = Math.floor(c); y < Math.max(Math.floor(c) + 1, d); y++) for (let x = Math.floor(a); x < Math.max(Math.floor(a) + 1, b); x++) { sum += mask[y * width + x] ?? 0; n++; }
    return sum / n;
  };
  const cover = new Float32Array(wide * SX * tall * SY), across = wide * SX;
  for (let y = 0; y < tall * SY; y++) for (let x = 0; x < across; x++) cover[y * across + x] = share(ink, x, y, across, tall * SY);
  const c = (x, y) => (x < 0 || y < 0 || x >= across || y >= tall * SY ? 0 : cover[y * across + x]);
  const art = [], lit = [];
  for (let gy = 0; gy < tall; gy++) {
    let line = '', lamps = '';
    for (let gx = 0; gx < wide; gx++) {
      let sum = 0, mass = 0, xx = 0, yy = 0, xy = 0;
      for (let y = gy * SY; y < (gy + 1) * SY; y++) {
        for (let x = gx * SX; x < (gx + 1) * SX; x++) {
          const v = c(x, y), dx = (c(x + 1, y) - c(x - 1, y)) / 2, dy = (c(x, y + 1) - c(x, y - 1)) / 2;
          sum += v;
          mass += v * (y - gy * SY);
          xx += dx * dx;
          yy += dy * dy;
          xy += dx * dy;
        }
      }
      const full = sum / (SX * SY), strong = xx + yy, plain = strong > 1e-6 ? Math.hypot(xx - yy, 2 * xy) / strong : 0;
      const lamp = full >= 0.1 && share(hot, gx, gy, wide, tall) > 0.3;
      line += full < 0.1 ? ' ' : full > 0.82 ? '#'
        : strong > 0.02 && plain > 0.55 ? edgeSign((90 * Math.atan2(2 * xy, xx - yy)) / Math.PI + 90, mass / sum > SY * 0.62)
          : '.:+*'[Math.min(3, Math.floor(full * 4))];
      lamps += lamp ? '1' : '0';
    }
    art.push(line.trimEnd());
    lit.push(lamps.replace(/0+$/, ''));
  }
  return { art: art.join('\n'), lit: lit.join('\n').trimEnd() };
}

/** The picture of <file> small enough to look through quickly, as toSigns takes it; throws with a Russian message. */
export async function readPicture(file) {
  let image;
  try { image = await createImageBitmap(file); } catch { throw new Error('Не получилось открыть картинку. Нужен PNG, JPG или WebP.'); }
  try {
    const scale = Math.min(1, 960 / Math.max(image.width, image.height));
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

/** The graph in characters (TabSignChart): {line, under}, two drawings of <cols> by <rows> over each other. Null while there is too little to draw. */
export function signChart(data, cols, rows, least) {
  const start = data.findIndex((v) => !Number.isNaN(v)), n = data.length;
  if (start < 0 || n - start < 2 || cols < 4 || rows < 2) return null;
  const first = Math.ceil((start * (cols - 1)) / (n - 1)), peak = Math.max(least, ...data.slice(start)) * 1.15;
  const level = (x) => {
    const at = (x * (n - 1)) / (cols - 1), i = Math.min(n - 2, Math.max(start, Math.floor(at)));
    return ((data[i] + (data[i + 1] - data[i]) * Math.min(1, Math.max(0, at - i))) / peak) * (rows - 0.01);
  };
  const empty = () => Array.from({ length: rows }, () => new Array(cols).fill(' ')), [line, under] = [empty(), empty()];
  for (let x = first; x < cols; x++) {
    const v = level(x), low = Math.floor(v), high = Math.floor(level(Math.min(cols - 1, x + 1)));
    for (let y = 0; y < low; y++) under[rows - 1 - y][x] = '#';
    line[rows - 1 - low][x] = high > low ? '/' : high < low ? '\\' : v - low < 0.5 ? '_' : '-';
    for (let y = Math.min(low, high) + 1; y < Math.max(low, high); y++) { line[rows - 1 - y][x] = '|'; under[rows - 1 - y][x] = ' '; }
  }
  return { line: line.map((l) => l.join('')), under: under.map((l) => l.join('')) };
}
