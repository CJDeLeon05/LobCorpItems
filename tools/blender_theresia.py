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

# ---------------------------------------------------------------- the ballerina: a 3D figure traced on the drawing
# A skeleton traced on the sprite (in its pixels): each limb a tube along it, as thick as the drawing is there, so from
# the front she still fills the drawing's outline; the head and bun round; the tutu a full disc round her hips. The
# drawing is projected onto all of it from the front, so she keeps its paint.
HEIGHT = 0.30                           # toe to raised hand
dist, mask = D["dist"], D["mask"]
ox, oy = (int(v) for v in D["offset"])  # where she is in the atlas
rows, cols = mask.shape
S = HEIGHT / rows                       # metres per pixel
toe_row = max(np.nonzero(mask.any(axis=1))[0])
toe_col = float(np.nonzero(mask[toe_row])[0].mean())

def to3d(px, py, depth=0.0):
    # seen from the front, +x is on the left: the drawing's x runs the other way
    return Vector((-(px - toe_col) * S, depth * S, TOE + (toe_row - py) * S))
def d_at(px, py):
    return float(dist[min(max(int(round(py)), 0), rows - 1), min(max(int(round(px)), 0), cols - 1)])

def centred(px, py, nx, ny, reach):
    """Slide across the limb to its middle: where the outline is furthest."""
    best = (d_at(px, py), px, py)
    for k in range(-reach, reach + 1):
        d = d_at(px + nx * k, py + ny * k)
        if d > best[0] + 0.5: best = (d, px + nx * k, py + ny * k)
    return best[1], best[2], best[0]

def skin_object(name, pts, radii, flat_y=1.0):
    """A tube through 3D points with a radius at each (Blender's skin modifier, then subdivided), as a plain mesh."""
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(p) for p in pts], [(i, i + 1) for i in range(len(pts) - 1)], [])
    o = link(bpy.data.objects.new(name, me))
    sk = o.modifiers.new("skin", "SKIN"); sk.use_smooth_shade = True
    for i, r in enumerate(radii):
        me.skin_vertices[0].data[i].radius = (r, r * flat_y)
    me.skin_vertices[0].data[0].use_root = True
    sub = o.modifiers.new("sub", "SUBSURF"); sub.levels = 2; sub.render_levels = 2
    dg = bpy.context.evaluated_depsgraph_get()
    m2 = bpy.data.meshes.new_from_object(o.evaluated_get(dg))
    bpy.data.objects.remove(o); bpy.data.meshes.remove(me)
    return link(bpy.data.objects.new(name, m2))

def limb(name, joints, depth0, depth1, rmax, rmin=1.2, reach=9, fat=1.0, passes=2):
    """joints: sprite pixels along the limb. Sampled every 3 px, each sample moved to the limb's middle."""
    raw = []
    for (ax, ay), (bx, by) in zip(joints, joints[1:]):
        L = math.hypot(bx - ax, by - ay); n = max(2, int(L / 3))
        nx, ny = -(by - ay) / L, (bx - ax) / L
        for k in range(n):
            t = k / n
            raw.append(centred(ax + (bx - ax) * t, ay + (by - ay) * t, nx, ny, reach))
    raw.append((joints[-1][0], joints[-1][1], rmin))
    # smooth the traced line and the radii a little, so the tube runs clean
    xs = np.array([r[0] for r in raw]); ys = np.array([r[1] for r in raw]); rs = np.array([r[2] for r in raw])
    for arr in (xs, ys, rs):
        for _ in range(passes): arr[1:-1] = (arr[:-2] + 2 * arr[1:-1] + arr[2:]) / 4
    rs = np.clip(rs * fat, rmin, rmax)
    rs[-1] = rmin                                                  # fingertips and toes come to a point
    n = len(xs)
    pts = [to3d(xs[i], ys[i], depth0 + (depth1 - depth0) * i / (n - 1)) for i in range(n)]
    return skin_object(name, pts, [r * S for r in rs])

