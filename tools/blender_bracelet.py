"""O-09-95 Luminous Bracelet: an open cuff of black metal, its ends rounded off, and opposite the gap an octagonal
setting holding a turquoise stone that glows. From the game's sprite (docs/ref/bracelet_*.png).

blender -b --factory-startup -P blender_bracelet.py
Writes docs/preview/bracelet*.png and docs/preview/bracelet.blend, with two roots for the exporter:
  Bracelet      the cuff and the setting (origin: the middle of the ring, its axis up)
  BraceletGem   the stone alone (same origin), so the game can make it glow
Blender: z up. The ring lies flat, the setting looks along -x, the gap is at +x. A bit larger than a real one, so it
can be seen and picked up.
"""
import bpy, bmesh, math, os
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "..", "docs", "preview")
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
sc = bpy.context.scene

def srgb(r, g, b):
    f = lambda v: (v / 255) / 12.92 if v / 255 <= 0.04045 else ((v / 255 + 0.055) / 1.055) ** 2.4
    return (f(r), f(g), f(b), 1)
def mat(name, rgb, rough=0.5, metal=0.0, emit=0.0):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = srgb(*rgb); b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal; m.diffuse_color = srgb(*rgb)
    if emit: b.inputs["Emission Color"].default_value = srgb(*rgb); b.inputs["Emission Strength"].default_value = emit
    return m
M = {
    "band": mat("band", (30, 32, 36), 0.35, 0.8), "band_edge": mat("band_edge", (52, 56, 62), 0.3, 0.8),
    "bezel": mat("bezel", (22, 24, 28), 0.4, 0.8),
    "gem": mat("gem", (60, 230, 190), 0.2, 0, 3.0), "gem_core": mat("gem_core", (170, 255, 230), 0.2, 0, 5.0),
    "floor": mat("floor", (70, 72, 76), 0.9),
}
def link(o): sc.collection.objects.link(o); return o
def obj_from_bm(name, bm, mats):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    for m in mats: me.materials.append(m)
    for p in me.polygons: p.use_smooth = True
    return link(bpy.data.objects.new(name, me))

R = 0.055              # the ring's radius, to the middle of the band
BH, BT = 0.016, 0.006  # the band: how tall (along the axis) and how thick
GAP = math.radians(52) # the opening, centred on +x
ZC = BH / 2            # lying on the floor

# ---------------------------------------------------------------- the band: a rounded flat strip swept round the ring
def band():
    bm = bmesh.new()
    prof = []                                  # the strip's cross-section, (radial, height), rounded at its corners
    for k in range(16):
        a = 2 * math.pi * k / 16
        x = math.cos(a); y = math.sin(a)
        # a superellipse: flat faces, soft edges
        sx = math.copysign(abs(x) ** 0.4, x) * BT / 2; sy = math.copysign(abs(y) ** 0.4, y) * BH / 2
        prof.append((sx, sy))
    N = 72
    a0, a1 = GAP / 2, 2 * math.pi - GAP / 2
    rings = []
    for i in range(N + 1):
        a = a0 + (a1 - a0) * i / N
        # it swells a little towards the setting, as in the sprite
        swell = 1 + 0.35 * max(0.0, math.cos(a - math.pi)) ** 3
        c, s = math.cos(a), math.sin(a)
        rings.append([bm.verts.new(((R + px) * c, (R + px) * s, ZC + py * swell)) for px, py in prof])
    for i in range(N):
        for k in range(16):
            bm.faces.new((rings[i][k], rings[i][(k + 1) % 16], rings[i + 1][(k + 1) % 16], rings[i + 1][k]))
    bm.faces.new(list(reversed(rings[0]))); bm.faces.new(rings[-1])
    return obj_from_bm("band", bm, [M["band"]])

def knob(name, a):
    """A rounded end, a little fatter than the band"""
    bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=16, v_segments=10, radius=BH * 0.48)
    bmesh.ops.scale(bm, vec=(0.85, 0.85, 1.0), verts=bm.verts)
    bmesh.ops.translate(bm, vec=(R * math.cos(a), R * math.sin(a), ZC), verts=bm.verts)
    return obj_from_bm(name, bm, [M["band_edge"]])

