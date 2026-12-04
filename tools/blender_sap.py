"""T-09-80 Giant Tree Sap: a drop of red sap, round and glossy with darker blotches, gripped by a gnarled dark branch whose
twigs close round it like a talon, wrinkled like a bird's foot and grooved like a root, as in the game's sprite (docs/ref/sap_*.png).

blender -b --factory-startup -P blender_sap.py
Writes docs/preview/sap*.png and docs/preview/sap.blend, with one root for the exporter:
  Sap   the sap and the branch (origin: the middle of the sap)
Blender: z up. The branch rises from the sap's upper left (-x), seen from the front (-y).
"""
import bpy, bmesh, math, os
from mathutils import Vector, Matrix, Quaternion, noise

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "..", "docs", "preview")
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
sc = bpy.context.scene

def srgb(r, g, b):
    f = lambda v: (v / 255) / 12.92 if v / 255 <= 0.04045 else ((v / 255 + 0.055) / 1.055) ** 2.4
    return (f(r), f(g), f(b), 1)
def mat(name, rgb, rough=0.5):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = srgb(*rgb); b.inputs["Roughness"].default_value = rough
    m.diffuse_color = srgb(*rgb)
    return m
# the sprite's colours
M = {
    "sap": mat("sap", (206, 32, 36), 0.12), "sap_dark": mat("sap_dark", (172, 24, 30), 0.15),
    "bark": mat("bark", (48, 40, 38), 0.85), "bark_dark": mat("bark_dark", (30, 25, 24), 0.9),
    "floor": mat("floor", (70, 72, 76), 0.9),
}
def link(o): sc.collection.objects.link(o); return o

R = 0.075                                    # the sap's radius

# ---------------------------------------------------------------- the sap: a glossy drop, darker blotches here and there
bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=96, v_segments=64, radius=R)
me = bpy.data.meshes.new("sap"); bm.to_mesh(me); bm.free()
me.materials.append(M["sap"]); me.materials.append(M["sap_dark"])
for p in me.polygons:
    q = p.center / R
    p.use_smooth = True
    p.material_index = 1 if noise.noise(q * 3.2 + Vector((4, 1, 7))) > 0.28 and q.z < 0.6 else 0
sap = link(bpy.data.objects.new("sap", me))

# ---------------------------------------------------------------- the branch
def dense(pts, radii, step=0.0012):
    """the path through pts as a smooth curve (Catmull-Rom), a point every `step` metres"""
    P = [pts[0] * 2 - pts[1]] + list(pts) + [pts[-1] * 2 - pts[-2]]
    out, rout = [], []
    for i in range(1, len(P) - 2):
        p0, p1, p2, p3 = P[i - 1], P[i], P[i + 1], P[i + 2]
        n = max(1, int((p2 - p1).length / step))
        for k in range(n):
            t = k / n
            out.append(0.5 * (2 * p1 + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3))
            rout.append(radii[i - 1] + (radii[i] - radii[i - 1]) * t)
    out.append(pts[-1]); rout.append(radii[-1])
    return out, rout

def tube(name, pts, radii, sides=18):
    """a gnarled tube along pts, radius tapering through radii, its tip closed. Its skin is a bird's foot gone to wood:
    tight rings of wrinkles across it (the scales of a claw), long grooves down it (a root's), and both darker inside"""
    pts, radii = dense(pts, radii)
    bm = bmesh.new(); rings = []; dark = []
    t0 = (pts[1] - pts[0]).normalized()
    a = t0.cross(Vector((0, 0, 1)) if abs(t0.z) < 0.9 else Vector((1, 0, 0))).normalized()
    u = 0.0; seed = Vector((hash(name) % 97, 3, 5))
    for i, (p, r) in enumerate(zip(pts, radii)):
        t = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        a = (a - t * a.dot(t)).normalized(); b = t.cross(a)          # carried along, so the tube doesn't twist
        if i: u += (p - pts[i - 1]).length
        ring, dk = [], []
        for k in range(sides):
            ang = 2 * math.pi * k / sides
            d = a * math.cos(ang) + b * math.sin(ang)
            lam = 0.0042 * (1 + 0.2 * noise.noise(seed + Vector((u * 80, 0, 0))))
            crease = (1 - abs(math.sin(math.pi * u / lam + 0.5 * math.sin(ang) + 0.6 * noise.noise(seed + d * 3 + Vector((u * 150, 0, 0)))))) ** 7
            groove = (1 - abs(math.sin(ang * 2.5 + 1.5 * noise.noise(seed + Vector((u * 25, k * 0.1, 0)))))) ** 8
            rr = r * (1 - 0.17 * crease - 0.1 * groove + 0.06 * noise.noise(p * 90 + d * 2))
            ring.append(bm.verts.new(p + d * rr)); dk.append(crease > 0.6 or groove > 0.75)
        rings.append(ring); dark.append(dk)
    for i in range(len(rings) - 1):
        for k in range(sides):
            f = bm.faces.new((rings[i][k], rings[i][(k + 1) % sides], rings[i + 1][(k + 1) % sides], rings[i + 1][k]))
            f.material_index = 1 if dark[i][k] and dark[i + 1][k] else 0
    tip = bm.verts.new(pts[-1] + (pts[-1] - pts[-2]).normalized() * radii[-1] * 0.5)
    for k in range(sides): bm.faces.new((rings[-1][k], rings[-1][(k + 1) % sides], tip)).material_index = 0
    bm.faces.new(list(reversed(rings[0])))
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    me.materials.append(M["bark"]); me.materials.append(M["bark_dark"])
    for p in me.polygons: p.use_smooth = True
    return link(bpy.data.objects.new(name, me))