def ball(name, px, py, depth, r, sy=1.0, sz=1.0, sx=1.0, tip=None):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=32, v_segments=20, radius=r * S)
    bmesh.ops.scale(bm, vec=(sx, sy, sz), verts=bm.verts)
    if tip: bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=Matrix.Rotation(math.radians(tip), 3, "Y"), verts=bm.verts)
    bmesh.ops.translate(bm, vec=to3d(px, py, depth), verts=bm.verts)
    return obj_from_bm(name, bm, [], smooth=True)

print("head r", d_at(112, 104), "waist", d_at(100, 178), "chest", d_at(101, 155))
parts = []
# the body: hips up to the neck, wider across (y) than it is deep, as a body is
torso = limb("d_torso", [(100, 206), (100, 180), (101, 156), (104, 136)], 0, 0, rmax=19, rmin=10, reach=6)
torso.scale.y = 1.45; parts.append(torso)
HEAD = ("d_head", "d_bun")             # these get her black hair, where the drawing has it
parts.append(limb("d_neck", [(103, 137), (105, 129), (108, 121)], 0, 0, rmax=6.5, rmin=5.8, reach=3))
# the head: from her face (x 90) to the back of her hair (x 127), crown (y 88) to chin (y 120)
# The head, shaped: a skull-like cranium, the jaw narrowing to a chin, a flatter face with eye sockets; she looks up
# and forward (+x) as in the drawing. Built in the head's own frame: f forward, s to the side, u up.
NECK_DROP = 5                           # pixels: the head sits this much lower than drawn (a shorter neck)
HEAD_C, HEAD_R, HEAD_TILT = to3d(108, 104 + NECK_DROP, 0), 17.5 * S, math.radians(25)
HF = Vector((math.cos(HEAD_TILT), 0, math.sin(HEAD_TILT))); HS = Vector((0, 1, 0)); HU = Vector((-math.sin(HEAD_TILT), 0, math.cos(HEAD_TILT)))
EYES = [(0.80, side * 0.32, 0.02) for side in (1, -1)]       # f, s, u on the unit head
EYE_W, EYE_H = 0.19, 0.085                                    # the almond's half-width and half-height
def smooth01(e0, e1, x):
    t = min(max((x - e0) / (e1 - e0), 0), 1); return t * t * (3 - 2 * t)
def human_head(name):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=192, v_segments=128, radius=1)   # fine enough for the eyes' pointed corners
    for v in bm.verts:
        a, b, c = v.co.x, v.co.y, v.co.z                     # sphere x -> forward, y -> side, z -> up
        a *= 1.0; b *= 0.80; c *= 1.12                       # a head is taller than deep, deeper than wide
        low = smooth01(0.0, -0.9, c)                         # 0 at the middle, 1 at the chin
        b *= 1 - 0.28 * low                                  # the jaw narrows
        if a < 0: a *= 1 - 0.45 * smooth01(-0.1, -0.8, c)     # under the back of the skull it falls in to the neck
        else:
            a *= 1 - 0.08 * (1 - b * b)                      # the face is flatter than the skull
            a += 0.04 * low * max(0, 1 - abs(b) * 2)        # a little chin
        p = Vector((a, b, c))
        for ef, es, eu in EYES:                              # eye sockets: almonds, pointed at both corners
            if p.x < 0.3: continue
            ds = p.y - es
            du = p.z - eu - 0.22 * ds * math.copysign(1, es)    # the outer corners lift a little
            t = ds / EYE_W
            lens = EYE_H * max(1 - t * t, 0.02)                  # the almond's half-height across it
            g = max(abs(t), abs(du) / lens)                      # 1 on the almond's edge
            # carved, as a statue's are: the eye fills the almond, gently rounded, sunk most at its rim (the lids' line)
            sink = 0.04 + 0.05 * g * g if g < 1 else 0.09 * (1 - smooth01(1.0, 1.45, g))
            p -= p.normalized() * sink
        v.co = HEAD_C + (HF * p.x + HS * p.y + HU * p.z) * HEAD_R
    # soften the carving's rims, so the lids' line reads as one clean crease, not a row of steps
    front = [v for v in bm.verts if (v.co - HEAD_C).dot(HF) > 0.4 * HEAD_R]
    for _ in range(3): bmesh.ops.smooth_vert(bm, verts=front, factor=0.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    o = obj_from_bm(name, bm, [], smooth=True)
    return o
parts.append(human_head("d_head"))
for k, (ef, es, eu) in enumerate(EYES):
    at = HEAD_C + (HF * (ef - 0.165) + HS * es + HU * eu) * HEAD_R
    look = HF * 0.085 * HEAD_R
    for nm, r_, off, sq in ():                            # no separate eyeballs: they're carved into the head
        bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=24, v_segments=16, radius=r_ * HEAD_R)
        bmesh.ops.scale(bm, vec=(sq, 1.15, 0.62), verts=bm.verts)          # almond-wide, low
        bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=Matrix.Rotation(-HEAD_TILT, 3, "Y"), verts=bm.verts)
        bmesh.ops.translate(bm, vec=at + look * off, verts=bm.verts)
        parts.append(obj_from_bm(f"{nm}{k}", bm, [], smooth=True))
