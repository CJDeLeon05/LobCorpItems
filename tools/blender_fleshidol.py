"""T-09-79 Flesh Idol: a wooden cross with a mass of flesh and scrap metal grown over its middle.
From the game's sprite and portrait (docs/ref/fleshidol_*.png): a dark brown cross with flared, pointed ends; a lumpy
pink-red mass over the crossing, running out along the arms and dripping down the post; dark metal plates and a gear
half sunk in it.

blender -b --factory-startup -P blender_fleshidol.py
Writes docs/preview/fleshidol*.png and docs/preview/fleshidol.blend, with two roots for the exporter:
  FleshIdol       the cross and the metal (origin at the foot of the post)
  FleshIdolFlesh  the flesh alone (same origin), so the game can make it heave
Blender: z up, the front looks along +y (the game's front, +z, after export).
"""
import bpy, bmesh, math, os, random
from mathutils import Vector, Matrix, noise

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "..", "docs", "preview")
random.seed(79)
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
sc = bpy.context.scene

def srgb(r, g, b):
    f = lambda v: (v / 255) / 12.92 if v / 255 <= 0.04045 else ((v / 255 + 0.055) / 1.055) ** 2.4
    return (f(r), f(g), f(b), 1)
def mat(name, rgb, rough=0.8, metal=0.0):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = srgb(*rgb); b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal; m.diffuse_color = srgb(*rgb)
    return m
M = {
    "wood_dark": mat("wood_dark", (34, 16, 10)), "wood": mat("wood", (58, 28, 16)), "wood_light": mat("wood_light", (82, 42, 22)),
    "wood_edge": mat("wood_edge", (28, 14, 8)),
    "flesh_pale": mat("flesh_pale", (222, 120, 118), 0.45), "flesh": mat("flesh", (196, 70, 74), 0.45),
    "flesh_red": mat("flesh_red", (160, 24, 34), 0.4), "flesh_deep": mat("flesh_deep", (92, 12, 22), 0.5),
    "metal": mat("metal", (58, 56, 54), 0.7, 0.5), "metal_dark": mat("metal_dark", (36, 34, 34), 0.75, 0.5),
    "brass": mat("brass", (120, 96, 62), 0.5, 0.6),
    "floor": mat("floor", (70, 72, 76), 0.9),
}
def link(o): sc.collection.objects.link(o); return o
def obj_from_bm(name, bm, mats):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    for m in mats: me.materials.append(m)
    return link(bpy.data.objects.new(name, me))

POST_H, POST_W = 1.40, 0.075
BAR_Z, BAR_L, BAR_W = 1.02, 0.60, 0.07
CENTRE = Vector((0, 0, BAR_Z))

# ---------------------------------------------------------------- the cross
def beam(name, a, b, w):
    """A square beam from a to b, its ends flared into a pointed, chamfered cap as on the sprite."""
    bm = bmesh.new()
    d = (b - a); L = d.length; d.normalize()
    side = Vector((0, 1, 0)).cross(d) if abs(d.y) < 0.9 else Vector((1, 0, 0))
    side.normalize(); up = d.cross(side).normalized()
    # profile along the length: (t from the start, half width)
    cap = 0.09
    prof = [(0, w * 0.5)]
    for t, hw in ((cap * 0.0, w * 0.5), (cap * 0.35, w * 0.95), (cap * 0.7, w * 0.62), (cap, w * 0.5),
                  (L - cap, w * 0.5), (L - cap * 0.7, w * 0.62), (L - cap * 0.35, w * 0.95), (L, w * 0.5)):
        prof.append((t, hw))
    prof = prof[1:]
    rings = []
    for t, hw in prof:
        c = a + d * t
        rings.append([bm.verts.new(c + (side * sx + up * sy) * hw) for sx, sy in ((1, 1), (-1, 1), (-1, -1), (1, -1))])
    for r0, r1 in zip(rings, rings[1:]):
        for k in range(4): bm.faces.new((r0[k], r0[(k + 1) % 4], r1[(k + 1) % 4], r1[k]))
    # the pointed tips
    for ring, tip in ((rings[0], a - d * w * 0.9), (rings[-1], b + d * w * 0.9)):
        tv = bm.verts.new(tip)
        for k in range(4): bm.faces.new((ring[k], ring[(k + 1) % 4], tv))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    o = obj_from_bm(name, bm, [M["wood_dark"], M["wood"], M["wood_light"], M["wood_edge"]])
    bv = o.modifiers.new("bevel", "BEVEL"); bv.width = 0.006; bv.segments = 2
    sub = o.modifiers.new("cut", "SUBSURF"); sub.levels = 1; sub.render_levels = 1
    return o

