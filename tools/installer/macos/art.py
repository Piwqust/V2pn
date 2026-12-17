"""Draws the Mac disk image's pictures: the background of its window and the icon of the mounted disk.

Usage (on Windows; needs Blender 5, Edge, Pillow, NumPy and SciPy; a minute, no windows):
  py -3.12 tools/installer/macos/art.py [disk.png]

Writes next to itself:
  background.png, background@2x.png   the window's picture, 1 and 2 pixels a point (dmgbuild joins them)
  disk.icns                           the disk's icon on the desktop and in the sidebar

The scene is a device being switched on: a dark machined plate with two wells. The tube around V2pn is out, arrows light
up one after another in the channel, and the tube around Applications burns; its light runs over the rings turned in the
metal. This script works out the plate, scene.py renders it in Blender from straight above, develop() makes a picture of
the light, Edge sets the words.

Finder draws the two icons and their names over the picture; where they stand is in layout.json, which settings.py gives
to Finder and this script draws around. Finder writes the names black on a light system and white on a dark one whatever
the picture is, so each stands on a chip of a middle tone that both can be read on. A Finder told to show the path bar
everywhere takes 28 points off the bottom of this window too: nothing that matters is drawn there.
"""
import json
import os
import subprocess
import sys
import tempfile

import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, '..', '..', '..'))
LAYOUT = json.load(open(os.path.join(HERE, 'layout.json'), encoding='utf-8'))
EDGE = [r'C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe', r'C:\Program Files\Microsoft\Edge\Application\msedge.exe']
BLENDER = [os.environ.get('BLENDER', ''), r'C:\Program Files (x86)\Steam\steamapps\common\Blender\blender.exe']

FORK = 'M0,0 L32,0 L32,40 L72,0 L104,0 L104,32 L85.255,32 L64,53.255 L64,112 L32,112 L32,72 L0,40 Z'
SIGNAL, SAFE = '#FF3D1F', '#3DD68C'
# Under the names: 4 : 1 or better against white and against black. V2pn's is out, as its tube is.
CHIP_OUT, CHIP_LIT = '#85807d', '#E23A1C'

W, H = LAYOUT['width'], LAYOUT['height'] + LAYOUT['bleed']
APP, FOLDER = LAYOUT['app'], LAYOUT['folder']
# The wells hold the icon and its name under it: half sizes, corner, and how much lower than the icon the middle is.
WELL = LAYOUT['well']
SCREEN = LAYOUT['screen']
# Vertices a point, and points of plate beyond the picture's edge.
FINE, MARGIN = 3, 30


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def plate(out):
    """The plate: height, colour, roughness of every vertex, worked out from the distance to what is cut into it."""
    x, y = (np.linspace(-MARGIN, n + MARGIN, (n + 2 * MARGIN) * FINE + 1) for n in (W, H))
    xx, yy = np.meshgrid(x, y)

    def box(cx, cy, half_x, half_y, corner):
        qx, qy = np.abs(xx - cx) - half_x + corner, np.abs(yy - cy) - half_y + corner
        return np.hypot(np.maximum(qx, 0), np.maximum(qy, 0)) + np.minimum(np.maximum(qx, qy), 0) - corner

    def join(a, b, k):
        h = np.clip(.5 + .5 * (b - a) / k, 0, 1)
        return b * (1 - h) + a * h - k * h * (1 - h)

    half_x, half_y, corner, lower = WELL
    wells = [box(at[0], at[1] + lower, half_x, half_y, corner) for at in (APP, FOLDER)]
    channel = box((APP[0] + FOLDER[0]) / 2, APP[1], (FOLDER[0] - APP[0]) / 2, 25, 8)
    hole = join(join(wells[0], channel, 16), wells[1], 16)
    screen = box(*SCREEN)

    z = np.zeros_like(xx)
    # A raised lip around the hole, with a step of its own.
    z += 3.0 * smooth(13.0, 10.6, hole)
    z -= 1.1 * np.exp(-((hole - 7.6) / .55) ** 2)
    # Rings turned in the metal around it: a few at V2pn, and far out from Applications, as if it sent them.
    away = np.maximum(hole - 13, 0)
    reach = 13 + 47 * smooth(APP[0] + 150, FOLDER[0] - 40, xx)
    z += 1.0 * np.cos(away * 2 * np.pi / 8.0) * smooth(0, 5, away) * np.exp(-(away / reach) ** 1.5) * smooth(1, 9, screen)
    # The hole itself: a chamfer, then the wall.
    z -= 1.6 * smooth(3.2, .6, hole) + 15.5 * smooth(.9, -1.6, hole)
    # The little screen of the hint.
    z += 1.0 * smooth(4.2, 2.6, screen) * smooth(13, 20, hole)
    z -= 5.2 * smooth(1.0, -1.2, screen)

    inside, glass = smooth(0, -1.5, hole), smooth(0, -1.2, screen)
    tone = np.empty((*xx.shape, 3))
    tone[:] = (.046, .046, .052)
    tone += (np.array([.0075, .0075, .0090]) - tone) * np.maximum(inside, glass)[..., None]
    rough = .40 + .06 * inside - .12 * glass - .14 * smooth(13, 10, hole) * smooth(-.2, .6, hole)
    metal = 1 - np.maximum(inside, glass)
    np.savez(out, size=(W, H), app=APP, folder=FOLDER, well=WELL, x=x, y=y,
             **{k: v.astype(np.float32) for k, v in (('z', z), ('tone', tone), ('rough', rough), ('metal', metal))})


