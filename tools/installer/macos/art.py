"""Draws the Mac disk image's pictures: the background of its window and the icon of the mounted disk.

Usage (on Windows, with Edge and Pillow):  py -3.12 tools/installer/macos/art.py

Writes next to itself:
  background.png, background@2x.png   the window's picture, 1 and 2 pixels a point (make_dmg.sh joins them)
  disk.icns                           the disk's icon on the desktop and in the sidebar

The window is a scene from V2pn itself: the app's own map (Assets/Map/world.json) at night, unprotected red on the side
of the app, safe green on the side of the Applications folder, and a route between them. Finder draws the two icons and
their names over the picture; where they stand is in layout.json, which settings.py gives to Finder and this script
draws around. Finder writes the names black on a light system and white on a dark one whatever the picture is, so each
stands on a chip of a middle tone that both can be read on. A Finder told to show the path bar everywhere takes 28 points
off the bottom of this window too: nothing that matters is drawn there.
"""
import json
import math
import os
import re
import subprocess
import sys
import tempfile

from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, '..', '..', '..'))
DESKTOP = os.path.join(ROOT, 'v2rayN', 'v2rayN.Desktop')
LAYOUT = json.load(open(os.path.join(HERE, 'layout.json'), encoding='utf-8'))
EDGE = [r'C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe', r'C:\Program Files\Microsoft\Edge\Application\msedge.exe']

FORK = 'M0,0 L32,0 L32,40 L72,0 L104,0 L104,32 L85.255,32 L64,53.255 L64,112 L32,112 L32,72 L0,40 Z'
SIGNAL, SAFE = '#FF3D1F', '#3DD68C'
# Chips under the names: 3.5 : 1 or better against white and against black.
CHIP_APP, CHIP_FOLDER = '#F03A1E', '#1F9A60'

# The part of the world shown, in world.json's 2400 x 1560 plane, and points closer than STEP to the last are dropped.
MAP_X, MAP_Y, MAP_W = 985, 430, 640
STEP = 0.9
DOTS = ['DE', 'NL', 'FI', 'PL', 'SE', 'FR', 'GB', 'LV', 'AT', 'TR', 'IT', 'ES', 'EE', 'CH', 'NO', 'CZ', 'RO', 'BG', 'IE', 'PT', 'GR', 'KZ', 'GE', 'AM', 'UA']


def land(width, height):
    world = json.load(open(os.path.join(DESKTOP, 'Assets', 'Map', 'world.json'), encoding='utf-8'))
    k = width / MAP_W
    map_h = height / k
    paths, dots = [], []
    for code, c in sorted(world['countries'].items()):
        x0, y0, x1, y1 = c['b']
        if x1 < MAP_X or y1 < MAP_Y or x0 > MAP_X + MAP_W or y0 > MAP_Y + map_h:
            continue
        for part in re.findall(r'M[^M]*', c['d']):
            points = [(float(x), float(y)) for x, y in re.findall(r'(-?[\d.]+),(-?[\d.]+)', part)]
            kept = [points[0]]
            for p in points[1:]:
                if math.dist(p, kept[-1]) >= STEP:
                    kept.append(p)
            if len(kept) > 2:
                paths.append('M' + 'L'.join(f'{(x - MAP_X) * k:.1f},{(y - MAP_Y) * k:.1f}' for x, y in kept) + 'Z')
        if code in DOTS:
            dots.append(((c['x'] - MAP_X) * k, (c['y'] - MAP_Y) * k))
    return ''.join(paths), dots


def mix(a, b, t):
    a, b = (tuple(int(c[i:i + 2], 16) for i in (1, 3, 5)) for c in (a, b))
    return '#' + ''.join(f'{round(x + (y - x) * t):02x}' for x, y in zip(a, b))