# a little anime nose: a small wedge, a sharp ridge running down to a pointed tip, flat underneath
NOSE = [(0.86, 0.0, -0.02),      # top of the bridge, between the eyes
        (0.84, 0.075, -0.33),    # nostril corners
        (0.84, -0.075, -0.33),
        (1.03, 0.0, -0.31),      # the tip
        (0.74, 0.0, -0.18)]      # inside the face, to close it
bm = bmesh.new()
nv = [bm.verts.new(HEAD_C + (HF * f + HS * s_ + HU * u) * HEAD_R) for f, s_, u in NOSE]
for a_, b_, c_ in ((0, 3, 1), (0, 2, 3), (1, 3, 2), (0, 1, 4), (0, 4, 2), (1, 2, 4)):
    bm.faces.new((nv[a_], nv[b_], nv[c_]))
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
parts.append(obj_from_bm("d_nose", bm, [], smooth=False))
EAR_F, EAR_U = 0.20, -0.12                                    # where the ears sit, in head radii
# ears: stylised flat ovals on the sides of the head, a little behind the middle, leaning back with the head
for k, side in enumerate((1, -1)):
    bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=20, v_segments=14, radius=HEAD_R)
    bmesh.ops.scale(bm, vec=(0.11, 0.10, 0.22), verts=bm.verts)          # (forward, out, up) in the head's frame
    for v in bm.verts:                                   # a rounded rim with a shallow bowl in it, so it stands out
        if v.co.y > 0:
            r2 = (v.co.x / (0.11 * HEAD_R)) ** 2 + (v.co.z / (0.22 * HEAD_R)) ** 2
            v.co.y *= 0.55 + 0.45 * min(1.0, r2 * 1.6)
    bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=Matrix.Rotation(math.radians(-15), 3, "Y"), verts=bm.verts)
    basis = Matrix((HF, HS, HU)).transposed()
    bmesh.ops.transform(bm, matrix=Matrix.Translation(HEAD_C + (HF * EAR_F + HS * side * 0.78 + HU * EAR_U) * HEAD_R) @ basis.to_4x4(), verts=bm.verts)
    parts.append(obj_from_bm(f"d_ear{k}", bm, [], smooth=True))
BUN = (128, 100 + NECK_DROP)
parts.append(ball("d_bun", *BUN, 0, 9))
# the ribbon round the base of the bun (a pale band in the sprite)
def ribbon(name):
    bun, head = to3d(*BUN, 0), HEAD_C
    axis = (head - bun).normalized()
    at = bun + axis * 9 * S * 0.5
    bm = bmesh.new()
    Rr, rr, NU, NV = 9 * S * 0.9, 9 * S * 0.2, 96, 16
    for i in range(NU):
        a = 2 * math.pi * i / NU
        for j in range(NV):
            b = 2 * math.pi * j / NV
            # a scrunchie: a fat round tube of cloth, gathered into puffs and creases all the way round
            puff = 1.55 + 0.35 * math.sin(11 * a) + 0.12 * math.sin(23 * a + 3 * b)
            tr = rr * puff * (1 + 0.08 * math.cos(2 * b + 7 * a))
            bm.verts.new(((Rr + tr * math.cos(b)) * math.cos(a), (Rr + tr * math.cos(b)) * math.sin(a), tr * 1.1 * math.sin(b)))
    bm.verts.ensure_lookup_table()
    for i in range(NU):
        for j in range(NV):
            q = lambda ii, jj: bm.verts[(ii % NU) * NV + jj % NV]
            bm.faces.new((q(i, j), q(i, j + 1), q(i + 1, j + 1), q(i + 1, j)))
    rot = Vector((0, 0, 1)).rotation_difference(axis).to_matrix().to_4x4()
    bmesh.ops.transform(bm, matrix=Matrix.Translation(at) @ rot, verts=bm.verts)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return obj_from_bm(name, bm, [], smooth=True)
