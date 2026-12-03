"""T-09-09 Theresia: a music box with a dancing ballerina on top, as in Lob Corp's art (docs/ref/theresia_*.png).

    python tools/prep_theresia.py          (once: the texture and the ballerina's thickness, from the sprite sheet)
    blender -b --factory-startup -P blender_theresia.py -- [out dir]

The box: a round drum, bevelled top and bottom, the game's drawing of the box wrapped round its side (front and back);
a wind-up key on its right; a lid rising as a shallow cone from the rim, and a pin on top.
The ballerina is the game's own drawing given depth: every part of her outline gets a round cross-section (see
prep_theresia.py), and the drawing is painted on both sides. So she keeps the drawn look, and has a body from any angle.

One texture for all of it (source/theresia/atlas.png): the box's drawing on top, the ballerina under it.
Builds "Theresia" (front +y, base on z = 0, metres), renders previews, saves theresia.blend.
"""
import bpy, bmesh, math, os, sys
import numpy as np
from mathutils import Vector, Matrix

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.abspath(argv[0]) if argv else os.path.join(HERE, "..", "docs", "preview")
SRC = os.path.join(HERE, "..", "source", "theresia")
os.makedirs(OUT, exist_ok=True)

for o in list(bpy.data.objects): bpy.data.objects.remove(o)
sc = bpy.context.scene

def srgb(r, g, b):
    f = lambda v: (v / 255) / 12.92 if v / 255 <= 0.04045 else ((v / 255 + 0.055) / 1.055) ** 2.4
    return (f(r), f(g), f(b), 1)

def mat(name, rgb, rough=0.6):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = srgb(*rgb); b.inputs["Roughness"].default_value = rough
    m.diffuse_color = srgb(*rgb)
    return m

M = {
    "rust": mat("rust", (58, 31, 26), 0.8),       # the drum's top and bottom, from the drawing's average
    "copper": mat("copper", (176, 92, 52), 0.45), # the key, the pedestal's rim
    "iron": mat("iron", (58, 40, 34), 0.6),       # pedestal and pin
    "floor": mat("floor", (70, 72, 76), 0.9),
}
art = bpy.data.materials.new("art"); art.use_nodes = True
nt = art.node_tree; bsdf = nt.nodes.get("Principled BSDF")
tex = nt.nodes.new("ShaderNodeTexImage"); tex.image = bpy.data.images.load(os.path.join(SRC, "atlas.png")); tex.interpolation = "Linear"
nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"]); bsdf.inputs["Roughness"].default_value = 0.75
bsdf.inputs["Specular IOR Level"].default_value = 0.2
M["art"] = art

D = np.load(os.path.join(SRC, "dancer.npz"))
AW, AH = (int(v) for v in D["atlas"])
BOX_ROWS = 232                          # the box's drawing: the atlas's top 232 rows
def atlas_uv(px, py):
    """Atlas pixel (from the top left) to UV (Blender's v runs up from the bottom)."""
    return (px / AW, 1 - py / AH)

def link(o): sc.collection.objects.link(o); return o

def obj_from_bm(name, bm, mats, smooth=False):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    for m in mats: me.materials.append(m)
    if smooth:
        for p in me.polygons: p.use_smooth = True
    return link(bpy.data.objects.new(name, me))

# ---------------------------------------------------------------- the box: a round drum
R, H = 0.12, 0.118
CT, CB = 0.0, 0.006                   # bevels at the top and bottom edges (the drawing's cut corners)
SEG = 72
bm = bmesh.new()
uv = bm.loops.layers.uv.new("UVMap")
rings = []
for z, r in ((0.0, R - CB), (CB, R), (H - 0.003, R), (H, R)):
    rings.append([bm.verts.new((r * math.sin(2 * math.pi * i / SEG), r * math.cos(2 * math.pi * i / SEG), z)) for i in range(SEG)])
def art_u(theta):
    """Round the side: the drawing once across the front half and once across the back. Seen from the front, +x is
    on the left, where the drawing starts."""
    th = (theta + math.pi) % (2 * math.pi) - math.pi          # -pi..pi, 0 at the front (+y), +pi/2 at +x
    if abs(th) > math.pi / 2: th = math.copysign(math.pi, th) - th
    return 0.5 - th / math.pi