def develop(light):
    """From the light of the scene, which has no upper end, to a picture: it blooms, then goes through a film curve."""
    def blur(sigma):
        return gaussian_filter(light, (sigma * 2, sigma * 2, 0), mode='nearest', truncate=3)

    light = light + blur(2.2) * .20 + blur(8) * .13 + blur(26) * .10 + blur(80) * .07
    x = light * 1.0
    # Light too strong for its colour whitens, as on film.
    over = np.maximum(x.max(-1, keepdims=True) - 1.1, 0)
    x = x + over * [0, .070, .045]
    x = np.clip((x * (2.51 * x + .03)) / (x * (2.43 * x + .59) + .14), 0, 1) ** (1 / 2.2)
    # Noise of a level or so: without it the dark metal shows bands.
    r = np.random.default_rng(7)
    x = x * 255 + (r.random(x.shape[:2]) + r.random(x.shape[:2]) - 1)[..., None] * 1.5
    return Image.fromarray(np.clip(x + .5, 0, 255).astype(np.uint8))


def words(behind):
    """The page laid over the scene: the heading, the chips under the names, the way past the first launch."""
    chip_y = APP[1] + LAYOUT['icon'] / 2 + LAYOUT['label_drop']
    fonts = os.path.join(ROOT, 'site', 'static', 'assets', 'fonts').replace('\\', '/')
    faces = ''.join(f"@font-face{{font-family:'{family}';font-weight:100 900;src:url('file:///{fonts}/{name}-{part}.woff2');unicode-range:{span}}}"
                    for family, name in (('Inter Tight', 'inter-tight'), ('Inter', 'inter'))
                    for part, span in (('latin', 'U+0000-024F,U+2000-2BFF'), ('cyrillic', 'U+0400-04FF')))
    chips = ''.join(f'<rect x="{x - half}" y="{chip_y - 11}" width="{2 * half}" height="22" rx="11" fill="{colour}"/>'
                    f'<rect x="{x - half + .5}" y="{chip_y - 10.5}" width="{2 * half - 1}" height="21" rx="10.5" fill="none" stroke="#fff" stroke-opacity=".2"/>'
                    for x, half, colour in ((APP[0], 32, CHIP_OUT), (FOLDER[0], 52, CHIP_LIT)))
    way = lambda *steps: '<i>›</i>'.join([*steps[:-1], f'<b>{steps[-1]}</b>'])
    cx, cy, half_x, half_y, _ = SCREEN
    return W, H, f'''<!doctype html><meta charset="utf-8"><style>{faces}
*{{margin:0;box-sizing:border-box}}
html,body{{width:{W}px;height:{H}px;overflow:hidden;background:#000}}
img,svg{{position:absolute;left:0;top:0;width:{W}px;height:{H}px}}
header{{position:absolute;left:0;right:0;top:21px;text-align:center;text-shadow:0 1px 10px rgba(0,0,0,.6)}}
h1{{font:650 27px/32px 'Inter Tight';letter-spacing:-.5px;color:#fff}}
h2{{font:500 14px/20px Inter;color:#a9a6ab;margin-top:1px}}
div.first{{position:absolute;left:{cx - half_x}px;top:{cy - half_y}px;width:{2 * half_x}px;height:{2 * half_y}px;padding:0 22px;display:grid;
  grid-template-columns:auto auto;justify-content:center;align-content:center;column-gap:16px;row-gap:4px;font:450 11.5px/17px Inter;color:#d9d6d8;white-space:nowrap}}
em{{font-style:normal;color:#8d8a90}}
i{{font-style:normal;color:#6d6a70;margin:0 6px}}
b{{font-weight:650;color:#ff8a5e;text-shadow:0 0 12px rgba(255,90,40,.55)}}
</style><img src="{behind}"><svg viewBox="0 0 {W} {H}">{chips}</svg>
<header><h1>Drag V2pn to Applications</h1><h2>Перетащите V2pn в «Программы»</h2></header>
<div class="first"><em>First launch</em><div>{way('System Settings', 'Privacy &amp; Security', 'Open Anyway')}</div>
<em>Первый запуск</em><div>{way('Системные настройки', 'Конфиденциальность и безопасность', 'Всё равно открыть')}</div></div>'''


