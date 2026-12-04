"""T-09-94 You Must Be Happy: the machine, a booth you stand in, shaped and painted from its own Lob Corp sprite
(docs/ref/happy_body.png, docs/ref/happy_paint.png: tools/prep_happy_body.py). Top: a squat half-dome, flat
underneath, hung from a short column with a flared collar and a rail each side; coil springs with ball tips stand out
round it, cables run from the collar down over it, and the screen's riveted frame juts from its front. Bottom: the low
riveted box it stands on, with steps up at the front. Between them, a waisted ring of thin rods (the user's own
design), open at the front to step in.

blender -b --factory-startup -P blender_happy.py
Writes docs/preview/happy*.png and docs/preview/happy.blend, with one root for the exporter (export with "keep"):
  Happy   the machine (origin: the floor, under its middle)
Blender: z up, the screen faces -y. Prints SCREEN: the window's centre, size and tilt, for Plugin/YouMustBeHappy.cs
(Unity: x, z, y of these).
"""
import bpy, bmesh, math, os
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "..", "docs", "preview")
REF = os.path.join(HERE, "..", "docs", "ref")
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
sc = bpy.context.scene

# ---------------------------------------------------------------- the sprite (skeleton px, y up) and its paint
BODY_CX, BODY_CY, BW, BH = 0.53, 399.22, 479, 822          # tools/prep_happy_body.py
DOME_Y0, BOX_Y0, BOX_Y1, PS = 380, -15, 95, 2
PAINT = bpy.data.images.load(os.path.join(REF, "happy_paint.png"))
PW, PH = PAINT.size
DOME_ROWS = round(BODY_CY + BH / 2 - DOME_Y0)
def uv_of(sx, sy):
    """sprite (skeleton px) -> the paint's UV"""
    c = (sx - BODY_CX + BW / 2) * PS
    r = BODY_CY + BH / 2 - sy
    row = r * PS if sy >= DOME_Y0 else (DOME_ROWS + r - round(BODY_CY + BH / 2 - BOX_Y1)) * PS
    return (c / PW, 1 - row / PH)

# the sprite's measures (px), and the metres they become
S_DOME, S_HOLE, S_FRAME = (410, 530), (-41, 37, 430, 477), (-57, 54, 418, 490)
S_BOX = (-149, 148, 7.5, 77.5)
R, H_DOME = 0.62, 0.42                 # the dome's radius and height (the sprite's 148 x 120 px, a little squatter)
SX = R / 148                           # metres per sprite px, across
FLOOR_TOP, ROOF = 0.16, 1.84           # the box's top; the dome's underside (YouMustBeHappy.RoofBottom)
BAND = 0.05                            # the dark band under the dome's curve
Z_DOME = ROOF + BAND
SZ = H_DOME / (S_DOME[1] - S_DOME[0])  # metres per sprite px, up the dome
BOX_W, BOX_D = 1.25, 1.1

def srgb(r, g, b):
    f = lambda v: (v / 255) / 12.92 if v / 255 <= 0.04045 else ((v / 255 + 0.055) / 1.055) ** 2.4
    return (f(r), f(g), f(b), 1)
def mat(name, rgb, rough=0.5, metal=0.6):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = srgb(*rgb); b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal; m.diffuse_color = srgb(*rgb)
    return m
def link(o): sc.collection.objects.link(o); return o
# the sprite's own greys
steel = mat("steel", (92, 86, 86), 0.55); dark = mat("dark", (44, 42, 44), 0.6); light = mat("light", (150, 146, 144), 0.45)
black = mat("black", (16, 15, 16), 0.7, 0.0)
paint = bpy.data.materials.new("paint"); paint.use_nodes = True
tx = paint.node_tree.nodes.new("ShaderNodeTexImage"); tx.image = PAINT
pb = paint.node_tree.nodes["Principled BSDF"]; pb.inputs["Metallic"].default_value = 0.45; pb.inputs["Roughness"].default_value = 0.55
paint.node_tree.links.new(tx.outputs["Color"], pb.inputs["Base Color"])

parts = []
def finish(name, bm, mats, smooth=None):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    for m in mats: me.materials.append(m)
    for p in me.polygons: p.use_smooth = smooth(p) if smooth else False
    o = link(bpy.data.objects.new(name, me)); parts.append(o); return o