post = beam("post", Vector((0, 0, 0.0)), Vector((0, 0, POST_H)), POST_W)
bar = beam("bar", Vector((-BAR_L / 2, 0, BAR_Z)), Vector((BAR_L / 2, 0, BAR_Z)), BAR_W)
for o in (post, bar):
    bpy.context.view_layer.objects.active = o; o.select_set(True)
    for m in o.modifiers: bpy.ops.object.modifier_apply(modifier=m.name)
    o.select_set(False)
    # wood grain: bands along the beam, darker in the grooves
    for p in o.data.polygons:
        c = p.center
        along = c.z if o is post else c.x
        g = noise.noise(Vector((along * 9, c.x * 40 + c.y * 40, 0.3))) + 0.5 * noise.noise(Vector((along * 30, c.y * 60, 1.7)))
        p.material_index = 0 if g < -0.25 else 2 if g > 0.35 else 1
        p.use_smooth = False

# ---------------------------------------------------------------- the flesh
mb_data = bpy.data.metaballs.new("flesh_mb"); mb_data.resolution = 0.012; mb_data.render_resolution = 0.012
mb = link(bpy.data.objects.new("flesh_mb", mb_data))
FS = 1.35                                              # the mass, bigger than first drawn
def blob(at, r, stiff=2.0):
    e = mb_data.elements.new(); e.co = CENTRE + (Vector(at) - CENTRE) * FS; e.radius = r * FS; e.stiffness = stiff
blob(CENTRE + Vector((0.01, 0.0, -0.01)), 0.15)
blob(CENTRE + Vector((-0.06, 0.03, 0.04)), 0.11)
blob(CENTRE + Vector((0.07, 0.02, -0.05)), 0.11)
blob(CENTRE + Vector((0.0, 0.05, -0.1)), 0.10)
for side in (-1, 1):                                   # out along the arms, thinning
    for k, (x, r) in enumerate(((0.12, 0.09), (0.17, 0.07), (0.21, 0.05))):
        blob(CENTRE + Vector((side * x, 0.005 * k, random.uniform(-0.03, 0.02))), r)
blob(CENTRE + Vector((0.0, 0.0, 0.13)), 0.08)           # up the post a little
for k, (z, r) in enumerate(((-0.16, 0.085), (-0.21, 0.07), (-0.26, 0.06), (-0.30, 0.05), (-0.34, 0.045), (-0.37, 0.04))):   # and dripping down it
    blob(CENTRE + Vector((random.uniform(-0.015, 0.02), 0.01, z)), r)
blob(CENTRE + Vector((-0.08, 0.02, -0.15)), 0.06)       # a second, shorter drip
blob(CENTRE + Vector((-0.085, 0.02, -0.19)), 0.045)
blob(CENTRE + Vector((-0.09, 0.02, -0.22)), 0.035)
bpy.context.view_layer.update()
dg = bpy.context.evaluated_depsgraph_get()
fme = bpy.data.meshes.new_from_object(mb.evaluated_get(dg))
bpy.data.objects.remove(mb)
flesh = link(bpy.data.objects.new("flesh", fme))
# lumps and folds: push the surface in and out along its normal
bm = bmesh.new(); bm.from_mesh(fme)
for v in bm.verts:
    q = v.co * 14
    v.co += v.normal * (0.018 * noise.noise(q) + 0.007 * noise.noise(q * 2.7 + Vector((3, 1, 2))))
bmesh.ops.smooth_vert(bm, verts=bm.verts, factor=0.4, use_axis_x=True, use_axis_y=True, use_axis_z=True)
bm.to_mesh(fme); bm.free()
dc = flesh.modifiers.new("thin", "DECIMATE"); dc.ratio = 0.35
bpy.context.view_layer.objects.active = flesh; flesh.select_set(True); bpy.ops.object.modifier_apply(modifier="thin"); flesh.select_set(False)
for m in ("flesh_pale", "flesh", "flesh_red", "flesh_deep"): fme.materials.append(M[m])
for p in fme.polygons:
    c = p.center
    n = noise.noise(c * 6) + 0.35 * noise.noise(c * 15 + Vector((5, 2, 7)))
    vein = abs(noise.noise(c * 9 + Vector((1, 9, 3))))
    # the hollows between lumps darker, a few raw red patches, pale tops
    cav = (c - CENTRE).length
    p.material_index = 3 if n < -0.5 else 2 if (n < -0.12 or vein < 0.035) else 0 if n > 0.5 else 1
    p.use_smooth = True

# ---------------------------------------------------------------- scrap metal sunk in the flesh
metal_parts = []
def plate(name, at, size, rot, m="metal"):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1)
    # a bent, broken plate: uneven corners
    for v in bm.verts: v.co += Vector((random.uniform(-0.15, 0.15), 0, random.uniform(-0.15, 0.15))) * (1 if v.co.y > 0 else 0.6)
    bmesh.ops.scale(bm, vec=size, verts=bm.verts)
    bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=rot, verts=bm.verts)
    bmesh.ops.translate(bm, vec=at, verts=bm.verts)
    o = obj_from_bm(name, bm, [M[m]]); metal_parts.append(o); return o
