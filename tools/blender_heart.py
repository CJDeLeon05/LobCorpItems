"""T-09-77 The Heart of Aspiration: a red heart, cut free, a dark clotted wound on its front with a red glow at its
middle. The shape is source/heart/heart.blend ("Human Heart" by Scribe, CC0), coloured as the game's sprite
(docs/ref/heart_*.png).

blender -b --factory-startup -P blender_heart.py
Writes docs/preview/heart*.png and docs/preview/heart.blend, with two roots for the exporter:
  Heart       the heart and its wound (origin: its middle)
  HeartCore   the glow in the wound (same origin), so the game can make it shine
Blender: z up, the front (the wound) looks along -y.
"""
import bpy, bmesh, math, os, random
from mathutils import Vector, Matrix, noise

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "..", "docs", "preview")
SRC = os.path.join(HERE, "..", "source", "heart", "heart.blend")
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
sc = bpy.context.scene

def srgb(r, g, b):
    f = lambda v: (v / 255) / 12.92 if v / 255 <= 0.04045 else ((v / 255 + 0.055) / 1.055) ** 2.4
    return (f(r), f(g), f(b), 1)
def mat(name, rgb, rough=0.5, emit=0.0):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = srgb(*rgb); b.inputs["Roughness"].default_value = rough
    m.diffuse_color = srgb(*rgb)
    if emit: b.inputs["Emission Color"].default_value = srgb(*rgb); b.inputs["Emission Strength"].default_value = emit
    return m
# the sprite's colours
M = {
    "flesh": mat("flesh", (178, 18, 26), 0.55),
    "flesh_dark": mat("flesh_dark", (150, 22, 30), 0.4),      # the folds low on the front
    "vessel": mat("vessel", (160, 16, 24), 0.55),
    "wound_deep": mat("wound_deep", (58, 22, 24), 0.85),
    "clump": mat("clump", (74, 24, 26), 0.8),
    "core": mat("core", (255, 40, 40), 0.3, 12.0),
    "floor": mat("floor", (70, 72, 76), 0.9),
}
def see_through(m, alpha):
    """the preview only: the game makes these materials itself"""
    m.node_tree.nodes["Principled BSDF"].inputs["Alpha"].default_value = alpha
    m.surface_render_method = "BLENDED"; m.use_backface_culling = True
see_through(M["flesh"], 0.75); see_through(M["clump"], 0.8)
def link(o): sc.collection.objects.link(o); return o

# ---------------------------------------------------------------- the heart from the CC0 model, at rest, subdivided
with bpy.data.libraries.load(SRC) as (src, dst): dst.objects = ["Sphere"]
heart = dst.objects[0]; link(heart)
for m in list(heart.modifiers): heart.modifiers.remove(m)          # its beat and its valves: the rest pose
heart.data = heart.data.copy()
bm = bmesh.new(); bm.from_mesh(heart.data)
bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=1, use_grid_fill=True, smooth=1.0)
bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=1, use_grid_fill=True, smooth=1.0)
H = 0.22                                                            # how tall, in metres
zs = [v.co.z for v in bm.verts]; s = H / (max(zs) - min(zs))
bmesh.ops.scale(bm, vec=(s, s, s), verts=bm.verts)
c = sum((v.co for v in bm.verts), Vector()) / len(bm.verts)
bmesh.ops.translate(bm, vec=-c, verts=bm.verts)
bm.to_mesh(heart.data); bm.free()
me = heart.data
me.materials.clear()
heart.name = "heart_body"

# the sprite's heart is as wide as it is tall: widen it; and its vessels are short stubs, cut off (no arch)
bm = bmesh.new(); bm.from_mesh(me)
bmesh.ops.scale(bm, vec=(1.3, 1.1, 1.0), verts=bm.verts)
zs = [v.co.z for v in bm.verts]; zlo = min(zs)
CUT = zlo + 0.86 * H
r = bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, 0, CUT), plane_no=(0, 0, 1), clear_outer=True)
edges = [e for e in bm.edges if e.is_boundary]
filled = bmesh.ops.holes_fill(bm, edges=edges, sides=0)["faces"]
bm.to_mesh(me); bm.free()
me.materials.clear()
for k in ("flesh", "vessel", "wound_deep"): me.materials.append(M[k])
FILLED = len(filled)