parts.append(ribbon("d_ribbon"))
# shoulders, so the arms grow out of the body
parts.append(ball("d_shoulder_a", 94, 143, 11, 8.5))
parts.append(ball("d_shoulder_b", 110, 145, -11, 8.5))
# the raised arm on the near side, the outstretched one on the far side
parts.append(limb("d_arm_up", [(92, 142), (74, 88), (63, 36), (58, 8)], 13, 9, rmax=6.5, reach=3, passes=8))
parts.append(limb("d_arm_out", [(114, 146), (172, 128), (232, 112), (252, 103)], -13, -9, rmax=7.5))
# the standing leg, and the one raised behind in arabesque
# the pelvis and her bottom (under the tutu, behind: her back is toward +x in the drawing's pixels), the legs grow
# out of them
parts.append(ball("d_pelvis", 104, 206, 0, 13.5, sy=1.35, sz=0.85))
parts.append(ball("d_bum_a", 113, 214, 7, 9.5, sx=1.0, sy=0.95, sz=1.05))
parts.append(ball("d_bum_b", 113, 214, -7, 9.5, sx=1.0, sy=0.95, sz=1.05))
parts.append(limb("d_leg_stand", [(102, 207), (106, 300), (108, 386), (108, 423)], 7, 4, rmax=14))
parts.append(limb("d_leg_up", [(110, 210), (205, 222), (285, 216), (323, 214)], -8, -4, rmax=13))

# the tutu: a full round disc of stiff layered net round her hips, its edge cut in points, tilted as drawn
TUTU_C = (102, 198)                                         # its middle, in the drawing
TUTU_TILT = Matrix.Rotation(-math.atan2(205 - 182, 205), 3, "Y")   # the drawn disc rises toward her back
TUTU_O = to3d(*TUTU_C, 0)
M["tutu"] = mat("tutu", (230, 225, 225))                    # a marker: these faces get the tutu's own mapping
PLEAT_H = 4.0                                               # pixels, at the edge
def tutu(name, R, h_top, h_bot, lift, points=26):
    bm = bmesh.new()
    NR, NA = 12, 26 * 8
    centre = TUTU_O + Vector((0, 0, lift * S))
    rot = TUTU_TILT
    def ring(z_of, r_of):
        out = []
        for a in range(NA):
            th = 2 * math.pi * a / NA
            ragged = 1 + 0.07 * abs(math.sin(points * th / 2))   # points along the edge
            # pleats: the net folds up and down in radial ridges that grow toward the edge
            pleat = lambda f: PLEAT_H * S * f ** 1.3 * math.sin(points * th)
            out.append([centre + rot @ Vector((r * ragged * math.cos(th), r * ragged * math.sin(th), z_of(r / (R * S)) + pleat(r / (R * S)))) for r in r_of])
        return out
    radii = [R * S * (k + 1) / NR for k in range(NR)]
    top = ring(lambda f: h_top * S * (1 - f ** 1.6), radii)
    bot = ring(lambda f: -h_bot * S * (1 - f ** 1.6), radii)
    V = lambda co: bm.verts.new(co)
    T = [[V(c) for c in col] for col in top]; B = [[V(c) for c in col] for col in bot]
    ct = V(centre + rot @ Vector((0, 0, h_top * S))); cb = V(centre + rot @ Vector((0, 0, -h_bot * S)))
    for a in range(NA):
        b = (a + 1) % NA
        bm.faces.new((ct, T[a][0], T[b][0])); bm.faces.new((cb, B[b][0], B[a][0]))
        for k in range(NR - 1):
            bm.faces.new((T[a][k], T[a][k + 1], T[b][k + 1], T[b][k]))
            bm.faces.new((B[a][k], B[b][k], B[b][k + 1], B[a][k + 1]))
        bm.faces.new((T[a][-1], B[a][-1], B[b][-1], T[b][-1]))   # the rim
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return obj_from_bm(name, bm, [M["tutu"]], smooth=True)
parts.append(tutu("d_tutu", 104, 9, 7, 0))
parts.append(tutu("d_tutu_top", 86, 5, 3, 5, points=20))

