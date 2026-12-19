// Where the tiles of a screen stand: V2pn's own grid (TabGrid in TabPaint.cs), tile by tile into the first place it fits.
// Pure, so the editor's preview and the window agree to the pixel.

export const COLUMNS = 12;
export const ROWS = 8;
const MIN_ROW = 58;

/** Below the first width a screen has two columns, below the second one. */
export const SLIM = 800;
export const MINI = 520;
export const acrossOf = (width) => (width >= SLIM ? COLUMNS : width >= MINI ? 2 : 1);

/** The height of one row: eight fill the window, and a window too low for them scrolls. */
export const rowOf = (height, gap, across) => (across < COLUMNS ? 72 : Math.max(MIN_ROW, Math.floor(((height - (ROWS + 1) * gap) / ROWS) * 100) / 100));

/** Each tile's columns and rows. In a narrow window the small ones go in pairs, one left without a pair takes the width. */
function sizes(blocks, across) {
  if (across === COLUMNS) return blocks.map((b) => [b.w, b.h]);
  // A drawing as tall as the whole window would push everything under it out of sight.
  const tall = (b) => Math.max(b.w >= 8 && b.h === 1 ? 1 : 2, b.kind === 'ascii' || b.look === 'globe' ? Math.min(4, b.h) : b.h);
  const list = blocks.map((b) => [COLUMNS, tall(b)]);
  if (across === 2) {
    const small = blocks.map((b, i) => i).filter((i) => blocks[i].w <= 4);
    for (let k = 0; k + 1 < small.length; k += 2) {
      const [a, b] = [small[k], small[k + 1]];
      list[a] = list[b] = [COLUMNS / 2, Math.max(tall(blocks[a]), tall(blocks[b]))];
    }
  }
  return list;
}

/** [{x, y, w, h}] in columns and rows, in the order of <blocks>. */
export function place(blocks, across = COLUMNS) {
  const taken = [];
  return sizes(blocks, across).map(([w, h]) => {
    for (let y = 0; ; y++) {
      while (taken.length < y + h) taken.push(new Array(COLUMNS).fill(false));
      for (let x = 0; x + w <= COLUMNS; x++) {
        let free = true;
        for (let r = y; free && r < y + h; r++) for (let c = x; free && c < x + w; c++) free = !taken[r][c];
        if (!free) continue;
        for (let r = y; r < y + h; r++) taken[r].fill(true, x, x + w);
        return { x, y, w, h };
      }
    }
  });
}

/** The same in pixels of a screen <width> by <height>: {boxes: [{x, y, w, h}], bottom, column, row}. */
export function boxes(blocks, width, height, gap, across = acrossOf(width)) {
  const row = rowOf(height, gap, across);
  const column = (width - (COLUMNS + 1) * gap) / COLUMNS;
  const list = place(blocks, across).map((p) => ({
    x: gap + p.x * (column + gap), y: gap + p.y * (row + gap),
    w: Math.max(0, p.w * column + (p.w - 1) * gap), h: p.h * row + (p.h - 1) * gap,
  }));
  return { boxes: list, bottom: Math.max(0, ...list.map((b) => b.y + b.h)) + gap, column, row };
}