def disk():
    """A small drive standing on its edge in Apple's icon grid: graphite, the fork in Signal, the light of a connection."""
    s = 1024
    return s, s, f'''<!doctype html><meta charset="utf-8"><style>*{{margin:0}}html,body{{width:{s}px;height:{s}px;background:transparent;overflow:hidden}}</style>
<svg width="{s}" height="{s}" viewBox="0 0 {s} {s}"><defs>
<linearGradient id="b" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#44454f"/><stop offset=".5" stop-color="#2b2c34"/><stop offset="1" stop-color="#1b1b21"/></linearGradient>
<linearGradient id="r" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#fff" stop-opacity=".42"/><stop offset=".12" stop-color="#fff" stop-opacity=".1"/><stop offset="1" stop-color="#fff" stop-opacity=".05"/></linearGradient>
<linearGradient id="f" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#131317"/><stop offset="1" stop-color="#0d0d10"/></linearGradient>
<linearGradient id="y" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#FF5A3C"/><stop offset="1" stop-color="{SIGNAL}"/></linearGradient>
<radialGradient id="g" cx=".5" cy=".42" r=".55"><stop offset="0" stop-color="{SIGNAL}" stop-opacity=".34"/><stop offset="1" stop-color="{SIGNAL}" stop-opacity="0"/></radialGradient>
<filter id="s" x="-20%" y="-20%" width="140%" height="150%"><feGaussianBlur stdDeviation="16"/></filter>
<filter id="l" x="-400%" y="-400%" width="900%" height="900%"><feGaussianBlur stdDeviation="13"/></filter></defs>
<rect x="172" y="112" width="680" height="824" rx="150" fill="#000" opacity=".36" filter="url(#s)" transform="translate(0,16)"/>
<rect x="172" y="100" width="680" height="824" rx="150" fill="url(#b)"/>
<rect x="175" y="103" width="674" height="818" rx="147" fill="none" stroke="url(#r)" stroke-width="6"/>
<rect x="222" y="150" width="580" height="580" rx="106" fill="url(#f)"/><rect x="222" y="150" width="580" height="580" rx="106" fill="url(#g)"/>
<rect x="223.5" y="151.5" width="577" height="577" rx="104.5" fill="none" stroke="#000" stroke-opacity=".55" stroke-width="3"/>
<g transform="translate({512 - 104 * 2.95 / 2},{440 - 112 * 2.95 / 2}) scale(2.95)"><path d="{FORK}" fill="url(#y)"/></g>
<rect x="286" y="806" width="250" height="26" rx="13" fill="#0f0f12"/><rect x="286" y="806" width="250" height="26" rx="13" fill="none" stroke="#fff" stroke-opacity=".07" stroke-width="2"/>
<circle cx="722" cy="819" r="26" fill="{SAFE}" opacity=".75" filter="url(#l)"/><circle cx="722" cy="819" r="17" fill="{SAFE}"/><circle cx="717" cy="813" r="6" fill="#fff" opacity=".7"/>
</svg>'''