def painted(bm, f, sprite_at, other=1):
    """faces where sprite_at(point, normal) gives sprite px take the paint; None leaves them material `other`"""
    uv = bm.loops.layers.uv.verify()
    for face in bm.faces:
        n = face.normal
        at = [sprite_at(l.vert.co, n) for l in face.loops]
        if any(a is None for a in at): face.material_index = other; continue
        face.material_index = 0
        for l, a in zip(face.loops, at): l[uv].uv = uv_of(*a)

# ---------------------------------------------------------------- the dome
SEG = 64
def dome_profile():
    """(r, z) from the middle of its underside, out, up its band, and over its curve to the collar"""
    pts = [(0.0, ROOF), (R - 0.02, ROOF), (R, ROOF + 0.015), (R, Z_DOME)]
    for i in range(1, 25):
        t = math.radians(90 * i / 24)
        r, z = R * math.cos(t), Z_DOME + H_DOME * math.sin(t)
        if r < 0.11: pts.append((0.11, z)); break
        pts.append((r, z))
    pts.append((0.0, pts[-1][1]))
    return pts
bm = bmesh.new()
prof = dome_profile()
rings = []
for r, z in prof:
    if r == 0: rings.append([bm.verts.new((0, 0, z))]); continue
    rings.append([bm.verts.new((r * math.cos(2 * math.pi * k / SEG), r * math.sin(2 * math.pi * k / SEG), z)) for k in range(SEG)])
for a, b in zip(rings, rings[1:]):
    if len(a) == 1: [bm.faces.new((a[0], b[(k + 1) % SEG], b[k])) for k in range(SEG)]
    elif len(b) == 1: [bm.faces.new((a[k], a[(k + 1) % SEG], b[0])) for k in range(SEG)]
    else: [bm.faces.new((a[k], a[(k + 1) % SEG], b[(k + 1) % SEG], b[k])) for k in range(SEG)]
bm.normal_update()
def dome_at(p, n):
    sx = max(-150, min(150, p.x / SX))
    if n.z < -0.9: return (sx, 400)                                       # its underside: the dark band
    if p.z <= Z_DOME: return (sx, 395 + (p.z - ROOF) / BAND * 15)
    return (sx, S_DOME[0] + (p.z - Z_DOME) / SZ)
painted(bm, None, dome_at)
finish("dome", bm, [paint, dark], smooth=lambda p: abs(p.normal.z) < 0.97)

# the screen's frame, jutting from the dome's front, its face leaning back a little with the dome
TILT = math.radians(18)
fz0 = Z_DOME + (S_FRAME[2] - S_DOME[0]) * SZ
fh = (S_FRAME[3] - S_FRAME[2]) * SZ                   # its height
fx0, fx1 = S_FRAME[0] * SX, S_FRAME[1] * SX
FRONT = R + 0.012
def face_y(z): return -(FRONT - (z - fz0) * math.tan(TILT))
bm = bmesh.new()
vs = []
for z in (fz0, fz0 + fh):
    for x in (fx0, fx1):
        vs.append((x, face_y(z), z))
back = [(x, 0.0, z) for x, _, z in vs]
v = [bm.verts.new(c) for c in vs + back]
for q in ((0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)): bm.faces.new([v[i] for i in q])
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
def frame_at(p, n):
    if n.y > -0.8: return None
    return (p.x / SX, S_FRAME[2] + (p.z - fz0) / fh * (S_FRAME[3] - S_FRAME[2]))
painted(bm, None, frame_at, other=1)
finish("frame", bm, [paint, steel])
hx = ((S_HOLE[0] + S_HOLE[1]) / 2) * SX
hz = fz0 + ((S_HOLE[2] + S_HOLE[3]) / 2 - S_FRAME[2]) / (S_FRAME[3] - S_FRAME[2]) * fh
print("SCREEN centre (blender x,y,z)", round(hx, 4), round(face_y(hz) - 0.004, 4), round(hz, 4),
      "w", round((S_HOLE[1] - S_HOLE[0]) * SX, 4), "h", round((S_HOLE[3] - S_HOLE[2]) * SZ / math.cos(TILT), 4), "tilt", 18)

# the collar and column above it, with a rail each side
TOP_Z = prof[-1][1]
def lathe(name, prof_, at, seg=32, mats=(paint, steel)):
    bm = bmesh.new(); rings = []
    for r, z in prof_:
        rings.append([bm.verts.new((r * math.cos(2 * math.pi * k / seg), r * math.sin(2 * math.pi * k / seg), z)) for k in range(seg)])
    for a, b in zip(rings, rings[1:]): [bm.faces.new((a[k], a[(k + 1) % seg], b[(k + 1) % seg], b[k])) for k in range(seg)]
    bm.faces.new(rings[-1]); bm.normal_update()
    painted(bm, None, at)
    return finish(name, bm, list(mats), smooth=lambda p: abs(p.normal.z) < 0.9)
