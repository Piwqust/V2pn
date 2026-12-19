"""Makes v2rayN.Desktop/Assets/Tab/signs.json: what V2pn draws with characters in a provider's tab (TabSigns.cs; the site's
editor has a copy, site/scripts/prepare.mjs).

    python tools/signs/signs.py RENDERS [--blender PATH]     needs Pillow and numpy; with --blender it makes the renders first

Every character is chosen by its shape and not only by how dark it is: the cell and the characters of Geist Mono are
compared at 4 by 7 places, so an edge through a cell gets the character that runs the same way. "dark" is that table; the
site's editor makes characters of a provider's picture with it.
"""
import argparse
import json
import subprocess
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont

here = Path(__file__).resolve().parent
app = here.parents[1] / 'v2rayN/v2rayN.Desktop/Assets'
FONT = app / 'Fonts/GeistMono-Regular.ttf'
# Few letters, and only the round and the crossed ones: words must not appear in a drawing by chance.
SIGNS = ' .\'`,:;-_~"^!|/\\()<>[]{}=+*?ixoXO08&%$#@'
SX, SY = 4, 7
# Every character of Geist Mono is 0.6 as wide as it is high.
WIDE = 0.6


def glyphs():
    """How dark each character is at every place of its cell, 0..1."""
    font, out = ImageFont.truetype(str(FONT), 100), []
    top = (100 - sum(font.getmetrics())) / 2
    for sign in SIGNS:
        image = Image.new('L', (60, 100), 0)
        ImageDraw.Draw(image).text((0, top), sign, font=font, fill=255)
        dark = np.asarray(image, dtype=float) / 255
        out.append([dark[int(y * 100 / SY):int((y + 1) * 100 / SY), int(x * 60 / SX):int((x + 1) * 60 / SX)].mean() for y in range(SY) for x in range(SX)])
    # As the file has it, in sixteenths, so that the site's editor chooses the same.
    return np.round(np.array(out) * 15) / 15


GLYPHS = glyphs()


def nearest(ink):
    """<ink>: 0..1 at every place, rows * SY by cols * SX. The lines of the drawing."""
    rows, cols = ink.shape[0] // SY, ink.shape[1] // SX
    cells = ink.reshape(rows, SY, cols, SX).transpose(0, 2, 1, 3).reshape(rows, cols, SX * SY)
    mean, tone = cells.mean(2), GLYPHS.mean(1)
    shape, shapes = (cells - mean[..., None]) * 0.9, GLYPHS - tone[:, None]
    lines = []
    for y in range(rows):
        # The darkest character is the darkest a cell can be.
        away = ((shape[y][:, None] - shapes[None]) ** 2).mean(2) + 5 * (mean[y][:, None] * tone.max() - tone[None]) ** 2
        lines.append(''.join(SIGNS[i] for i in away.argmin(1)).rstrip())
    return lines


def drawing(image, box, cols, rows):
    """A render with a see-through ground as lines of characters, and which cells are glass."""
    a = np.asarray(image.convert('RGBA').crop(box).resize((cols * SX, rows * SY), Image.Resampling.LANCZOS), dtype=float) / 255
    there, light = a[..., 3], a[..., :3] @ [0.3, 0.59, 0.11]
    glass = (a[..., 0] - a[..., 2] > 0.3) & (there > 0.5)
    tone = np.clip((0.92 - light) / 0.8, 0, 1) ** 1.15
    gy, gx = np.gradient(np.where(there > 0.5, light, 1))
    ay, ax = np.gradient(there)
    edge = np.clip(np.hypot(gx * SX / WIDE, gy * SY) * 0.92 - 0.06, 0, 1)
    rim = np.clip(np.hypot(ax, ay) * 3.4, 0, 1) * (there > 0.35)
    ink = np.maximum(np.maximum(tone, edge * 0.85), rim * 0.95) * np.clip(there * 1.3, 0, 1)
    ink = np.where(glass, np.maximum(0.3 + 0.62 * np.clip((0.95 - light) / 0.53, 0, 1), np.maximum(edge, rim) * 0.5), ink)
    # White in full light still has a grain, or the middle of a thing would be a hole.
    ink = np.where((there > 0.9) & ~glass, np.maximum(ink, 0.035), ink)
    return nearest(ink), glass.reshape(rows, SY, cols, SX).mean((1, 3)) > 0.4