def background():
    w, h = LAYOUT['width'], LAYOUT['height'] + LAYOUT['bleed']
    ax, ay = LAYOUT['app']
    fx, fy = LAYOUT['folder']
    size = LAYOUT['icon']
    paths, dots = land(w, h)
    chip_y = ay + size / 2 + LAYOUT['label_drop']

    # The route: from beside the app's icon over the map into the drop zone.
    x0, x1 = ax + size / 2 + 20, fx - size / 2 - 34
    y = ay - 6
    rise = 38
    p = lambda t: ((1 - t) ** 2 * x0 + 2 * (1 - t) * t * (x0 + x1) / 2 + t * t * x1,
                   (1 - t) ** 2 * y + 2 * (1 - t) * t * (y - 2 * rise) + t * t * y)
    route = f'M{x0},{y} Q{(x0 + x1) / 2},{y - 2 * rise} {x1},{y}'
    end, before = p(1), p(0.93)
    angle = math.degrees(math.atan2(end[1] - before[1], end[0] - before[0]))
    beads = ''.join(
        f'<circle cx="{p(t)[0]:.1f}" cy="{p(t)[1]:.1f}" r="{r}" fill="#fff" opacity="{o}"/>'
        for t, r, o in ((0.40, 1.6, .35), (0.46, 2.1, .6), (0.53, 2.9, 1)))
    bx, by = p(0.53)

    zone = size + 44

    def server(x, y):
        t = min(1, max(0, (x - 120) / (w - 240)))
        # Not under an icon, the route, the zone or the words.
        if (math.dist((x, y), (ax, ay)) < size * .7 or y > chip_y + 40 or y < 92
                or x > fx - zone / 2 - 14 or min(math.dist((x, y), p(i / 20)) for i in range(21)) < 15):
            return ''
        c = mix(SIGNAL, SAFE, t)
        return f'<circle cx="{x:.1f}" cy="{y:.1f}" r="4.2" fill="#0c0c0f"/><circle cx="{x:.1f}" cy="{y:.1f}" r="2.5" fill="{c}" opacity=".85"/>'

    card_w, (card_y, card_h) = w - 2 * 24, LAYOUT['card']
    fonts = os.path.join(DESKTOP, 'Assets', 'Fonts').replace('\\', '/')
    faces = ''.join(f"@font-face{{font-family:Inter;font-weight:{n};src:url('file:///{fonts}/Inter-{f}.ttf')}}"
                    for n, f in ((400, 'Regular'), (500, 'Medium'), (600, 'SemiBold')))

    def step(text, strong=False):
        return f'<b>{text}</b>' if strong else f'<span>{text}</span>'

    arrow = '<i>›</i>'
    return w, h, f'''<!doctype html><meta charset="utf-8"><style>{faces}
*{{margin:0;box-sizing:border-box}}
html,body{{width:{w}px;height:{h}px;overflow:hidden;background:#0d0d10;font-family:Inter;-webkit-font-smoothing:antialiased}}
svg{{position:absolute;inset:0}}
.head{{position:absolute;top:22px;left:0;right:0;text-align:center;color:#f4f4f6}}
.head h1{{font-size:21px;font-weight:600;letter-spacing:-.35px;line-height:28px}}
.head p{{font-size:14px;font-weight:500;color:#a4a6b0;line-height:20px;margin-top:2px}}
.card{{position:absolute;left:24px;top:{card_y}px;width:{card_w}px;height:{card_h}px;border-radius:16px;
  background:linear-gradient(180deg,rgba(45,45,54,.90),rgba(30,30,37,.92));border:1px solid rgba(255,255,255,.085);
  box-shadow:0 10px 30px rgba(0,0,0,.38),inset 0 1px 0 rgba(255,255,255,.05);display:flex;align-items:center;padding:0 20px 0 18px;gap:16px}}
.card .sh{{flex:none;width:38px;height:38px;border-radius:11px;background:rgba(61,214,140,.13);display:grid;place-items:center}}
.card .sh svg{{position:static}}
.lines{{flex:1;display:grid;grid-template-columns:auto 1fr;column-gap:12px;row-gap:5px;font-size:11.5px;line-height:17px;color:#c9cad2;white-space:nowrap}}
.lines em{{font-style:normal;color:#8d8f9a}}
.lines i{{font-style:normal;color:#6d6f7a;margin:0 5px}}
.lines b{{font-weight:600;color:#fff}}
</style>
<svg width="{w}" height="{h}" viewBox="0 0 {w} {h}">
<defs>
 <linearGradient id="sea" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#111115"/><stop offset="1" stop-color="#0b0b0e"/></linearGradient>
 <linearGradient id="land" x1="0" y1="0" x2="1" y2="0"><stop offset="0" stop-color="#2b2328"/><stop offset=".42" stop-color="#26272f"/><stop offset="1" stop-color="#202a2b"/></linearGradient>
 <radialGradient id="red" gradientUnits="userSpaceOnUse" cx="{ax}" cy="{ay}" r="250"><stop offset="0" stop-color="{SIGNAL}" stop-opacity=".50"/><stop offset=".42" stop-color="{SIGNAL}" stop-opacity=".16"/><stop offset="1" stop-color="{SIGNAL}" stop-opacity="0"/></radialGradient>
 <radialGradient id="green" gradientUnits="userSpaceOnUse" cx="{fx}" cy="{fy}" r="260"><stop offset="0" stop-color="{SAFE}" stop-opacity=".40"/><stop offset=".42" stop-color="{SAFE}" stop-opacity=".14"/><stop offset="1" stop-color="{SAFE}" stop-opacity="0"/></radialGradient>
 <linearGradient id="way" gradientUnits="userSpaceOnUse" x1="{x0}" y1="0" x2="{x1}" y2="0"><stop offset="0" stop-color="{SIGNAL}" stop-opacity=".15"/><stop offset=".22" stop-color="#ff6a3c"/><stop offset=".62" stop-color="#d8c27a"/><stop offset="1" stop-color="{SAFE}"/></linearGradient>
 <linearGradient id="fade" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#0d0d10" stop-opacity=".82"/><stop offset=".21" stop-color="#0d0d10" stop-opacity=".1"/><stop offset=".66" stop-color="#0d0d10" stop-opacity="0"/><stop offset=".9" stop-color="#0d0d10" stop-opacity=".78"/><stop offset="1" stop-color="#0d0d10" stop-opacity=".9"/></linearGradient>
 <filter id="soft" x="-50%" y="-200%" width="200%" height="500%"><feGaussianBlur stdDeviation="6"/></filter>
 <filter id="glow" x="-300%" y="-300%" width="700%" height="700%"><feGaussianBlur stdDeviation="5"/></filter>
</defs>
<rect width="{w}" height="{h}" fill="url(#sea)"/>
<path d="{paths}" fill="url(#land)" stroke="#42444f" stroke-width=".7" stroke-linejoin="round"/>
<rect width="{w}" height="{h}" fill="url(#red)"/><rect width="{w}" height="{h}" fill="url(#green)"/>
<rect width="{w}" height="{h}" fill="url(#fade)"/>
{''.join(server(x, y) for x, y in dots)}
<rect x="{fx - zone / 2}" y="{fy - size / 2 - 18}" width="{zone}" height="{size + 18 + LAYOUT['label_drop'] + 26}" rx="26" fill="rgba(61,214,140,.085)" stroke="{SAFE}" stroke-opacity=".62" stroke-width="1.5" stroke-dasharray="7 6" stroke-linecap="round"/>
<path d="{route}" fill="none" stroke="url(#way)" stroke-width="9" opacity=".42" filter="url(#soft)"/>
<path d="{route}" fill="none" stroke="url(#way)" stroke-width="3" stroke-linecap="round"/>
<g transform="translate({end[0]:.1f},{end[1]:.1f}) rotate({angle:.1f})"><path d="M-10,-8.5 L1,0 L-10,8.5" fill="none" stroke="{SAFE}" stroke-width="3.2" stroke-linecap="round" stroke-linejoin="round"/></g>
<circle cx="{bx:.1f}" cy="{by:.1f}" r="7" fill="#fff" opacity=".55" filter="url(#glow)"/>{beads}
<rect x="{ax - 34}" y="{chip_y - 11}" width="68" height="22" rx="11" fill="{CHIP_APP}"/>
<rect x="{fx - 54}" y="{chip_y - 11}" width="108" height="22" rx="11" fill="{CHIP_FOLDER}"/>
</svg>
<div class="head"><h1>Drag V2pn to Applications</h1><p>Перетащите V2pn в «Программы»</p></div>
<div class="card"><div class="sh"><svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="{SAFE}" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M20 13c0 5-3.5 7.5-7.66 8.95a1 1 0 0 1-.67-.01C7.5 20.5 4 18 4 13V6a1 1 0 0 1 1-1c2 0 4.5-1.2 6.24-2.72a1.17 1.17 0 0 1 1.52 0C14.51 3.81 17 5 19 5a1 1 0 0 1 1 1z"/><path d="m9 12 2 2 4-4"/></svg></div>
<div class="lines"><em>First launch</em><div>{step('System Settings')}{arrow}{step('Privacy &amp; Security')}{arrow}{step('Open Anyway', True)}</div>
<em>Первый запуск</em><div>{step('Системные настройки')}{arrow}{step('Конфиденциальность и безопасность')}{arrow}{step('Всё равно открыть', True)}</div></div></div>'''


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


def main():
    big = os.path.join(HERE, 'background@2x.png')
    page = background()
    shoot(page, big, 2)
    picture = Image.open(big).convert('RGB').crop((0, 0, page[0] * 2, page[1] * 2))
    picture.save(big, optimize=True, dpi=(144, 144))
    picture.resize((page[0], page[1]), Image.LANCZOS).save(os.path.join(HERE, 'background.png'), optimize=True, dpi=(72, 72))
    with tempfile.TemporaryDirectory() as tmp:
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
