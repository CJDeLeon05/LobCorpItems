"""The Red Shoes (O-04-08): a pair of glossy red ballet flats, round toes, dark inside, as in Lob Corp's art.

    blender -b --factory-startup -P blender_redshoes.py -- [out dir]

Builds one right shoe ("RedShoe": toe towards +y, sole on z = 0, metres), renders the pair, saves redshoes.blend.
A real flat is about 24 cm long; in game the worn shoes are scaled to each player's feet.
"""
import bpy, bmesh, math, os, sys
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.abspath(argv[0]) if argv else os.path.join(HERE, "..", "docs", "preview")
os.makedirs(OUT, exist_ok=True)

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

M = {
    "red": mat("red", (196, 12, 18), 0.25),        # patent leather
    "inside": mat("inside", (28, 3, 6), 1.0),     # the dark lining
    "sole": mat("sole", (70, 10, 12), 0.6),
    "cushion": mat("cushion", (196, 186, 230), 0.9),
    "floor": mat("floor", (70, 72, 76), 0.9),
}

L, W, H = 0.24, 0.078, 0.05       # length, widest, tallest (at the heel)

def smooth(e0, e1, x):
    x = min(max((x - e0) / (e1 - e0), 0.0), 1.0)
    return x * x * (3 - 2 * x)

def width(t):
    """Half-width along the length, t 0 heel .. 1 toe: a slim heel, the widest at the ball, tapering to the toe."""
    return W / 2 * (0.68 + 0.32 * math.exp(-((t - 0.64) / 0.2) ** 2)) * (1 - 0.1 * smooth(0.74, 1.0, t))

def height(t):
    """Top of the last: tall at the heel, sloping right down over the toes (a ballet flat sits low)."""
    return H * (1 - 0.64 * smooth(0.4, 1.0, t))

def ends(t):
    """Round the heel and toe off in plan and in profile."""
    e = 1.0
    if t < 0.07: e = math.sqrt(max(0.0, 1 - ((0.07 - t) / 0.07) ** 2))
    if t > 0.83: e = math.sqrt(max(0.0, 1 - ((t - 0.83) / 0.17) ** 2))
    return e

def topline(t):
    """Faces above this height are cut away. A ballet flat is cut low and long: a heel cup at the back, low sides,
    and a short vamp that only covers the toes, its edge a deep U."""
    return H * (0.48 + 0.24 * (1 - smooth(0.0, 0.4, t)) + 1.2 * smooth(0.6, 0.84, t))

def section(theta, w, h):
    """The last's cross-section, theta 0 at the top centre round to pi at the bottom: a dome on a flat, boxy sole."""
    cx, cz = math.sin(theta), math.cos(theta)
    if cz >= 0: return w * cx, h * 0.25 + h * 0.75 * cz ** 0.8
    return w * math.copysign(abs(cx) ** 0.35, cx), h * 0.25 * (1 - abs(cz) ** 0.5)

def last():
    """A foot-shaped shell. Each ring is an arc from the opening's edge on one side, under the sole, up to the edge on
    the other; where the vamp covers the foot the arc closes over the top. So the edge is a smooth curve by construction."""
    bm = bmesh.new()
    N, R = 110, 64
    rings = []
    for i in range(N + 1):
        t = i / N
        y = (t - 0.5) * L
        w, h, e = width(t), height(t), ends(t)
        zc = h * 0.3
        top = topline(t)
        if top >= h: th0 = 0.0
        else:                           # where the section's height comes down to the topline
            lo, hi = 0.0, math.pi
            for _ in range(40):
                mid = (lo + hi) / 2
                if section(mid, w, h)[1] > top: lo = mid
                else: hi = mid
            th0 = lo
        ring = []
        for j in range(R + 1):
            th = th0 + (2 * math.pi - 2 * th0) * j / R
            x, z = section(th, w, h)
            # the heel is a straight back (rounded in plan only); the toe rounds off in profile too
            ring.append(bm.verts.new((x * e, y, z if t < 0.5 else zc + (z - zc) * e)))
        rings.append(ring)
    for i in range(N):
        for j in range(R):
            a, b = rings[i][j], rings[i][j + 1]
            c, d = rings[i + 1][j + 1], rings[i + 1][j]
            bm.faces.new((a, b, c, d))
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)       # closes the rings over the vamp, and the toe point
    bad = [f for f in bm.faces if f.calc_area() < 1e-12]
    if bad: bmesh.ops.delete(bm, geom=bad, context="FACES")
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    low = min(bm.faces, key=lambda f: f.calc_center_median().z)       # the sole: its normal must point down (outwards)
    if low.normal.z > 0: bmesh.ops.reverse_faces(bm, faces=bm.faces)
    me = bpy.data.meshes.new("last"); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new("RedShoe", me); sc.collection.objects.link(o)
    return o