C0 = TOP_Z - 0.03
lathe("collar", [(0.15, C0), (0.15, C0 + 0.03), (0.11, C0 + 0.08), (0.085, C0 + 0.1)],
      lambda p, n: (p.x / SX, 535 + (p.z - C0) / 0.1 * 25))
COL_W, COL0, COL1 = 0.15, C0 + 0.1, C0 + 0.36
bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1)
bmesh.ops.scale(bm, vec=(COL_W, COL_W, COL1 - COL0), verts=bm.verts); bmesh.ops.translate(bm, vec=(0, 0, (COL0 + COL1) / 2), verts=bm.verts)
bm.normal_update()
def column_at(p, n):
    if abs(n.z) > 0.9: return (0, 600)
    across = p.x if abs(n.y) > 0.5 else p.y
    return (across / SX, 560 + (p.z - COL0) / (COL1 - COL0) * 70)
painted(bm, None, column_at)
finish("column", bm, [paint, dark])
def tube(name, pts, r, m, seg=8):
    bm = bmesh.new(); rings = []
    for i, p in enumerate(pts):
        t = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        ref = Vector((1, 0, 0)) if abs(t.x) < 0.9 else Vector((0, 1, 0))
        a = t.cross(ref).normalized(); b = t.cross(a)
        rings.append([bm.verts.new(p + (a * math.cos(2 * math.pi * k / seg) + b * math.sin(2 * math.pi * k / seg)) * r) for k in range(seg)])
    for i in range(len(rings) - 1):
        for k in range(seg): bm.faces.new((rings[i][k], rings[i][(k + 1) % seg], rings[i + 1][(k + 1) % seg], rings[i + 1][k]))
    return finish(name, bm, [m], smooth=lambda p: True)
def block(name, c, size, m):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1)
    bmesh.ops.scale(bm, vec=size, verts=bm.verts); bmesh.ops.translate(bm, vec=c, verts=bm.verts)
    return finish(name, bm, [m])
for sgn in (-1, 1):
    x = sgn * 0.19
    tube("rail", [Vector((x, 0, C0 + 0.06)), Vector((x, 0, COL1 + 0.02))], 0.007, dark)
    for z in (COL0 + 0.05, COL0 + 0.19):
        block("rail_bracket", (sgn * 0.13, 0, z), (0.12, 0.016, 0.02), dark)
        block("rail_clip", (x, 0, z), (0.02, 0.02, 0.035), steel)

# cables from the collar down over the dome to its rim
def on_dome(az, h, out=0.012):
    t = math.asin(max(0, min(1, h / H_DOME)))
    r = R * math.cos(t) + out
    return Vector((r * math.cos(az), r * math.sin(az), Z_DOME + H_DOME * math.sin(t) + out * math.sin(t)))
for deg in (0, 180, 130, 50):
    az = math.radians(deg)
    pts = [Vector((0.12 * math.cos(az), 0.12 * math.sin(az), C0 + 0.02))]
    pts += [on_dome(az, H_DOME * (1 - i / 14) ** 1.2) for i in range(1, 15)]
    pts += [Vector(((R + 0.012) * math.cos(az), (R + 0.012) * math.sin(az), ROOF + 0.02))]
    tube("cable", pts, 0.009, black)

# coil springs with a ball on the end, standing out of the dome
def spring(az, h, up):
    base = on_dome(az, h, 0.0)
    out = Vector((math.cos(az), math.sin(az), 0)) * math.cos(up) + Vector((0, 0, 1)) * math.sin(up)
    a = out.cross(Vector((0, 0, 1))).normalized(); b = out.cross(a)
    # its mount: a short dark cone
    bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=True, segments=12, radius1=0.035, radius2=0.018, depth=0.05)
    bmesh.ops.transform(bm, matrix=Matrix.Translation(base + out * 0.02) @ out.to_track_quat("Z", "Y").to_matrix().to_4x4(), verts=bm.verts)
    finish("spring_mount", bm, [dark], smooth=lambda p: True)
    L, turns, cr = 0.17, 8, 0.016
    pts = [base + out * (0.04 + L * i / (turns * 10)) + (a * math.cos(2 * math.pi * i / 10) + b * math.sin(2 * math.pi * i / 10)) * cr
           for i in range(turns * 10 + 1)]
    tube("spring", pts, 0.0035, light, seg=6)
    bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=12, v_segments=8, radius=0.024)
    bmesh.ops.translate(bm, vec=base + out * (0.04 + L + 0.02), verts=bm.verts)
    finish("spring_ball", bm, [black], smooth=lambda p: True)