def spans(mask):
    """The cells of a mask as [row, first, end) triples."""
    out = []
    for y, row in enumerate(mask):
        edges = np.flatnonzero(np.diff(np.concatenate([[0], row.astype(int), [0]])))
        out += [[int(y), int(a), int(b)] for a, b in zip(edges[::2], edges[1::2])]
    return out


def box_of(*images):
    boxes = [i.getchannel('A').point(lambda v: 255 if v > 20 else 0).getbbox() for i in images]
    return min(b[0] for b in boxes), min(b[1] for b in boxes), max(b[2] for b in boxes), max(b[3] for b in boxes)


def lever(renders):
    images = [Image.open(p) for p in sorted(renders.glob('lever*.png'))]
    box, cols = box_of(*images), 84
    rows = round(cols * (box[3] - box[1]) / (box[2] - box[0]) * WIDE)
    frames, lamps = [], None
    for image in images:
        lines, glass = drawing(image, box, cols, rows)
        # The three lamps stand in the right third, one over another; the rest of the glass is the knob.
        right = round(cols * 0.63)
        knob = glass.copy()
        knob[:, right:] = False
        if lamps is None:
            lamps = [spans(np.where((np.arange(rows)[:, None] * 3 // rows == i) & (np.arange(cols)[None] >= right), glass, False)) for i in range(3)]
        frames.append({'art': '\n'.join(lines), 'knob': spans(knob)})
    return {'cols': cols, 'rows': rows, 'frames': frames, 'lamps': lamps}


def chain(renders):
    out, rows = [], 19
    for name in ('pc', 'pass', 'server', 'post', 'page'):
        image = Image.open(renders / f'{name}.png')
        box = box_of(image)
        cols = round(rows * (box[2] - box[0]) / (box[3] - box[1]) / WIDE)
        lines, glass = drawing(image, box, cols, rows)
        out.append({'cols': cols, 'rows': rows, 'art': '\n'.join(lines), 'lit': spans(glass)})
    return out


def coast():
    """For a cell of which only some of its 2 by 4 parts are land: the character that covers those. Bit 0 is the top left part."""
    out = []
    for bits in range(256):
        mask = np.array([[bits >> (y * 2 + x) & 1 for x in range(2)] for y in range(4)], dtype=float)
        ink = np.array([[mask[min(3, y * 4 // SY), x * 2 // SX] for x in range(SX)] for y in range(SY)])
        out.append(nearest(ink * 0.62)[0] or ' ')
    return ''.join(out)


if __name__ == '__main__':
    args = argparse.ArgumentParser()
    args.add_argument('renders', type=Path)
    args.add_argument('--blender')
    args = args.parse_args()
    if args.blender:
        for what in ('lever', 'chain'):
            subprocess.run([args.blender, '-b', '--factory-startup', '-P', str(here / 'objects.py'), '--', str(args.renders), what], check=True, stdout=subprocess.DEVNULL)
    data = {
        'signs': SIGNS, 'across': SX, 'down': SY, 'dark': ''.join(f'{round(v * 15):x}' for v in GLYPHS.ravel()),
        'coast': coast(), 'lever': lever(args.renders), 'chain': chain(args.renders),
    }
    target = app / 'Tab/signs.json'
    target.parent.mkdir(exist_ok=True)
    target.write_text(json.dumps(data, separators=(',', ':')) + '\n', encoding='utf-8', newline='\n')
    print(target, round(target.stat().st_size / 1024), 'KB;', data['lever']['cols'], 'x', data['lever']['rows'], len(data['lever']['frames']), 'frames;', [(c['cols'], c['rows']) for c in data['chain']])