shoe = last()
shoe.data.materials.append(M["red"]); shoe.data.materials.append(M["inside"])
for p in shoe.data.polygons: p.use_smooth = True
bpy.context.view_layer.objects.active = shoe

# Leather 2.5 mm thick, the inside dark; the inner surface of the shell takes the lining colour.
sol = shoe.modifiers.new("leather", "SOLIDIFY"); sol.thickness = 0.0025; sol.offset = -1
sol.material_offset = 1; sol.use_rim = True; sol.material_offset_rim = 0
bpy.ops.object.modifier_apply(modifier="leather")

# Insole: a dark flat sheet just above the bottom, inside; a thin sole and a tiny heel underneath.
def slab(name, z0, z1, scale, m, t0=0.0, t1=1.0):
    bm = bmesh.new(); N = 48
    top, bot = [], []
    for i in range(N + 1):
        t = t0 + (t1 - t0) * i / N
        y = (t - 0.5) * L; w = max(width(t) * ends(t) * scale, 0.0005)
        top.append((bm.verts.new((w, y, z1)), bm.verts.new((-w, y, z1))))
        bot.append((bm.verts.new((w, y, z0)), bm.verts.new((-w, y, z0))))
    for i in range(N):
        bm.faces.new((top[i][1], top[i][0], top[i + 1][0], top[i + 1][1]))
        bm.faces.new((bot[i][0], bot[i][1], bot[i + 1][1], bot[i + 1][0]))
        bm.faces.new((bot[i][0], bot[i + 1][0], top[i + 1][0], top[i][0]))
        bm.faces.new((bot[i + 1][1], bot[i][1], top[i][1], top[i + 1][1]))
    bm.faces.new((top[0][0], top[0][1], bot[0][1], bot[0][0]))
    bm.faces.new((top[-1][1], top[-1][0], bot[-1][0], bot[-1][1]))
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); sc.collection.objects.link(o); o.data.materials.append(m)
    return o

insole = slab("insole", 0.0035, 0.0045, 0.9, M["inside"], 0.03, 0.95)
sole = slab("sole", -0.002, 0.001, 0.97, M["sole"], 0.0, 1.0)
heel = slab("heel", -0.007, -0.002, 0.8, M["sole"], 0.015, 0.17)
for o in (insole, sole, heel): o.parent = shoe

# ---------------------------------------------------------------- preview: the pair, on a cushion like the art
def pair_at(x):
    objs = []
    for side in (1, -1):
        for o in [shoe, insole, sole, heel]:
            c = o.copy(); c.data = o.data; sc.collection.objects.link(c)
            c.parent = None; c.matrix_world = o.matrix_world.copy()
            c.location.x += side * 0.055 + x; c.location.z += 0.007
            if side < 0: c.scale.x = -1
            objs.append(c)
    return objs

pair = pair_at(0)
for o in (shoe, insole, sole, heel): o.hide_render = True

bpy.ops.mesh.primitive_plane_add(size=6, location=(0, 0, -0.0005)); fl = bpy.context.object; fl.data.materials.append(M["floor"])

sc.render.engine = "BLENDER_EEVEE" if "BLENDER_EEVEE" in [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items] else "BLENDER_EEVEE_NEXT"
sc.render.resolution_x, sc.render.resolution_y = 900, 900
sc.view_settings.view_transform = "Standard"
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
w.node_tree.nodes["Background"].inputs[0].default_value = (0.25, 0.25, 0.27, 1)
w.node_tree.nodes["Background"].inputs[1].default_value = 1.0

def light(loc, energy, size=1.0):
    l = bpy.data.objects.new("l", bpy.data.lights.new("l", "AREA")); sc.collection.objects.link(l)
    l.data.energy = energy; l.data.size = size; l.location = loc
    l.rotation_euler = (Vector((0, 0, 0.03)) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
light((0.6, -0.5, 0.9), 120); light((-0.7, 0.4, 0.6), 50); light((0, 0.8, 0.4), 30)

cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam
def shot(name, loc, target, lens):
    cam.location = loc; cam.data.lens = lens
    cam.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    sc.render.filepath = os.path.join(OUT, name); bpy.ops.render.render(write_still=True)

# the art's angle: from the front-left, above, toes towards the viewer
shot("redshoes_art_angle.png", (-0.55, 0.62, 0.48), (0, 0.0, 0.02), 60)
shot("redshoes_side.png", (0.75, 0.0, 0.12), (0, 0, 0.03), 70)
shot("redshoes_top.png", (0.0, 0.05, 0.75), (0, 0.0, 0.0), 60)

for o in pair: bpy.data.objects.remove(o)
for o in (shoe, insole, sole, heel): o.hide_render = False
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "redshoes.blend"))
print("done")