# The body as one: torso, neck, shoulders, arms, hips and legs fused into a single surface, then the creases where
# they met rounded off (shoulders into arms, armpits, hips into legs), as on a person, and thinned back to a
# sensible size. The head, its features and the tutu stay separate pieces.
BODY = {"d_torso", "d_neck", "d_shoulder_a", "d_shoulder_b", "d_arm_up", "d_arm_out", "d_pelvis", "d_bum_a", "d_bum_b",
        "d_leg_stand", "d_leg_up"}
body_parts = [o for o in parts if o.name in BODY]
rest = [o for o in parts if o.name not in BODY]
bpy.ops.object.select_all(action="DESELECT")
for o in body_parts: o.select_set(True)
bpy.context.view_layer.objects.active = body_parts[0]
bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
bpy.ops.object.join()
body = bpy.context.view_layer.objects.active; body.name = "d_body"
rm = body.modifiers.new("fuse", "REMESH"); rm.mode = "VOXEL"; rm.voxel_size = 0.0005; rm.use_smooth_shade = True
ls = body.modifiers.new("round", "LAPLACIANSMOOTH"); ls.lambda_factor = 1.2; ls.iterations = 8; ls.use_volume_preserve = True
dc = body.modifiers.new("thin", "DECIMATE"); dc.ratio = 0.22
dg = bpy.context.evaluated_depsgraph_get()
fused = bpy.data.meshes.new_from_object(body.evaluated_get(dg))
body.modifiers.clear(); old = body.data; body.data = fused; bpy.data.meshes.remove(old)
# the head is built fine (for the eyes' pointed corners); thin it where it's smooth, keeping the carving
head = bpy.data.objects["d_head"]
dc = head.modifiers.new("thin", "DECIMATE"); dc.ratio = 0.22
dg = bpy.context.evaluated_depsgraph_get()
thin = bpy.data.meshes.new_from_object(head.evaluated_get(dg))
head.modifiers.clear(); old = head.data; head.data = thin; bpy.data.meshes.remove(old)
print("head faces", len(thin.polygons))
for p_ in body.data.polygons: p_.use_smooth = True
print("body faces", len(body.data.polygons))
parts = rest + [body]
for mk_ in ("headmark", "eyemark", "irismark"): M[mk_] = mat(mk_, (220, 210, 210))   # markers, painted below
for o in parts:
    mk = "headmark" if o.name in HEAD else "eyemark" if o.name.startswith("d_eye") else "irismark" if o.name.startswith("d_iris") else None
    if mk: o.data.materials.clear(); o.data.materials.append(M[mk])
# one mesh, the drawing projected on it from the front
bpy.ops.object.select_all(action="DESELECT")
for o in parts: o.select_set(True)
bpy.context.view_layer.objects.active = parts[0]
bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
bpy.ops.object.join()
dancer = bpy.context.view_layer.objects.active; dancer.name = "theresia_dancer"
# Her paint, redrawn as the sprite paints her: a pale statue, dry-brushed with dusky smears of old blood, black hair.
# Painted by Blender into a texture of its own (baked through her own unwrapped surface, so nothing stretches):
# smears from 3D noise (big ragged patches, streaked a little downward, with a brushy grain), the hairline and eyes
# from values set on her vertices, so their edges run smoothly.
from mathutils import noise
marks = {i: m.name for i, m in enumerate(dancer.data.materials) if m}
me_d = dancer.data
part_of_vert = {}
for poly in me_d.polygons:
    mk = marks.get(poly.material_index, "")
    for v in poly.vertices: part_of_vert[v] = mk
