"""Renders the plate that art.py worked out, with its tubes and arrows, from straight above. Run by art.py:
  blender -b --factory-startup -P scene.py -- <plate.npz> <light.npy>
"""
import math
import os
import sys

import bpy
import numpy as np

source, out = sys.argv[sys.argv.index('--') + 1:][:2]
data = np.load(source)
W, H = (int(n) for n in data['size'])
# Points in one of Blender's units.
U = 100.0

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.engine = 'CYCLES'
cycles = bpy.context.preferences.addons['cycles'].preferences
for kind in ('OPTIX', 'CUDA', 'METAL', 'HIP'):
    try:
        cycles.compute_device_type = kind
    except TypeError:
        continue
    cycles.get_devices()
    if any(d.type == kind for d in cycles.devices):
        for d in cycles.devices:
            d.use = d.type == kind
        scene.cycles.device = 'GPU'
        break
scene.cycles.samples = int(os.environ.get('SAMPLES', 1024))
scene.cycles.use_denoising = True
scene.render.resolution_x, scene.render.resolution_y = W * 2, H * 2
# The light as it is: art.py makes the picture of it.
scene.render.image_settings.file_format = 'OPEN_EXR'
scene.render.image_settings.color_depth = '32'
scene.render.filepath = out + '.exr'


def place(x, y, z=0):
    return (x - W / 2) / U, (H / 2 - y) / U, z / U


def part(kind, tree):
    """By type: names are translated with Blender's language."""
    return next(n for n in tree.nodes if n.type == kind)


def plate():
    x, y = np.meshgrid(data['x'], data['y'])
    rows, columns = x.shape
    points = np.stack(place(x, y, data['z']), -1).astype(np.float32)
    n = np.arange(rows * columns, dtype=np.int32).reshape(rows, columns)
    faces = np.stack([n[1:, :-1], n[1:, 1:], n[:-1, 1:], n[:-1, :-1]], -1).reshape(-1, 4)
    mesh = bpy.data.meshes.new('plate')
    mesh.vertices.add(n.size)
    mesh.vertices.foreach_set('co', points.ravel())
    mesh.loops.add(faces.size)
    mesh.loops.foreach_set('vertex_index', faces.ravel())
    mesh.polygons.add(len(faces))
    mesh.polygons.foreach_set('loop_start', np.arange(0, faces.size, 4, dtype=np.int32))
    mesh.update(calc_edges=True)
    mesh.polygons.foreach_set('use_smooth', np.ones(len(faces), dtype=bool))
    tone = np.concatenate([data['tone'], np.ones((rows, columns, 1), np.float32)], -1)
    mesh.color_attributes.new('tone', 'FLOAT_COLOR', 'POINT').data.foreach_set('color', tone.ravel())
    for name in ('rough', 'metal'):
        mesh.attributes.new(name, 'FLOAT', 'POINT').data.foreach_set('value', data[name].ravel())

    material = bpy.data.materials.new('plate')
    material.use_nodes = True
    tree = material.node_tree
    skin = part('BSDF_PRINCIPLED', tree)
    for name, output, into in (('tone', 'Color', 'Base Color'), ('rough', 'Fac', 'Roughness'), ('metal', 'Fac', 'Metallic')):
        value = tree.nodes.new('ShaderNodeAttribute')
        value.attribute_name = name
        tree.links.new(value.outputs[output], skin.inputs[into])
    mesh.materials.append(material)
    scene.collection.objects.link(bpy.data.objects.new('plate', mesh))


def lit(power, hot=(1, .125, .030), rim=(1, .032, .006)):
    """A tube of light: hotter in the middle than at its edges."""
    material = bpy.data.materials.new('lit')
    material.use_nodes = True
    tree = material.node_tree
    tree.nodes.clear()
    end, glow, mix, facing = (tree.nodes.new('ShaderNode' + k) for k in ('OutputMaterial', 'Emission', 'ValToRGB', 'LayerWeight'))
    facing.inputs['Blend'].default_value = .5
    mix.color_ramp.elements[0].color, mix.color_ramp.elements[1].color = (*hot, 1), (*rim, 1)
    mix.color_ramp.elements[0].position, mix.color_ramp.elements[1].position = .08, .7
    tree.links.new(facing.outputs['Facing'], mix.inputs['Fac'])
    tree.links.new(mix.outputs['Color'], glow.inputs['Color'])
    glow.inputs['Strength'].default_value = power
    tree.links.new(glow.outputs[0], end.inputs['Surface'])
    return material