for k in range(3):
    for i in range(SEG):
        j = (i + 1) % SEG
        f = bm.faces.new((rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]))
        f.material_index = 1
        for l, ii in zip(f.loops, (i, j, j, i)):
            th = 2 * math.pi * ii / SEG
            # at the seam the next column wraps to 2pi: keep it continuous with its neighbour
            if ii == j and j == 0: th = 2 * math.pi
            u = art_u(th)
            l[uv].uv = atlas_uv(u * 512, (1 - l.vert.co.z / H) * BOX_ROWS)
# the lid: a shallow cone from the rim up to a small flat top under the pin
LID_TOP = 0.012
LID = (R - LID_TOP) * math.tan(math.radians(28))   # the lid's slope
lid = [bm.verts.new((LID_TOP * math.sin(2 * math.pi * i / SEG), LID_TOP * math.cos(2 * math.pi * i / SEG), H + LID)) for i in range(SEG)]
# the lid, as in the game: the dark patterned strip from the middle of the box's art (rows 102-126), rim to top
LID_ROW, LID_TOP_ROW = 126, 102
for i in range(SEG):
    j = (i + 1) % SEG
    f = bm.faces.new((rings[3][i], rings[3][j], lid[j], lid[i])); f.material_index = 1
    for l, ii, row in zip(f.loops, (i, j, j, i), (LID_ROW, LID_ROW, LID_TOP_ROW, LID_TOP_ROW)):
        th = 2 * math.pi * ii / SEG
        if ii == j and j == 0: th = 2 * math.pi
        # back and forth along a stretch of the strip's knotwork, about as many pixels round the rim as up the slope
        # (so the pattern isn't squeezed into streaks), and away from the art's orange ends
        x = (th / math.pi * 2) % 2; x = x if x < 1 else 2 - x
        l[uv].uv = atlas_uv(172 + 150 * x, row)   # between the strip's orange arcs
top = bm.faces.new(lid); top.material_index = 0
bot = bm.faces.new(list(reversed(rings[0]))); bot.material_index = 0
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
box = obj_from_bm("theresia_box", bm, [M["rust"], M["art"]])
for p in box.data.polygons: p.use_smooth = p.material_index == 1

# the wind-up key, on the right seen from the front (that is -x): a short shaft, a hub and a bow of two rings
KZ = H * 0.45
def cylinder(name, r, depth, loc, rot, m, verts=16):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=verts, radius1=r, radius2=r, depth=depth)
    bmesh.ops.transform(bm, matrix=Matrix.Translation(loc) @ rot, verts=bm.verts)
    return obj_from_bm(name, bm, [m])
def torus(name, Rr, r, loc, rot, m):
    bm = bmesh.new()
    for i in range(24):
        a = 2 * math.pi * i / 24
        for j in range(10):
            b = 2 * math.pi * j / 10
            bm.verts.new(((Rr + r * math.cos(b)) * math.cos(a), (Rr + r * math.cos(b)) * math.sin(a), r * math.sin(b)))
    bm.verts.ensure_lookup_table()
    for i in range(24):
        for j in range(10):
            a, b = i * 10 + j, i * 10 + (j + 1) % 10
            c, d = ((i + 1) % 24) * 10 + (j + 1) % 10, ((i + 1) % 24) * 10 + j
            bm.faces.new((bm.verts[a], bm.verts[b], bm.verts[c], bm.verts[d]))
    bmesh.ops.transform(bm, matrix=Matrix.Translation(loc) @ rot, verts=bm.verts)
    return obj_from_bm(name, bm, [m], smooth=True)
ROT_X = Matrix.Rotation(math.pi / 2, 4, "Y")
key = [
    cylinder("theresia_key_shaft", 0.0045, 0.02, Vector((-R - 0.008, 0, KZ)), ROT_X, M["copper"]),
    cylinder("theresia_key_hub", 0.007, 0.006, Vector((-R - 0.019, 0, KZ)), ROT_X, M["copper"]),
    torus("theresia_key_bow_a", 0.010, 0.0028, Vector((-R - 0.020, 0.0135, KZ)), ROT_X, M["copper"]),
    torus("theresia_key_bow_b", 0.010, 0.0028, Vector((-R - 0.020, -0.0135, KZ)), ROT_X, M["copper"]),
]

