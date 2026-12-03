"""D-09-104 Backward Clock: a red-brown wooden cabinet, four nixie tubes along its top between two posts, a brass panel
of gears and a gauge across its front, and a crank on its right side. From the game's sprites (docs/ref/clock_*.png).

blender -b --factory-startup -P blender_backwardclock.py
Writes docs/preview/backwardclock*.png and docs/preview/backwardclock.blend, with roots for the exporter:
  BackwardClock       the cabinet (origin on the floor, centred)
  BackwardClockCrank  the crank (origin on its shaft where it leaves the side; it turns about Blender's x)
  BackwardClockTube   one glass tube (origin at its foot); the game stands four in their sockets
Blender: z up, the front looks along +y (the game's front, +z). Seen from the front, +x is on the viewer's left,
so the crank (on the viewer's right) is on -x.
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
def mat(name, rgb, rough=0.7, metal=0.0):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = srgb(*rgb); b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal; m.diffuse_color = srgb(*rgb)
    return m
M = {
    "wood": mat("wood", (88, 32, 22)), "wood_light": mat("wood_light", (110, 44, 28)), "wood_dark": mat("wood_dark", (48, 20, 14)),
    "groove": mat("groove", (40, 16, 12)), "black": mat("black", (22, 20, 20), 0.8),
    "brass": mat("brass", (178, 138, 66), 0.4, 0.7), "brass_dark": mat("brass_dark", (112, 82, 40), 0.5, 0.6),
    "metal": mat("metal", (70, 66, 62), 0.6, 0.5), "dial": mat("dial", (226, 212, 176), 0.6),
    "glass": mat("glass", (196, 202, 206), 0.15), "floor": mat("floor", (70, 72, 76), 0.9),
}
def link(o): sc.collection.objects.link(o); return o
def obj_from_bm(name, bm, mats):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    for m in mats: me.materials.append(m)
    return link(bpy.data.objects.new(name, me))

parts = []
def box(name, c, s, m, bevel=0.004, keep=True):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1)
    bmesh.ops.scale(bm, vec=s, verts=bm.verts); bmesh.ops.translate(bm, vec=c, verts=bm.verts)
    o = obj_from_bm(name, bm, [M[m]])
    if bevel: bv = o.modifiers.new("b", "BEVEL"); bv.width = bevel; bv.segments = 1
    if keep: parts.append(o)
    return o
def cyl(name, c, r, h, m, axis="Z", seg=24, keep=True, r2=None):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r, radius2=r if r2 is None else r2, depth=h)
    if axis == "X": bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=Matrix.Rotation(math.pi / 2, 3, "Y"), verts=bm.verts)
    if axis == "Y": bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=Matrix.Rotation(math.pi / 2, 3, "X"), verts=bm.verts)
    bmesh.ops.translate(bm, vec=c, verts=bm.verts)
    o = obj_from_bm(name, bm, [M[m]])
    if keep: parts.append(o)
    return o
def gear(name, c, ro, teeth, th, m, hole=0.3, keep=True):
    """a flat gear facing the front (+y)"""
    bm = bmesh.new(); ri = ro * 0.82; rh = ro * hole
    pts = []
    for k in range(teeth * 4):
        a = 2 * math.pi * k / (teeth * 4)
        r = ro if (k % 4) in (1, 2) else ri
        pts.append((math.cos(a) * r, math.sin(a) * r))
    n = len(pts)
    of = [bm.verts.new((x, th / 2, z)) for x, z in pts]; ob = [bm.verts.new((x, -th / 2, z)) for x, z in pts]
    hf = [bm.verts.new((math.cos(2 * math.pi * k / n) * rh, th / 2, math.sin(2 * math.pi * k / n) * rh)) for k in range(n)]
    hb = [bm.verts.new((v.co.x, -th / 2, v.co.z)) for v in hf]
    for k in range(n):
        j = (k + 1) % n
        bm.faces.new((of[k], ob[k], ob[j], of[j])); bm.faces.new((hf[k], hf[j], hb[j], hb[k]))
        bm.faces.new((of[k], of[j], hf[j], hf[k])); bm.faces.new((ob[k], hb[k], hb[j], ob[j]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.translate(bm, vec=c, verts=bm.verts)
    o = obj_from_bm(name, bm, [M[m]])
    if keep: parts.append(o)
    return o

W, D = 0.86, 0.38          # the lower cabinet
LOW = 0.40                 # its top
FRONT = D / 2
# ---------------------------------------------------------------- the lower cabinet
box("plinth", (0, 0, 0.02), (W + 0.06, D + 0.05, 0.04), "wood_dark")
box("cabinet", (0, 0, 0.04 + (LOW - 0.04) / 2), (W, D, LOW - 0.04), "wood", 0.006)
# planks: dark grooves across the front's upper band and down both sides
for z in (0.29, 0.335, 0.375):
    box(f"groove_f{z}", (0, FRONT + 0.001, z), (W - 0.04, 0.004, 0.006), "groove", 0)
for z in (0.10, 0.145, 0.19, 0.235, 0.29, 0.335, 0.375):
    for sx in (-1, 1): box(f"groove_s{sx}{z}", (sx * (W / 2 + 0.001), 0, z), (0.004, D - 0.04, 0.006), "groove", 0)
for sx in (-1, 1):
    for sy in (-1, 1):
        box(f"post_{sx}{sy}", (sx * (W / 2 - 0.005), sy * (D / 2 - 0.005), 0.22), (0.04, 0.04, 0.36), "wood_dark")
        cyl(f"stud_{sx}{sy}", (sx * (W / 2 - 0.005), sy * (D / 2 - 0.005), 0.405), 0.022, 0.012, "brass")
box("ledge", (0, 0, LOW + 0.012), (W + 0.04, D + 0.03, 0.024), "wood_dark")
# the brass panel across the front, its gears and gauge
PY = FRONT + 0.006
box("panel", (0, PY, 0.165), (0.74, 0.012, 0.19), "brass_dark", 0.003)
box("panel_rim_t", (0, PY + 0.006, 0.258), (0.76, 0.012, 0.012), "brass", 0.002)
box("panel_rim_b", (0, PY + 0.006, 0.072), (0.76, 0.012, 0.012), "brass", 0.002)
gear("gear_big", (-0.24, PY + 0.012, 0.165), 0.085, 16, 0.014, "brass")
cyl("gear_big_hub", (-0.24, PY + 0.02, 0.165), 0.02, 0.012, "brass_dark", "Y")
gear("gear_mid", (-0.10, PY + 0.010, 0.13), 0.055, 12, 0.012, "brass", 0.25)
gear("gear_small", (-0.05, PY + 0.014, 0.215), 0.035, 9, 0.010, "brass_dark", 0.25)
gear("gear_tiny", (0.05, PY + 0.010, 0.11), 0.03, 8, 0.010, "brass", 0.25)
# the gauge (viewer's left)
cyl("gauge_rim", (0.22, PY + 0.012, 0.165), 0.07, 0.016, "brass", "Y", 32)
cyl("gauge_face", (0.22, PY + 0.021, 0.165), 0.058, 0.004, "dial", "Y", 32)
for h in range(12):
    a = h / 12 * 2 * math.pi
    box(f"tick{h}", (0.22 + 0.048 * math.sin(a), PY + 0.024, 0.165 + 0.048 * math.cos(a)), (0.004, 0.002, 0.004), "black", 0)
needle = box("needle", (0.22, PY + 0.025, 0.165 + 0.02), (0.004, 0.002, 0.04), "black", 0)
needle.rotation_euler = (0, math.radians(-35), 0)
needle.location = Vector((0.22, 0, 0.165)) - Matrix.Rotation(math.radians(-35), 3, "Y") @ Vector((0.22, 0, 0.165)) + Vector()
# a lever and a couple of pipes on the panel's middle
box("lever", (0.08, PY + 0.014, 0.21), (0.012, 0.012, 0.06), "black", 0.003)
cyl("lever_knob", (0.08, PY + 0.018, 0.245), 0.012, 0.016, "brass_dark", "Y")
cyl("pipe_h", (0.02, PY + 0.012, 0.245), 0.008, 0.20, "brass", "X", 12)

# ---------------------------------------------------------------- the tube housing
TOP = 0.70
TUBE_X = (0.24, 0.08, -0.08, -0.24)
box("backboard", (0, -0.09, (LOW + TOP) / 2 + 0.01), (0.70, 0.04, TOP - LOW - 0.02), "black")
for sx in (-1, 1):
    box(f"tower_{sx}", (sx * 0.385, 0, (LOW + TOP) / 2 + 0.01), (0.075, 0.30, TOP - LOW - 0.02), "wood", 0.005)
    for z in (0.47, 0.53, 0.59, 0.65):
        box(f"tgroove_{sx}{z}", (sx * 0.385, 0.151, z), (0.06, 0.004, 0.005), "groove", 0)
    cyl(f"pipe_v{sx}", (sx * 0.34, 0.12, (LOW + TOP) / 2), 0.009, TOP - LOW, "brass", "Z", 12)
    cyl(f"pipe_vb{sx}", (sx * 0.34, 0.12, TOP - 0.01), 0.013, 0.02, "brass_dark", "Z", 12)
box("tube_shelf", (0, 0.0, LOW + 0.032), (0.68, 0.24, 0.016), "wood_dark")
for x in TUBE_X:
    cyl(f"socket_{x}", (x, 0, LOW + 0.052), 0.05, 0.024, "metal", "Z", 24)
    cyl(f"socket_ring_{x}", (x, 0, LOW + 0.066), 0.053, 0.006, "brass", "Z", 24)
box("lid", (0, 0, TOP + 0.012), (W + 0.04, 0.34, 0.024), "wood_dark")
box("lid_top", (0, 0, TOP + 0.032), (W - 0.04, 0.30, 0.018), "wood")
cyl("rail", (0, 0.17, TOP + 0.012), 0.008, W, "brass", "X", 12)

# ---------------------------------------------------------------- the crank, on the viewer's right (-x)
PIVOT = Vector((-W / 2 - 0.004, 0, 0.27))
cyl("boss", PIVOT + Vector((-0.008, 0, 0)), 0.04, 0.016, "brass", "X", 24)
crank = []
crank.append(cyl("shaft", PIVOT + Vector((-0.045, 0, 0)), 0.014, 0.07, "brass_dark", "X", 16, False))
crank.append(box("arm", PIVOT + Vector((-0.085, 0, 0.055)), (0.018, 0.034, 0.15), "brass", 0.004, False))
crank.append(cyl("hub", PIVOT + Vector((-0.085, 0, 0)), 0.024, 0.022, "brass_dark", "X", 16, False))
crank.append(cyl("handle", PIVOT + Vector((-0.125, 0, 0.115)), 0.016, 0.075, "wood_dark", "X", 16, False))
crank.append(cyl("handle_cap", PIVOT + Vector((-0.166, 0, 0.115)), 0.02, 0.01, "brass", "X", 16, False))

# ---------------------------------------------------------------- one tube (glass), stood at the origin
TUBE_R = 0.046
bm = bmesh.new()
prof = [(0.0, 0.0), (TUBE_R * 0.9, 0.0), (TUBE_R, 0.01), (TUBE_R, 0.13), (TUBE_R * 0.92, 0.155), (TUBE_R * 0.7, 0.172),
        (TUBE_R * 0.35, 0.181), (0.009, 0.184), (0.009, 0.198), (0.004, 0.203), (0.0, 0.204)]
SEG = 24
rings = [[bm.verts.new((r * math.cos(2 * math.pi * k / SEG), r * math.sin(2 * math.pi * k / SEG), z)) for k in range(SEG)] for r, z in prof]
for a, b in zip(rings, rings[1:]):
    for k in range(SEG): bm.faces.new((a[k], a[(k + 1) % SEG], b[(k + 1) % SEG], b[k]))
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
tube = obj_from_bm("tube", bm, [M["glass"]])
for f in tube.data.polygons: f.use_smooth = True

# ---------------------------------------------------------------- roots
def root(name, kids, at=(0, 0, 0)):
    r = link(bpy.data.objects.new(name, None)); r.location = at
    bpy.context.view_layer.update()
    for p in kids:
        p.parent = r; p.matrix_parent_inverse = r.matrix_world.inverted()
    return r
root("BackwardClock", parts)
root("BackwardClockCrank", crank, PIVOT)
root("BackwardClockTube", [tube])
TUBE_FOOT = LOW + 0.069
print("TUBE_FOOT", TUBE_FOOT, "PIVOT", tuple(PIVOT))

# ---------------------------------------------------------------- previews: tubes stood in, the crank in place
for x in TUBE_X:
    t = tube.copy(); t.data = tube.data; t.parent = None; t.location = (x, 0, TUBE_FOOT); link(t)
fl = bpy.data.meshes.new("floor"); fl.from_pydata([(-3, -3, 0), (3, -3, 0), (3, 3, 0), (-3, 3, 0)], [], [(0, 1, 2, 3)]); fl.materials.append(M["floor"])
link(bpy.data.objects.new("floor", fl))
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (0.08, 0.08, 0.09, 1)
def light(loc, energy, size=2):
    l = link(bpy.data.objects.new("l", bpy.data.lights.new("l", "AREA"))); l.data.energy = energy; l.data.size = size; l.location = loc
    l.rotation_euler = (Vector((0, 0, 0.4)) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
light((-1.5, 2.5, 2.0), 260); light((2, 1, 1.5), 110); light((0, -2, 2), 90)
cam = link(bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))); sc.camera = cam
sc.render.engine = "CYCLES"; sc.cycles.samples = 48
def shot(name, loc, target, lens, w_=900, h_=700):
    sc.render.resolution_x, sc.render.resolution_y = w_, h_
    cam.location = loc; cam.data.lens = lens
    cam.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    sc.render.filepath = os.path.join(OUT, name + ".png"); bpy.ops.render.render(write_still=True)
shot("backwardclock", (-1.0, 2.2, 1.0), (0, 0, 0.36), 45)
shot("backwardclock_front", (0, 2.4, 0.45), (0, 0, 0.38), 45)
for o in list(bpy.data.objects):
    if o.name.startswith("tube.") : bpy.data.objects.remove(o)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "backwardclock.blend"))