FACE_DIR = Vector((0.92, 0, -0.38)).normalized()               # where her face points, in the head's frame
def hair_field(co):
    """> 0 is hair. The face is one smooth oval round the front of the head, cut straight across by the bangs;
    under the chin is neck, not hair."""
    q = co - HEAD_C
    a_, u_, s_ = q.dot(HF) / HEAD_R, q.dot(HU) / HEAD_R, q.dot(HS) / HEAD_R
    d = Vector((a_, s_ * 1.15, u_)).normalized()               # a little narrower across than up and down
    ang = math.acos(max(-1.0, min(1.0, d.dot(FACE_DIR))))
    # outside the oval: hair; at the ears' height the face reaches back to meet them (no hair between face and ear)
    face_edge = ang - math.radians(62 + 12 * math.exp(-((u_ - EAR_U) / 0.2) ** 2))
    bangs = u_ - 0.42                                           # above the bangs: hair
    skin = face_edge                                            # the ears are bare skin themselves, set in the hair
    return min(max(skin * 1.6, bangs), u_ + 0.75)
hair_a = me_d.attributes.new("hair", "FLOAT", "POINT"); eye_a = me_d.attributes.new("eye", "FLOAT", "POINT")
for v in me_d.vertices:
    mk = part_of_vert.get(v.index, "")
    hair_a.data[v.index].value = min(max(0.5 + hair_field(v.co) * 2.0, 0), 1) if mk.startswith("headmark") else 0.0
    eye_a.data[v.index].value = 0.5 if mk.startswith("eyemark") else 1.0 if mk.startswith("irismark") else 0.0

# unwrap her
bpy.ops.object.select_all(action="DESELECT"); dancer.select_set(True); bpy.context.view_layer.objects.active = dancer
bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=0.004)
bpy.ops.object.mode_set(mode="OBJECT")
# the tutu's big discs would take most of the texture: give them a third of their share, so she gets the detail
uvl_ = me_d.uv_layers.active
tutu_mi = {i for i, n in marks.items() if n.startswith("tutu")}
for poly in me_d.polygons:
    if poly.material_index in tutu_mi:
        for li in poly.loop_indices: uvl_.data[li].uv *= 0.58
bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
bpy.ops.uv.select_all(action="SELECT")
bpy.ops.uv.pack_islands(rotate=True, margin=0.004)
bpy.ops.object.mode_set(mode="OBJECT")

TEX = 1024
paint_img = bpy.data.images.new("theresia_paint", TEX, TEX)
bake = bpy.data.materials.new("paint_bake"); bake.use_nodes = True
nt = bake.node_tree; N = nt.nodes; Lk = nt.links.new
for n in list(N): N.remove(n)
out = N.new("ShaderNodeOutputMaterial"); em = N.new("ShaderNodeEmission"); Lk(em.outputs[0], out.inputs["Surface"])
geo = N.new("ShaderNodeNewGeometry")
def noise_node(vec, scale, detail, rough, distort=0.0):
    n = N.new("ShaderNodeTexNoise"); n.inputs["Scale"].default_value = scale; n.inputs["Detail"].default_value = detail
    n.inputs["Roughness"].default_value = rough; n.inputs["Distortion"].default_value = distort
    Lk(vec, n.inputs["Vector"]); return n
def scaled(vec, sx, sy, sz):
    m = N.new("ShaderNodeVectorMath"); m.operation = "MULTIPLY"; m.inputs[1].default_value = (sx, sy, sz); Lk(vec, m.inputs[0]); return m.outputs[0]
def math_node(op, a, b=None, val=None):
    m = N.new("ShaderNodeMath"); m.operation = op
    if isinstance(a, float): m.inputs[0].default_value = a
    else: Lk(a, m.inputs[0])
    if b is not None: Lk(b, m.inputs[1])
    elif val is not None: m.inputs[1].default_value = val
    return m.outputs[0]
