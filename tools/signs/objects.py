"""The things V2pn draws with characters in a provider's tab, as small renders: the switch in every position of its handle
("lever") and the five stations of the check ("chain"). White plastic, chrome and glass; the glass is what lights up.

    blender -b --factory-startup -P tools/signs/objects.py -- OUT lever|chain

tools/signs/signs.py runs it and makes characters of the pictures."""
import math
import os
import sys
import bpy
from mathutils import Vector

argv = sys.argv[sys.argv.index('--') + 1:]
OUT, WHAT = argv[0], argv[1]
os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene


def mat(name, color, rough=0.5, metal=0.0, glow=0.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    b.inputs['Base Color'].default_value = (*color, 1)
    b.inputs['Roughness'].default_value = rough
    b.inputs['Metallic'].default_value = metal
    if glow:
        (b.inputs.get('Emission Color') or b.inputs['Emission']).default_value = (*color, 1)
        b.inputs['Emission Strength'].default_value = glow
    return m


WHITE = mat('white', (0.8, 0.8, 0.79), 0.45)
CHROME = mat('chrome', (0.62, 0.63, 0.65), 0.18, 1.0)
DARK = mat('dark', (0.015, 0.015, 0.015), 0.35)
SLOT = mat('slot', (0.2, 0.2, 0.2), 0.5)
RUBBER = mat('rubber', (0.12, 0.12, 0.13), 0.5)
GLASS = mat('glass', (1.0, 0.19, 0.02), 0.25, 0, 0.12)
LAMPS = [mat(f'lamp{i}', (1.0, 0.19, 0.02), 0.25, 0, 0.12) for i in range(3)]


def done(o, m, bevel=0.0, seg=4, smooth=True):
    o.data.materials.clear()
    o.data.materials.append(m)
    if bevel:
        b = o.modifiers.new('b', 'BEVEL')
        b.width, b.segments = bevel, seg
    if smooth and o.type == 'MESH':
        for p in o.data.polygons:
            p.use_smooth = True
        if not bevel:
            return o
        o.modifiers.new('n', 'WEIGHTED_NORMAL')
    return o


def box(x, y, z, sx, sy, sz, m, bevel=0.05):
    bpy.ops.mesh.primitive_cube_add(size=1, location=(x, y, z))
    o = bpy.context.object
    o.scale = (sx, sy, sz)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return done(o, m, bevel)


def cyl(x, y, z, r, d, m, axis='Y', bevel=0.02, verts=64):
    bpy.ops.mesh.primitive_cylinder_add(radius=r, depth=d, location=(x, y, z), vertices=verts)
    o = bpy.context.object
    o.rotation_euler = {'Y': (math.pi / 2, 0, 0), 'X': (0, math.pi / 2, 0), 'Z': (0, 0, 0)}[axis]
    return done(o, m, bevel)


def ball(x, y, z, r, m):
    bpy.ops.mesh.primitive_uv_sphere_add(radius=r, location=(x, y, z), segments=64, ring_count=32)
    return done(bpy.context.object, m)


def ring(x, y, z, R, r, m, axis='Y'):
    bpy.ops.mesh.primitive_torus_add(major_radius=R, minor_radius=r, location=(x, y, z), major_segments=96, minor_segments=20)
    o = bpy.context.object
    o.rotation_euler = (math.pi / 2, 0, 0) if axis == 'Y' else (0, 0, 0)
    return done(o, m)


def tube(points, r, m):
    c = bpy.data.curves.new('tube', 'CURVE')
    c.dimensions, c.bevel_depth, c.bevel_resolution, c.resolution_u = '3D', r, 8, 24
    s = c.splines.new('BEZIER')
    s.bezier_points.add(len(points) - 1)
    for p, at in zip(s.bezier_points, points):
        p.co = at
        p.handle_left_type = p.handle_right_type = 'AUTO'
    o = bpy.data.objects.new('tube', c)
    scene.collection.objects.link(o)
    c.materials.append(m)
    return o


def screw(x, y, z, r=0.055):
    cyl(x, y, z, r, 0.05, CHROME, bevel=0.012)
    box(x, y - 0.025, z, r * 1.5, 0.02, r * 0.28, DARK, 0)


def light(x, y, z, power, size, to=(0, 0, 0)):
    d = bpy.data.lights.new('l', 'AREA')
    d.energy, d.size = power, size
    o = bpy.data.objects.new('l', d)
    o.location = (x, y, z)
    o.rotation_euler = (Vector(to) - Vector((x, y, z))).to_track_quat('-Z', 'Y').to_euler()
    scene.collection.objects.link(o)


def camera(at, to, wide, w, h):
    c = bpy.data.cameras.new('c')
    c.type, c.ortho_scale = 'ORTHO', wide
    o = bpy.data.objects.new('c', c)
    o.location = at
    o.rotation_euler = (Vector(to) - Vector(at)).to_track_quat('-Z', 'Y').to_euler()
    scene.collection.objects.link(o)
    scene.camera = o
    scene.render.resolution_x, scene.render.resolution_y, scene.render.resolution_percentage = w, h, 100


world = bpy.data.worlds.new('w')
scene.world = world
world.use_nodes = True
bg = next(n for n in world.node_tree.nodes if n.type == 'BACKGROUND')
bg.inputs[0].default_value, bg.inputs[1].default_value = (0.75, 0.75, 0.74, 1), 0.34
scene.render.engine = 'CYCLES'
scene.cycles.samples = 48
scene.cycles.use_denoising = True
scene.render.film_transparent = True
scene.view_settings.view_transform = 'Standard'
scene.render.image_settings.file_format = 'PNG'
scene.render.image_settings.color_mode = 'RGBA'
try:
    prefs = bpy.context.preferences.addons['cycles'].preferences
    for kind in ('OPTIX', 'CUDA', 'HIP'):
        try:
            prefs.compute_device_type = kind
            prefs.get_devices()
            for d in prefs.devices:
                d.use = d.type == kind
            if any(d.use for d in prefs.devices):
                scene.cycles.device = 'GPU'
                print('GPU', kind)
                break
        except TypeError:
            pass
except Exception as ex:
    print('CPU', ex)


def shoot(name):
    scene.render.filepath = os.path.join(OUT, name + '.png')
    bpy.ops.render.render(write_still=True)


if WHAT == 'lever':
    n = 25
    # A box of white plastic: a slot with the handle on the left, a traffic light of three on the right.
    box(0, 0.25, 0, 4.1, 0.5, 4.5, WHITE, 0.26)
    box(-0.62, 0.0, 0, 2.2, 0.08, 3.9, WHITE, 0.18)
    for sx in (-1.5, 0.26):
        for sz in (-1, 1):
            screw(sx, -0.05, sz * 1.72, 0.085)
    box(-0.62, -0.035, 0, 0.62, 0.08, 3.1, SLOT, 0.04)
    for sx in (-0.97, -0.27):
        box(sx, -0.07, 0, 0.07, 0.1, 3.16, CHROME, 0.03)
    # 1 and 0 as on every switch in a corridor.
    box(-1.32, -0.05, 1.05, 0.07, 0.04, 0.36, DARK, 0)
    ring(-1.32, -0.05, -1.05, 0.15, 0.035, DARK)
    for i, z in enumerate((1.35, 0.0, -1.35)):
        box(1.22, -0.06, z, 1.12, 0.14, 1.2, WHITE, 0.16)
        cyl(1.22, -0.12, z, 0.47, 0.14, WHITE, bevel=0.03)
        ring(1.22, -0.2, z, 0.45, 0.05, CHROME)
        bpy.ops.mesh.primitive_uv_sphere_add(radius=0.41, location=(1.22, -0.14, z), segments=48, ring_count=24)
        bpy.context.object.scale = (1, 0.35, 1)
        done(bpy.context.object, LAMPS[i])
    # The handle turns round an axle in the middle of the slot.
    pivot = bpy.data.objects.new('pivot', None)
    pivot.location = (-0.62, 0.1, 0)
    scene.collection.objects.link(pivot)
    before = set(bpy.data.objects)
    L = 1.42
    cyl(-0.62, 0.1 - L / 2, 0, 0.13, L, CHROME, 'Y', 0.02)
    cyl(-0.62, 0.1 - L * 0.55, 0, 0.19, 0.12, CHROME, 'Y', 0.03)
    cyl(-0.62, 0.1 - L + 0.14, 0, 0.24, 0.12, CHROME, 'Y', 0.03)
    ball(-0.62, 0.1 - L - 0.22, 0, 0.5, GLASS)
    cyl(-0.62, 0.1, 0, 0.3, 0.6, CHROME, 'X', 0.05)
    for o in [o for o in bpy.data.objects if o not in before]:
        o.parent = pivot
        o.matrix_parent_inverse = pivot.matrix_world.inverted() if pivot.matrix_world else o.matrix_parent_inverse
        o.location = Vector(o.location) - Vector((-0.62, 0.1, 0))
        o.matrix_parent_inverse.identity()
    # A wire leaves it at the foot.
    cyl(0.9, 0.25, -2.36, 0.16, 0.2, CHROME, 'Z', 0.03)
    light(-5, -5, 6, 560, 2)
    light(6, -4, -3, 50, 3)
    light(0, 4, 6, 200, 3)
    camera((-3.2, -12, 1.8), (-0.02, 0, 0.0), 4.95, 1100, 1180)
    for i in range(n):
        k = -1 + 2 * i / (n - 1)
        pivot.rotation_euler = (-k * math.radians(66), 0, 0)
        shoot(f'lever{i:02}')

if WHAT == 'chain':
    # A computer, a pass, a server, a signpost, a page.
    part = lambda i: i * 8.0
    x = part(0)
    box(x, 0, 0.35, 3.0, 0.22, 1.9, WHITE, 0.1); box(x, -0.1, 0.4, 2.72, 0.06, 1.6, SLOT, 0.04); box(x, -0.13, 0.4, 2.56, 0.04, 1.44, GLASS, 0.03)
    box(x, 0.05, -0.85, 0.5, 0.12, 0.6, CHROME, 0.04); box(x, -0.05, -1.18, 1.4, 0.7, 0.09, CHROME, 0.04)
    x = part(1)
    box(x, 0, 0, 2.1, 0.22, 2.7, WHITE, 0.16); box(x, -0.1, 1.08, 0.6, 0.14, 0.14, DARK, 0.06)
    cyl(x - 0.45, -0.13, 0.42, 0.4, 0.1, SLOT, bevel=0.03); ball(x - 0.45, -0.2, 0.54, 0.15, GLASS); cyl(x - 0.45, -0.19, 0.24, 0.24, 0.08, GLASS, bevel=0.03)
    box(x + 0.45, -0.13, 0.58, 0.72, 0.05, 0.12, DARK, 0.02); box(x + 0.36, -0.13, 0.3, 0.54, 0.05, 0.12, DARK, 0.02)
    for k in range(3):
        box(x - (0.0 if k < 2 else 0.25), -0.13, -0.25 - k * 0.33, 1.6 - (0 if k < 2 else 0.5), 0.05, 0.15, GLASS, 0.03)
    x = part(2)
    for k in range(3):
        z = 0.86 - k * 0.86
        box(x, 0, z, 3.0, 0.9, 0.78, WHITE, 0.1); box(x, -0.45, z, 2.8, 0.05, 0.6, WHITE, 0.05)
        for j in range(3):
            cyl(x - 1.12 + j * 0.32, -0.5, z, 0.11, 0.08, GLASS, bevel=0.02)
        for j in range(7):
            box(x + 0.16 + j * 0.16, -0.48, z, 0.07, 0.04, 0.36, DARK, 0.01)
    x = part(3)
    cyl(x, 0, -0.1, 0.11, 2.9, CHROME, 'Z', 0.02); cyl(x, 0, -1.5, 0.55, 0.12, CHROME, 'Z', 0.04); ball(x, 0, 1.42, 0.17, CHROME)
    for z, d in ((0.85, 1), (-0.05, -1)):
        bpy.ops.mesh.primitive_cylinder_add(vertices=4, radius=0.42, depth=0.2, location=(x + d * 1.1, -0.14, z))
        bpy.context.object.rotation_euler = (math.pi / 2, 0, 0)
        done(bpy.context.object, WHITE, 0.03, smooth=False)
        box(x, -0.14, z, 2.2, 0.2, 0.62, WHITE, 0.05); box(x - d * 0.1, -0.26, z, 1.5, 0.05, 0.2, GLASS, 0.04)
    x = part(4)
    box(x, 0, 0, 3.0, 0.2, 2.3, WHITE, 0.13); box(x, -0.11, 0.86, 2.8, 0.04, 0.36, DARK, 0.04)
    for j in range(3):
        cyl(x - 1.2 + j * 0.26, -0.15, 0.86, 0.08, 0.05, CHROME, bevel=0.01)
    box(x - 0.72, -0.12, 0.0, 1.2, 0.05, 0.98, GLASS, 0.04)
    for k in range(3):
        box(x + 0.66, -0.12, 0.34 - k * 0.32, 1.16, 0.05, 0.14, DARK, 0.03)
    box(x, -0.12, -0.8, 2.6, 0.05, 0.16, GLASS, 0.03)
    light(16 - 8, -9, 8, 3900, 10)
    light(16, 6, 6, 900, 10)
    for i, name in enumerate(('pc', 'pass', 'server', 'post', 'page')):
        camera((part(i) - 2.0, -12, 1.6), (part(i), 0, -0.05), 3.7, 900, 900)
        shoot(name)