def shoot(page, out, scale, transparent=False):
    w, h, html = page
    edge = next((e for e in EDGE if os.path.exists(e)), None) or sys.exit('Microsoft Edge not found')
    with tempfile.TemporaryDirectory(ignore_cleanup_errors=True) as tmp:
        source = os.path.join(tmp, 'page.html')
        with open(source, 'w', encoding='utf-8') as f:
            f.write(html)
        args = [edge, '--headless=new', '--disable-gpu', '--hide-scrollbars', '--no-first-run', f'--user-data-dir={tmp}\\profile',
                f'--force-device-scale-factor={scale}', f'--window-size={w},{h}', '--allow-file-access-from-files',
                '--virtual-time-budget=4000', f'--screenshot={out}']
        if transparent:
            args.append('--default-background-color=00000000')
        subprocess.run([*args, 'file:///' + source.replace('\\', '/')], check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=90)


def render(folder):
    blender = next((b for b in BLENDER if os.path.exists(b)), None) or sys.exit('Blender not found: set BLENDER to its program')
    cut, light, picture = (os.path.join(folder, n) for n in ('plate.npz', 'light.npy', 'scene.png'))
    plate(cut)
    done = subprocess.run([blender, '-b', '--factory-startup', '--python-exit-code', '1', '-P', os.path.join(HERE, 'scene.py'), '--', cut, light],
                          capture_output=True, text=True, encoding='utf-8', errors='replace', creationflags=getattr(subprocess, 'CREATE_NO_WINDOW', 0))
    if done.returncode or not os.path.exists(light):
        sys.exit(done.stdout[-2000:] + done.stderr[-2000:])
    develop(np.load(light).astype(np.float64)).save(picture)
    return picture


def main():
    big = os.path.join(HERE, 'background@2x.png')
    with tempfile.TemporaryDirectory(ignore_cleanup_errors=True) as tmp:
        shoot(words('file:///' + render(tmp).replace('\\', '/')), big, 2)
        picture = Image.open(big).convert('RGB').crop((0, 0, W * 2, H * 2))
        picture.save(big, optimize=True, dpi=(144, 144))
        picture.resize((W, H), Image.Resampling.LANCZOS).save(os.path.join(HERE, 'background.png'), optimize=True, dpi=(72, 72))
        raw = os.path.join(tmp, 'disk.png')
        shoot(disk(), raw, 1, transparent=True)
        icon = Image.open(raw).convert('RGBA')
        icon.save(os.path.join(HERE, 'disk.icns'), format='ICNS', sizes=[(n, n) for n in (16, 32, 64, 128, 256, 512, 1024)])
        if len(sys.argv) > 1:
            icon.save(sys.argv[1])
    for name in ('background.png', 'background@2x.png', 'disk.icns'):
        print(name, os.path.getsize(os.path.join(HERE, name)) // 1024, 'KB')


if __name__ == '__main__':
    main()