# the pin on top of the lid
PIN = 0.018
rim = cylinder("theresia_lid_band", LID_TOP + 0.002, 0.003, Vector((0, 0, H + LID - 0.0015)), Matrix.Identity(4), M["copper"], 28)
pin = cylinder("theresia_pin", 0.0032, PIN, Vector((0, 0, H + LID + PIN / 2)), Matrix.Identity(4), M["iron"], 10)
TOE = H + LID + PIN

# ---------------------------------------------------------------- the ballerina: the drawing, given depth
HEIGHT = 0.30                           # toe to raised hand
half, mask = D["half"], D["mask"]
ox, oy = (int(v) for v in D["offset"])  # where she is in the atlas
rows, cols = mask.shape
S = HEIGHT / rows                       # metres per pixel
toe_row = max(np.nonzero(mask.any(axis=1))[0])
toe_col = float(np.nonzero(mask[toe_row])[0].mean())
STEP = 3                                # one vertex every 3 px
gy, gx = np.arange(0, rows, STEP), np.arange(0, cols, STEP)
inside = mask[np.ix_(gy, gx)]
hh = half[np.ix_(gy, gx)]
bm = bmesh.new()
uv = bm.loops.layers.uv.new("UVMap")
front, back = {}, {}
def vert(table, j, i, sign):
    if (j, i) not in table:
        px, py = gx[i], gy[j]
        h = float(hh[j, i]) * S * sign
        # seen from the front, +x is on the left: the drawing's x runs the other way
        table[(j, i)] = bm.verts.new((-(px - toe_col) * S, h, TOE + (toe_row - py) * S))
    return table[(j, i)]
for j in range(len(gy) - 1):
    for i in range(len(gx) - 1):
        if not (inside[j, i] or inside[j, i + 1] or inside[j + 1, i] or inside[j + 1, i + 1]): continue
        quad = ((j, i), (j, i + 1), (j + 1, i + 1), (j + 1, i))
        for table, sign, order in ((front, 1, quad), (back, -1, tuple(reversed(quad)))):
            f = bm.faces.new([vert(table, a, b, sign) for a, b in order])
            for l, (a, b) in zip(f.loops, order):
                l[uv].uv = atlas_uv(ox + gx[b] + 0.5, oy + gy[a] + 0.5)
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-7)      # front and back meet round the outline
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
dancer = obj_from_bm("theresia_dancer", bm, [M["art"]], smooth=True)
# soften the stair-steps of the pixel grid along her outline
sm = dancer.modifiers.new("soften", "SMOOTH"); sm.factor = 0.5; sm.iterations = 2

# two models: the box, and what turns on it (the dancer on her pin), both about the same origin (export with "keep")
root = link(bpy.data.objects.new("Theresia", None))
PARTS = [box, rim] + key
for o in PARTS: o.parent = root
spin = link(bpy.data.objects.new("TheresiaDancer", None))
for o in (pin, dancer): o.parent = spin
print("TOP", H + LID)

# ---------------------------------------------------------------- previews
bpy.ops.mesh.primitive_plane_add(size=6); fl = bpy.context.object; fl.data.materials.append(M["floor"])
sc.render.engine = "BLENDER_EEVEE" if "BLENDER_EEVEE" in [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items] else "BLENDER_EEVEE_NEXT"
sc.render.resolution_x, sc.render.resolution_y = 900, 900
sc.view_settings.view_transform = "Standard"
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
w.node_tree.nodes["Background"].inputs[0].default_value = (0.05, 0.05, 0.06, 1)

def light(loc, energy, size=1.0):
    L = bpy.data.lights.new("l", "AREA"); L.energy = energy; L.size = size
    o = link(bpy.data.objects.new("l", L)); o.location = loc
    o.rotation_euler = (Vector((0, 0, 0.15)) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
light((0.6, 0.7, 0.9), 45); light((-0.8, 0.4, 0.5), 20); light((0, -0.8, 0.6), 15)
cam = link(bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))); sc.camera = cam

def shot(name, loc, target, lens=50):
    cam.location = loc; cam.data.lens = lens
    cam.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    sc.render.filepath = os.path.join(OUT, name); bpy.ops.render.render(write_still=True)
shot("theresia_front.png", (0.0, 1.15, 0.24), (0, 0, 0.23))
shot("theresia_angle.png", (-0.6, 0.9, 0.38), (0, 0, 0.2))
shot("theresia_side.png", (1.15, 0.0, 0.24), (0, 0, 0.23))

bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "theresia.blend"))
print("done", "dancer verts", len(dancer.data.vertices))