# ---------------------------------------------------------------- the setting and the stone, at -x, looking outwards
SR, SD = 0.019, 0.009            # the setting's radius (to its corners) and depth
def octagon(bm, r, z, rot=math.pi / 8):
    return [bm.verts.new((r * math.cos(rot + 2 * math.pi * k / 8), r * math.sin(rot + 2 * math.pi * k / 8), z)) for k in range(8)]
def to_side(o):
    """Built looking up +z at the origin: turn it to look out along -x and stand it on the band"""
    o.matrix_world = Matrix.Translation((-(R + BT / 2 - 0.002), 0, ZC)) @ Matrix.Rotation(-math.pi / 2, 4, "Y")
    bpy.context.view_layer.update()
    o.data.transform(o.matrix_world); o.matrix_world = Matrix.Identity(4)

def bezel():
    bm = bmesh.new()
    back = octagon(bm, SR * 0.92, 0.0); front = octagon(bm, SR, SD * 0.6); lip = octagon(bm, SR * 0.97, SD)
    inner = octagon(bm, SR * 0.72, SD); seat = octagon(bm, SR * 0.72, SD * 0.55)
    for a, b in ((back, front), (front, lip), (lip, inner), (inner, seat)):
        for k in range(8): bm.faces.new((a[k], a[(k + 1) % 8], b[(k + 1) % 8], b[k]))
    bm.faces.new(list(reversed(back))); bm.faces.new(seat)
    o = obj_from_bm("bezel", bm, [M["bezel"]])
    for p in o.data.polygons: p.use_smooth = False
    to_side(o); return o

def gem():
    """A low cut stone: an octagonal table on sloping facets, standing a little proud of the setting"""
    bm = bmesh.new()
    girdle = octagon(bm, SR * 0.72, SD * 0.55); crown = octagon(bm, SR * 0.62, SD * 1.25, math.pi / 8 + math.pi / 8)
    table = octagon(bm, SR * 0.38, SD * 1.55)
    for k in range(8):
        bm.faces.new((girdle[k], girdle[(k + 1) % 8], crown[(k + 1) % 8]))
        bm.faces.new((girdle[k], crown[(k + 1) % 8], crown[k]))
        bm.faces.new((crown[k], crown[(k + 1) % 8], table[(k + 1) % 8], table[k]))
    bm.faces.new(table); bm.faces.new(list(reversed(girdle)))
    o = obj_from_bm("gem", bm, [M["gem"]])
    for p in o.data.polygons: p.use_smooth = False
    to_side(o); return o

parts = [band(), knob("knob_a", GAP / 2), knob("knob_b", -GAP / 2), bezel()]
stone = gem()

def root(name, ps):
    r = link(bpy.data.objects.new(name, None))
    for p in ps: p.parent = r
    return r
root("Bracelet", parts)
root("BraceletGem", [stone])

# ---------------------------------------------------------------- previews
fl = bpy.data.meshes.new("floor"); fl.from_pydata([(-1, -1, 0), (1, -1, 0), (1, 1, 0), (-1, 1, 0)], [], [(0, 1, 2, 3)]); fl.materials.append(M["floor"])
link(bpy.data.objects.new("floor", fl))
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (0.03, 0.03, 0.035, 1)
def light(loc, energy, size=0.6):
    l = link(bpy.data.objects.new("l", bpy.data.lights.new("l", "AREA"))); l.data.energy = energy; l.data.size = size; l.location = loc
    l.rotation_euler = (Vector((0, 0, 0.01)) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
light((-0.4, -0.5, 0.6), 12); light((0.5, 0.3, 0.4), 5)
cam = link(bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))); sc.camera = cam
sc.render.engine = "CYCLES"; sc.cycles.samples = 48
def shot(name, loc, target, lens, w_=800, h_=700):
    sc.render.resolution_x, sc.render.resolution_y = w_, h_
    cam.location = loc; cam.data.lens = lens
    cam.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    sc.render.filepath = os.path.join(OUT, name + ".png"); bpy.ops.render.render(write_still=True)
shot("bracelet", (-0.32, -0.22, 0.24), (0, 0, 0.008), 60)
shot("bracelet_top", (0, 0, 0.42), (0, 0, 0), 60)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "bracelet.blend"))