for deg in (45, 135, 225, 315): spring(math.radians(deg), 0.05, math.radians(12))
for deg in (0, 90, 180): spring(math.radians(deg), 0.27, math.radians(42))

# ---------------------------------------------------------------- the box it stands on
bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1)
bmesh.ops.scale(bm, vec=(BOX_W, BOX_D, FLOOR_TOP), verts=bm.verts); bmesh.ops.translate(bm, vec=(0, 0, FLOOR_TOP / 2), verts=bm.verts)
bmesh.ops.bevel(bm, geom=list(bm.edges), offset=0.012, segments=2, affect="EDGES")
bm.normal_update()
def box_at(p, n):
    if abs(n.z) > 0.7: return None
    across = p.x / (BOX_W / 2) if abs(n.y) >= abs(n.x) else p.y / (BOX_D / 2)
    return ((S_BOX[0] + S_BOX[1]) / 2 + across * (S_BOX[1] - S_BOX[0]) / 2, S_BOX[2] + p.z / FLOOR_TOP * (S_BOX[3] - S_BOX[2]))
painted(bm, None, box_at, other=1)
finish("box", bm, [paint, dark])
# a lighter plate let into its top, where you stand
bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=True, segments=48, radius1=0.47, radius2=0.47, depth=0.008)
bmesh.ops.translate(bm, vec=(0, 0, FLOOR_TOP + 0.002), verts=bm.verts)
finish("plate", bm, [steel])
for k in range(16):
    a = 2 * math.pi * k / 16
    bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=8, v_segments=5, radius=0.012)
    bmesh.ops.translate(bm, vec=(0.5 * math.cos(a), 0.5 * math.sin(a), FLOOR_TOP + 0.004), verts=bm.verts)
    finish("rivet", bm, [dark], smooth=lambda p: True)
# its steps (the sprite's, at one end), here up into the way in
block("step", (0, -BOX_D / 2 - 0.05, 0.105 / 2), (0.5, 0.1, 0.105), steel)
block("step", (0, -BOX_D / 2 - 0.15, 0.053 / 2), (0.5, 0.1, 0.053), dark)

# ---------------------------------------------------------------- the rods: a waisted ring, box to dome, open at the front
for k in range(10):
    a = 2 * math.pi * (k + 0.5) / 10 - math.pi / 2
    if abs(math.atan2(math.sin(a + math.pi / 2), math.cos(a + math.pi / 2))) < 0.45: continue      # the way in
    pts = []
    for i in range(13):
        s = i / 12; z = FLOOR_TOP + (ROOF - FLOOR_TOP) * s
        r = 0.52 * (1 - 0.18 * math.sin(math.pi * s))
        pts.append(Vector((r * math.cos(a), r * math.sin(a), z)))
    tube("rod", pts, 0.011, light)

root = link(bpy.data.objects.new("Happy", None))
for o in parts: o.parent = root
print("TOP", round(COL1, 3))

# ---------------------------------------------------------------- previews
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (0.05, 0.05, 0.055, 1)
fl = bpy.data.meshes.new("floor"); fl.from_pydata([(-3, -3, 0), (3, -3, 0), (3, 3, 0), (-3, 3, 0)], [], [(0, 1, 2, 3)]); fl.materials.append(mat("floor", (90, 92, 96), 0.9, 0))
link(bpy.data.objects.new("floor", fl))
def light_(loc, energy, size=1.5):
    l = link(bpy.data.objects.new("l", bpy.data.lights.new("l", "AREA"))); l.data.energy = energy; l.data.size = size; l.location = loc
    l.rotation_euler = (Vector((0, 0, 1.0)) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
light_((-1.5, -3, 3), 900); light_((2.5, -1, 2), 300); light_((0.5, 2.5, 2.5), 250)
cam = link(bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))); sc.camera = cam
sc.render.engine = "BLENDER_EEVEE"
def shot(name, loc, target=(0, 0, 1.3), lens=35, w_=700, h_=900):
    sc.render.resolution_x, sc.render.resolution_y = w_, h_
    cam.location = loc; cam.data.lens = lens
    cam.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    sc.render.filepath = os.path.join(OUT, name + ".png"); bpy.ops.render.render(write_still=True)
shot("happy", (0, -5.0, 1.4))
shot("happy_angle", (-3.0, -3.6, 2.2))
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "happy.blend"))