xs = [v.co.x for v in me.vertices]; ys = [v.co.y for v in me.vertices]; zs = [v.co.z for v in me.vertices]
X0, X1, Z0, Z1 = min(xs), max(xs), min(zs), max(zs)
W = X1 - X0; HH = Z1 - Z0
WC = (X0 + 0.5 * W + 0.006, Z0 + 0.44 * HH)       # the wound's middle, seen from the front (x, z)
WR = 0.25 * W
TOP = Z0 + 0.74 * HH                               # above here: the vessels
def lumpy(x, z):
    """distance from the wound's middle, seen from the front, its edge ragged like a clot (1 = the edge)"""
    dx, dz = x - WC[0], z - WC[1]
    a = math.atan2(dz, dx)
    edge = 1 + 0.2 * math.sin(5 * a + 0.7) + 0.12 * math.sin(9 * a + 2.1) + 0.1 * math.sin(14 * a + 4)
    return math.hypot(dx, dz) / (WR * edge)

# ---------------------------------------------------------------- its skin: painted, projected from the front and the back
import numpy as np
TW, TH = 1024, 512                                  # front in the left half, back in the right
uu, vv = np.meshgrid((np.arange(TW // 2) + 0.5) / (TW // 2), (np.arange(TH) + 0.5) / TH)
px = X0 + uu * W; pz = Z0 + vv * HH
rng = np.random.default_rng(77)
def smooth_noise(scale):
    n = rng.normal(0, 1, (TH // scale + 2, TW // 2 // scale + 2))
    from numpy import kron
    big = kron(n, np.ones((scale, scale)))[:TH, :TW // 2]
    k = np.ones(scale) / scale
    big = np.apply_along_axis(lambda r: np.convolve(r, k, "same"), 1, big)
    big = np.apply_along_axis(lambda r: np.convolve(r, k, "same"), 0, big)
    return big / (big.std() + 1e-6)
base = np.array((178, 18, 26.0))
def skin():
    c = np.ones((TH, TW // 2, 3)) * base
    c *= (1 + 0.035 * smooth_noise(24) + 0.015 * smooth_noise(4))[..., None]
    return c
front = skin(); back = skin()
# the folds low on the front, darker (the sprite's curved lines bottom right)
for k in range(3):
    cz = Z0 + (0.12 + 0.07 * k) * HH
    band = np.exp(-((pz - cz - 1.2 * (px - (X0 + 0.62 * W)) ** 2 / W) / 0.0025) ** 2) * np.clip((px - X0 - 0.3 * W) / (0.1 * W), 0, 1)
    front = front * (1 - 0.4 * band[..., None])
# the thin dark line from the wound up the front (the sprite)
lx = WC[0] - 0.004 + 0.01 * (pz - WC[1]) / HH
line = np.exp(-((px - lx) / 0.0018) ** 2) * (pz > WC[1] + 0.6 * WR) * (pz < Z0 + 0.8 * HH)
front = front * (1 - 0.75 * line[..., None]) + np.array((40, 12, 14.0)) * 0.75 * line[..., None]
img = np.concatenate([front, back], 1)
img = np.clip(img, 0, 255) / 255.0
rgba = np.concatenate([img, np.ones((TH, TW, 1))], 2)
im = bpy.data.images.new("heart_skin", TW, TH, alpha=False)
im.pixels.foreach_set(rgba.astype(np.float32).ravel())
im.filepath_raw = os.path.join(OUT, "heart_skin.png"); im.file_format = "PNG"; im.save()
skin_m = M["flesh"]
t = skin_m.node_tree.nodes.new("ShaderNodeTexImage"); t.image = im
skin_m.node_tree.links.new(t.outputs["Color"], skin_m.node_tree.nodes["Principled BSDF"].inputs["Base Color"])

uv = me.uv_layers.new(name="UVMap")
for p in me.polygons:
    side = 0.0 if p.normal.y < 0.15 else 0.5
    k = 0
    if p.center.z > TOP and p.normal.z > 0.5 and p.index >= len(me.polygons) - FILLED: k = 2   # the cut ends: dark inside
    elif p.center.z > TOP + 0.03 * HH: k = 1
    p.material_index = k
    for li in p.loop_indices:
        co = me.vertices[me.loops[li].vertex_index].co
        u = (co.x - X0) / W
        if side: u = 1 - u
        uv.data[li].uv = (side + 0.5 * min(max(u, 0.001), 0.999), (co.z - Z0) / HH)
for p in me.polygons: p.use_smooth = p.material_index != 2

# ---------------------------------------------------------------- inside: a dark clump, and a glow at its heart
# The skin is a little see-through (the game draws it so), and so is the clump: the glow shows through both.
ymin = min(v.co.y for v in me.vertices)
CC = Vector((WC[0], ymin + 0.045, WC[1]))
bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=4, radius=WR * 0.95)
for v in bm.verts:
    d = v.co.normalized()
    v.co = v.co * (1 + 0.25 * noise.noise(d * 2.6 + Vector((3, 1, 2))) + 0.12 * noise.noise(d * 7)) * Vector((1, 0.55, 1))
    v.co += CC
cl = bpy.data.meshes.new("clump"); bm.to_mesh(cl); bm.free(); cl.materials.append(M["clump"])
for p in cl.polygons: p.use_smooth = True
clump = link(bpy.data.objects.new("heart_clump", cl))
bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=16, v_segments=10, radius=0.012)
bmesh.ops.scale(bm, vec=(1, 0.5, 1), verts=bm.verts)
CORE = CC + Vector((0, -WR * 0.95 * 0.55 * 0.55, 0))     # near the clump's front, so it shines through
bmesh.ops.translate(bm, vec=CORE, verts=bm.verts)
cm = bpy.data.meshes.new("core"); bm.to_mesh(cm); bm.free(); cm.materials.append(M["core"])
for p in cm.polygons: p.use_smooth = True
core = link(bpy.data.objects.new("heart_core", cm))

def root(name, ps):
    r = link(bpy.data.objects.new(name, None))
    for p in ps: p.parent = r
    return r
root("Heart", [heart])
root("HeartClump", [clump])
root("HeartCore", [core])

# ---------------------------------------------------------------- previews
lo = min(v.co.z for v in me.vertices)
fl = bpy.data.meshes.new("floor"); fl.from_pydata([(-1, -1, lo), (1, -1, lo), (1, 1, lo), (-1, 1, lo)], [], [(0, 1, 2, 3)]); fl.materials.append(M["floor"])
link(bpy.data.objects.new("floor", fl))
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (0.03, 0.03, 0.035, 1)
def light(loc, energy, size=0.6):
    l = link(bpy.data.objects.new("l", bpy.data.lights.new("l", "AREA"))); l.data.energy = energy; l.data.size = size; l.location = loc
    l.rotation_euler = (Vector((0, 0, 0)) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
light((-0.5, -0.7, 0.6), 30); pl = link(bpy.data.objects.new("glow", bpy.data.lights.new("glow", "POINT"))); pl.data.energy = 0.6; pl.data.color = (1, 0.15, 0.12); pl.location = CORE + Vector((0, -0.03, 0)); light((0.6, -0.2, 0.3), 10); light((0.2, 0.6, 0.5), 8)
cam = link(bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))); sc.camera = cam
sc.render.engine = "BLENDER_EEVEE"      # it culls back faces as the game does: the see-through skin shows the clump, not its own inside
def shot(name, loc, target, lens, w_=700, h_=700):
    sc.render.resolution_x, sc.render.resolution_y = w_, h_
    cam.location = loc; cam.data.lens = lens
    cam.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    sc.render.filepath = os.path.join(OUT, name + ".png"); bpy.ops.render.render(write_still=True)
shot("heart", (0, -0.75, 0.02), (0, 0, 0), 50)
shot("heart_angle", (-0.5, -0.5, 0.25), (0, 0, 0), 50)
shot("heart_side", (0.75, 0, 0.02), (0, 0, 0), 50)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "heart.blend"))