def dark_glass():
    material = bpy.data.materials.new('glass')
    material.use_nodes = True
    skin = part('BSDF_PRINCIPLED', material.node_tree)
    skin.inputs['Base Color'].default_value = (.055, .012, .008, 1)
    skin.inputs['Roughness'].default_value = .14
    skin.inputs['Coat Weight'].default_value = 1
    return material


def line(name, points, radius, material, closed):
    curve = bpy.data.curves.new(name, 'CURVE')
    curve.dimensions, curve.bevel_depth, curve.bevel_resolution, curve.use_fill_caps = '3D', radius / U, 8, True
    spline = curve.splines.new('POLY')
    spline.points.add(len(points) - 1)
    for p, at in zip(spline.points, points):
        p.co = (*place(*at), 1)
    spline.use_cyclic_u = closed
    curve.materials.append(material)
    scene.collection.objects.link(bpy.data.objects.new(name, curve))


def tube(at, inset, z, radius, material):
    """Around a well, along its wall."""
    half_x, half_y, corner, lower = (float(n) for n in data['well'])
    half_x, half_y, corner = half_x - inset, half_y - inset, corner - inset
    points = []
    for quarter, (sx, sy) in enumerate(((1, 1), (-1, 1), (-1, -1), (1, -1))):
        for k in range(25):
            a = (quarter + k / 24) * math.pi / 2
            points.append((at[0] + sx * (half_x - corner) + corner * math.cos(a), at[1] + lower + sy * (half_y - corner) + corner * math.sin(a), z))
    line('tube', points, radius, material, True)


def arrows():
    """Along the channel, each brighter than the one before."""
    n, pitch, middle, y = 7, 21.0, float(data['app'][0] + data['folder'][0]) / 2, float(data['app'][1])
    for i in range(n):
        x = middle + (i - (n - 1) / 2) * pitch
        t = i / (n - 1)
        line('arrow', [(x - 4.2, y - 9, -11), (x + 4.2, y, -11), (x - 4.2, y + 9, -11)], 2.0, lit(.09 + 4.2 * t ** 2), False)


def lamp(x, y, z, size, power, colour, aim, length=None):
    light = bpy.data.lights.new('lamp', 'AREA')
    light.energy, light.size, light.color = power, size, colour
    if length:
        light.shape, light.size_y = 'RECTANGLE', length
    there = bpy.data.objects.new('lamp', light)
    there.location = place(x, y, z)
    target = bpy.data.objects.new('aim', None)
    target.location = place(*aim)
    turn = there.constraints.new('TRACK_TO')
    turn.target, turn.track_axis, turn.up_axis = target, 'TRACK_NEGATIVE_Z', 'UP_Y'
    scene.collection.objects.link(target)
    scene.collection.objects.link(there)


def camera():
    lens = bpy.data.cameras.new('camera')
    lens.type, lens.ortho_scale = 'ORTHO', W / U
    scene.camera = bpy.data.objects.new('camera', lens)
    scene.camera.location = (0, 0, 20)
    scene.collection.objects.link(scene.camera)


plate()
tube(data['app'].astype(float), 4.2, -3.5, 2.3, dark_glass())
tube(data['folder'].astype(float), 4.2, -3.5, 2.3, lit(5.0))
arrows()
# A soft box above the upper left corner, and a little cold light from below.
lamp(60, -190, 520, 2.6, 190, (.86, .92, 1), (230, 150))
lamp(-200, 700, 420, 3, 34, (.55, .68, 1), (260, 300))
# The tube lies too low to reach the rings around it: this does it for the tube.
spill = bpy.data.lights.new('spill', 'POINT')
spill.energy, spill.color, spill.shadow_soft_size = 26, (1, .085, .018), .5
there = bpy.data.objects.new('spill', spill)
there.location = place(data['folder'][0], data['folder'][1] + data['well'][3], 85)
scene.collection.objects.link(there)
scene.world = bpy.data.worlds.new('sky')
scene.world.use_nodes = True
sky = part('BACKGROUND', scene.world.node_tree)
sky.inputs['Color'].default_value, sky.inputs['Strength'].default_value = (.62, .72, 1, 1), .06
camera()
bpy.ops.render.render(write_still=True)

picture = bpy.data.images.load(scene.render.filepath)
picture.colorspace_settings.name = 'Non-Color'
light = np.empty(W * 2 * H * 2 * 4, np.float32)
picture.pixels.foreach_get(light)
np.save(out, light.reshape(H * 2, W * 2, 4)[::-1, :, :3])