E = lambda x, y, z: Matrix.Rotation(math.radians(x), 3, "X") @ Matrix.Rotation(math.radians(y), 3, "Y") @ Matrix.Rotation(math.radians(z), 3, "Z")
plate("plate_a", CENTRE + Vector((0.03, 0.15, -0.09)), (0.075, 0.01, 0.10), E(25, 25, -10))
plate("plate_b", CENTRE + Vector((-0.09, 0.13, 0.03)), (0.06, 0.009, 0.05), E(-30, -40, 30), "metal_dark")
plate("plate_c", CENTRE + Vector((0.14, 0.10, 0.02)), (0.045, 0.009, 0.07), E(20, 60, 5))
plate("plate_d", CENTRE + Vector((-0.03, -0.16, -0.04)), (0.08, 0.01, 0.08), E(-20, 20, 15), "metal_dark")
plate("spike", CENTRE + Vector((-0.05, 0.13, 0.12)), (0.01, 0.01, 0.09), E(-35, 35, 0), "metal_dark")
# the gear, up and to the right, mostly buried
bm = bmesh.new()
TEETH, RO, RI, TH = 12, 0.075, 0.058, 0.014
pts = []
for k in range(TEETH * 4):
    a = 2 * math.pi * k / (TEETH * 4)
    r = RO if (k % 4) in (1, 2) else RI
    pts.append((math.cos(a) * r, math.sin(a) * r))
outer_f = [bm.verts.new((x, -TH / 2, z)) for x, z in pts]
outer_b = [bm.verts.new((x, TH / 2, z)) for x, z in pts]
hole_f = [bm.verts.new((math.cos(2 * math.pi * k / 48) * 0.025, -TH / 2, math.sin(2 * math.pi * k / 48) * 0.025)) for k in range(48)]
hole_b = [bm.verts.new((v.co.x, TH / 2, v.co.z)) for v in hole_f]
n = len(pts)
for k in range(n):
    bm.faces.new((outer_f[k], outer_f[(k + 1) % n], outer_b[(k + 1) % n], outer_b[k]))
    bm.faces.new((hole_f[k], hole_b[k], hole_b[(k + 1) % n], hole_f[(k + 1) % n]))
    bm.faces.new((outer_f[k], hole_f[k], hole_f[(k + 1) % n], outer_f[(k + 1) % n]))
    bm.faces.new((outer_b[k], outer_b[(k + 1) % n], hole_b[(k + 1) % n], hole_b[k]))
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=E(-35, 0, 25), verts=bm.verts)
bmesh.ops.translate(bm, vec=CENTRE + Vector((0.09, 0.12, 0.08)), verts=bm.verts)
metal_parts.append(obj_from_bm("gear", bm, [M["brass"]]))

# ---------------------------------------------------------------- roots
def root(name, parts):
    r = link(bpy.data.objects.new(name, None))
    for p in parts: p.parent = r
    return r
root("FleshIdol", [post, bar] + metal_parts)
root("FleshIdolFlesh", [flesh])

# ---------------------------------------------------------------- previews
fl = bpy.data.meshes.new("floor"); fl.from_pydata([(-3, -3, 0), (3, -3, 0), (3, 3, 0), (-3, 3, 0)], [], [(0, 1, 2, 3)]); fl.materials.append(M["floor"])
link(bpy.data.objects.new("floor", fl))
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (0.08, 0.08, 0.09, 1)
def light(loc, energy, size=2):
    l = link(bpy.data.objects.new("l", bpy.data.lights.new("l", "AREA"))); l.data.energy = energy; l.data.size = size; l.location = loc
    l.rotation_euler = (Vector((0, 0, 0.9)) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
light((1.5, 2.5, 2.5), 300); light((-2, 1, 1.5), 120); light((0, -2, 2), 100)
cam = link(bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))); sc.camera = cam
sc.render.engine = "CYCLES"; sc.cycles.samples = 48
def shot(name, loc, target, lens, w_=800, h_=900):
    sc.render.resolution_x, sc.render.resolution_y = w_, h_
    cam.location = loc; cam.data.lens = lens
    cam.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    sc.render.filepath = os.path.join(OUT, name + ".png"); bpy.ops.render.render(write_still=True)
shot("fleshidol", (1.1, 3.2, 1.0), (0, 0, 0.75), 50)
shot("fleshidol_close", (0.45, 1.1, 1.15), (0, 0, 1.0), 60, 900, 700)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "fleshidol.blend"))