GRIP = Vector((-0.75, -0.15, 0.65)).normalized()     # where the branch holds the sap: its upper left
TH = 0.024                                           # the twigs' thickness at the grip
parts = [sap]
# the twigs: from the grip they run over the sap's surface, closing round it, each tip hooking in
fingers = [Vector((0.55, -0.75, -0.2)), Vector((0.95, -0.1, 0.05)), Vector((0.5, 0.7, -0.15)), Vector((-0.2, -0.9, -0.55))]
reach = [1.55, 1.75, 1.5, 1.25]                      # how far round (radians) each runs
for n, (aim, far) in enumerate(zip(fingers, reach)):
    axis = GRIP.cross(aim.normalized()).normalized()
    pts, radii = [], []
    N = 14
    for i in range(N + 1):
        s = i / N
        d = Quaternion(axis, far * s) @ GRIP
        lift = TH * (0.95 - 0.55 * s) + 0.002 - (0.006 * max(0, s - 0.8) / 0.2)   # hugs the sap, the tip hooks in
        wob = 0.004 * noise.noise(d * 9 + Vector((n, 0, 0)))
        pts.append(d * (R + lift + wob)); radii.append(TH * (1 - 0.88 * s ** 1.3))
    parts.append(tube(f"twig_{n}", pts, radii))
# the knuckle where they meet, and the branch rising from it, crooked
knuckle_c = GRIP * (R + TH * 0.9)
bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=2, radius=TH * 1.7)
for v in bm.verts: v.co = v.co * (1 + 0.2 * noise.noise(v.co * 200)) + knuckle_c
kme = bpy.data.meshes.new("knuckle"); bm.to_mesh(kme); bm.free(); kme.materials.append(M["bark"])
for p in kme.polygons: p.use_smooth = True
parts.append(link(bpy.data.objects.new("knuckle", kme)))
stem, sr = [], []
p = knuckle_c.copy(); d = (GRIP + Vector((-0.35, 0.0, 0.25))).normalized()
for i in range(12):
    stem.append(p.copy()); sr.append(TH * (1.3 - 0.55 * i / 11))
    d = (d + Vector((0.25 * noise.noise(Vector((i * 0.7, 1, 2))) - 0.05, 0.15 * noise.noise(Vector((i * 0.7, 5, 2))), 0.08))).normalized()
    p += d * 0.012
parts.append(tube("stem", stem, sr, 20))
root = link(bpy.data.objects.new("Sap", None))
for o in parts: o.parent = root

# ---------------------------------------------------------------- previews
lo = -R
fl = bpy.data.meshes.new("floor"); fl.from_pydata([(-1, -1, lo), (1, -1, lo), (1, 1, lo), (-1, 1, lo)], [], [(0, 1, 2, 3)]); fl.materials.append(M["floor"])
link(bpy.data.objects.new("floor", fl))
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (0.03, 0.03, 0.035, 1)
def light(loc, energy, size=0.6):
    l = link(bpy.data.objects.new("l", bpy.data.lights.new("l", "AREA"))); l.data.energy = energy; l.data.size = size; l.location = loc
    l.rotation_euler = (Vector((0, 0, 0)) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
light((-0.5, -0.7, 0.6), 30); light((0.6, -0.2, 0.3), 10); light((0.2, 0.6, 0.5), 8)
cam = link(bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))); sc.camera = cam
sc.render.engine = "CYCLES"; sc.cycles.samples = 48
def shot(name, loc, target, lens, w_=700, h_=700):
    sc.render.resolution_x, sc.render.resolution_y = w_, h_
    cam.location = loc; cam.data.lens = lens
    cam.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    sc.render.filepath = os.path.join(OUT, name + ".png"); bpy.ops.render.render(write_still=True)
shot("sap", (0, -0.9, 0.05), (0, 0, 0.05), 50)
shot("sap_angle", (-0.55, -0.6, 0.35), (0, 0, 0.04), 50)
shot("sap_back", (0.5, 0.7, 0.2), (0, 0, 0.04), 50)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "sap.blend"))