pos = geo.outputs["Position"]
smear = noise_node(pos, 26, 7, 0.62, 0.4)                        # the big ragged patches
streak = noise_node(scaled(pos, 1, 1, 0.3), 40, 6, 0.7, 0.2)      # drawn downward, like dragged paint
grain = noise_node(scaled(pos, 1, 1, 0.5), 420, 3, 0.8)           # the dry brush's grain
v = math_node("ADD", math_node("MULTIPLY", smear.outputs["Fac"], val=0.62), math_node("MULTIPLY", streak.outputs["Fac"], val=0.38))
v = math_node("ADD", v, math_node("MULTIPLY", math_node("SUBTRACT", grain.outputs["Fac"], val=0.5), val=0.22))
ramp = N.new("ShaderNodeValToRGB"); Lk(v, ramp.inputs["Fac"])
def lin(c): return tuple(((x / 255) / 12.92 if x / 255 <= 0.04045 else ((x / 255 + 0.055) / 1.055) ** 2.4) for x in c) + (1,)
cr = ramp.color_ramp; cr.interpolation = "LINEAR"
stops = [(0.0, (168, 165, 166)), (0.44, (156, 152, 154)), (0.50, (148, 144, 146)),     # the pale statue: the sprite's grey
         (0.53, (126, 108, 112)), (0.58, (104, 84, 89)), (0.68, (88, 66, 72)), (1.0, (72, 50, 56))]   # the smears
cr.elements[0].position, cr.elements[0].color = stops[0][0], lin(stops[0][1])
cr.elements[1].position, cr.elements[1].color = stops[-1][0], lin(stops[-1][1])
for pos_, col in stops[1:-1]:
    e = cr.elements.new(pos_); e.color = lin(col)
def attr(name):
    a = N.new("ShaderNodeAttribute"); a.attribute_name = name; return a.outputs["Fac"]
def mix_to(base, col, fac_socket, lo, hi):
    """base -> col as fac goes lo -> hi (a crisp, smooth edge)."""
    mr = N.new("ShaderNodeMapRange"); mr.inputs["From Min"].default_value = lo; mr.inputs["From Max"].default_value = hi
    mr.clamp = True; Lk(fac_socket, mr.inputs["Value"])
    mx = N.new("ShaderNodeMix"); mx.data_type = "RGBA"
    Lk(mr.outputs["Result"], mx.inputs["Factor"]); Lk(base, mx.inputs["A"]); mx.inputs["B"].default_value = lin(col)
    return mx.outputs["Result"]
col = ramp.outputs["Color"]
col = mix_to(col, (8, 6, 6), attr("hair"), 0.46, 0.54)               # her hair: black
Lk(col, em.inputs["Color"])
tex = N.new("ShaderNodeTexImage"); tex.image = paint_img; N.active = tex; tex.select = True
me_d.materials.clear(); me_d.materials.append(bake)
for poly in me_d.polygons: poly.material_index = 0

sc.render.engine = "CYCLES"; sc.cycles.samples = 1; sc.cycles.device = "CPU"
sc.render.bake.margin = 6
bpy.ops.object.bake(type="EMIT")
paint_img.filepath_raw = os.path.join(SRC, "paint.png"); paint_img.file_format = "PNG"; paint_img.save()

# for the game (and the previews): just the painted texture
paint = bpy.data.materials.new("paint"); paint.use_nodes = True
pb = paint.node_tree.nodes.get("Principled BSDF"); pt = paint.node_tree.nodes.new("ShaderNodeTexImage")
pt.image = paint_img; pt.interpolation = "Linear"
paint.node_tree.links.new(pt.outputs["Color"], pb.inputs["Base Color"]); pb.inputs["Roughness"].default_value = 0.8
me_d.materials.clear(); me_d.materials.append(paint)
for poly in me_d.polygons: poly.material_index = 0; poly.use_smooth = True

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
shot("theresia_dancer.png", (-0.35, 0.55, 0.42), (0, 0, 0.33), 60)
shot("theresia_dancer_top.png", (0.15, 0.25, 0.8), (0, 0, 0.32), 60)
shot("theresia_face.png", (0.2, -0.2, 0.44), (0.008, 0, 0.42), 80)
shot("theresia_face_front.png", (0.3, 0.02, 0.5), (0.008, 0, 0.425), 90)

bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "theresia.blend"))
print("done", "dancer verts", len(dancer.data.vertices))
