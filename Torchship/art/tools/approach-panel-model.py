#!/usr/bin/env python3
# Models the raised parts of the Approach module's panel (the display's surround, four keys and ENGAGE) at the scale of the
# game's own, lit from the upper left as they are, and renders them straight on with their shadows and nothing behind.
# One unit is one panel unit: 320 by 144. approach-panel.py puts the display and the lettering to it.
# Usage: python3 Torchship/art/tools/approach-panel-model.py     (needs Blender as a module: pip install bpy; half a minute on a graphics card)
import bpy, bmesh, math, os
from mathutils import Vector

out = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'nav-modules', 'approach-panel-parts.png')
S = 6
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene

def srgb(c): return tuple(v / 255 / 12.92 if v / 255 <= .04045 else ((v / 255 + .055) / 1.055) ** 2.4 for v in c) + (1,)
def mat(name, c, rough, coat=0):
    a = bpy.data.materials.new(name)
    a.use_nodes = True
    b = a.node_tree.nodes['Principled BSDF']
    b.inputs['Base Color'].default_value = srgb(c); b.inputs['Roughness'].default_value = rough; b.inputs['Coat Weight'].default_value = coat
    return a
SURROUND, WELL, KEY, RED = mat('surround', (24, 25, 26), .45), mat('well', (12, 12, 13), .6), mat('key', (112, 114, 110), .55), mat('red', (168, 46, 38), .33, .35)

def box(x, y, w, h, z0, z1, m, bevel, corner):          # x, y: its top left
    me = bpy.data.meshes.new('box'); o = bpy.data.objects.new('box', me); sc.collection.objects.link(o)
    bm = bmesh.new(); vs = []
    for cx, cy, a0 in ((w / 2 - corner, h / 2 - corner, 0), (-w / 2 + corner, h / 2 - corner, 90), (-w / 2 + corner, -h / 2 + corner, 180), (w / 2 - corner, -h / 2 + corner, 270)):
        for i in range(9):
            a = math.radians(a0 + i * 90 / 8)
            vs.append(bm.verts.new((cx + corner * math.cos(a), cy + corner * math.sin(a), 0)))
    e = bmesh.ops.extrude_face_region(bm, geom=[bm.faces.new(vs)])
    bmesh.ops.translate(bm, vec=(0, 0, z1 - z0), verts=[g for g in e['geom'] if isinstance(g, bmesh.types.BMVert)])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(me); bm.free()
    o.location = (x + w / 2 - 160, 72 - y - h / 2, z0)
    me.materials.append(m)
    if bevel: b = o.modifiers.new('bevel', 'BEVEL'); b.width = bevel; b.segments = 4; b.limit_method = 'ANGLE'; b.angle_limit = .6
    for p in me.polygons: p.use_smooth = True
    n = o.modifiers.new('normals', 'WEIGHTED_NORMAL'); n.keep_sharp = True
    return o

def surround(x, y, w, h, t, z, bevel):
    o, hole = box(x, y, w, h, 0, z, SURROUND, 0, 4), box(x + t, y + t, w - 2 * t, h - 2 * t, -1, z + 3, SURROUND, 0, max(.5, 4 - t))
    o.modifiers.clear(); hole.modifiers.clear()
    b = o.modifiers.new('hole', 'BOOLEAN'); b.object = hole; b.operation = 'DIFFERENCE'; b.solver = 'EXACT'
    hole.hide_render = True
    q = o.modifiers.new('bevel', 'BEVEL'); q.width = bevel; q.segments = 3; q.limit_method = 'ANGLE'

surround(10, 24, 300, 63, 3.4, 3.4, 1.2)
for x in (16, 51, 92, 127):
    box(x - 1.6, 95.4, 35.2, 26.2, 0, .7, WELL, .4, 3)
    box(x, 97, 32, 23, .4, 4.4, KEY, 1.1, 2.2)
surround(222, 93, 84, 31, 2.6, 2.6, 1)
box(225.4, 96.4, 77.2, 24.2, .4, 6, RED, 2.6, 3)
box(251, 100.6, 26, 5, 5.4, 6.3, WELL, .3, 1)           # the lamp's slot

bpy.ops.mesh.primitive_plane_add(size=1000); bpy.context.object.is_shadow_catcher = True
w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True
w.node_tree.nodes['Background'].inputs[0].default_value = (.8, .88, 1, 1); w.node_tree.nodes['Background'].inputs[1].default_value = .42
def lamp(at, size, energy, c=(1, 1, 1)):
    l = bpy.data.lights.new('lamp', 'AREA'); l.size = size; l.energy = energy; l.color = c
    o = bpy.data.objects.new('lamp', l); o.location = at; o.rotation_euler = (-Vector(at)).to_track_quat('-Z', 'Y').to_euler(); sc.collection.objects.link(o)
lamp((-60, 330, 520), 300, 3.0e6, (1, .97, .92)); lamp((200, 200, 700), 500, 8e5)
c = bpy.data.cameras.new('camera'); c.type = 'ORTHO'; c.ortho_scale = 320; c.clip_end = 2000
o = bpy.data.objects.new('camera', c); o.location = (0, 0, 500); sc.collection.objects.link(o); sc.camera = o
sc.render.engine = 'CYCLES'; sc.cycles.samples = 80; sc.cycles.use_denoising = True
p = bpy.context.preferences.addons['cycles'].preferences
try:
    p.compute_device_type = 'CUDA'; p.get_devices()
    for d in p.devices: d.use = d.type == 'CUDA'
    sc.cycles.device = 'GPU'
except Exception: pass                                  # the processor, then: some minutes
sc.render.film_transparent = True; sc.render.resolution_x = 320 * S; sc.render.resolution_y = 144 * S
sc.view_settings.view_transform = 'Standard'; sc.render.image_settings.color_mode = 'RGBA'; sc.render.image_settings.compression = 100
sc.render.filepath = os.path.abspath(out)
bpy.ops.render.render(write_still=True)
