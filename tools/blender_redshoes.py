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

L, W, H = 0.24, 0.085, 0.055      # length, widest, tallest (at the heel)

def smooth(e0, e1, x):
    x = min(max((x - e0) / (e1 - e0), 0.0), 1.0)
    return x * x * (3 - 2 * x)

def width(t):
    """Half-width along the length, t 0 heel .. 1 toe: a narrower heel, the widest at the ball."""
    return W / 2 * (0.72 + 0.28 * math.exp(-((t - 0.68) / 0.24) ** 2))

def height(t):
    """Top of the last: tall at the heel and instep, low over the toes."""
    return H * (1 - 0.5 * smooth(0.5, 1.0, t))

def ends(t):
    """Round the heel and toe off in plan and in profile."""
    e = 1.0
    if t < 0.07: e = math.sqrt(max(0.0, 1 - ((0.07 - t) / 0.07) ** 2))
    if t > 0.84: e = math.sqrt(max(0.0, 1 - ((t - 0.84) / 0.16) ** 2))
    return e

def topline(t):
    """Faces above this height are cut away: the opening, low at the sides, closing into the vamp in front."""
    return H * (0.55 + 3.0 * smooth(0.48, 0.66, t)) 

def last():
    """A foot-shaped shell: rings along the length, a flat sole, round ends, open on top."""
    bm = bmesh.new()
    N, R = 160, 80
    rings = []
    for i in range(N + 1):
        t = i / N
        y = (t - 0.5) * L
        w, h, e = width(t), height(t), ends(t)
        zc = h * 0.3
        ring = []
        for j in range(R):
            a = 2 * math.pi * j / R
            cx, cz = math.cos(a), math.sin(a)
            if cz >= 0:     # upper half: a dome over the foot
                x, z = w * cx, h * 0.25 + h * 0.75 * cz ** 0.8
            else:           # lower half: boxy, so the bottom is a flat sole with rounded edges
                x = w * math.copysign(abs(cx) ** 0.35, cx)
                z = h * 0.25 * (1 - abs(cz) ** 0.5)
            # the heel is a straight back (rounded in plan only); the toe rounds off in profile too
            ring.append(bm.verts.new((x * e, y, z if t < 0.5 else zc + (z - zc) * e)))
        rings.append(ring)
    for i in range(N):
        for j in range(R):
            a, b = rings[i][j], rings[i][(j + 1) % R]
            c, d = rings[i + 1][(j + 1) % R], rings[i + 1][j]
            if len({a, b, c, d}) == 4: bm.faces.new((a, b, c, d))
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    bm.faces.ensure_lookup_table()
    gone = [f for f in bm.faces if f.calc_center_median().z > topline(f.calc_center_median().y / L + 0.5)]
    bmesh.ops.delete(bm, geom=gone, context="FACES")
    # Deleting whole faces leaves a stepped edge: smooth the rim into a clean curve.
    rim = [v for v in bm.verts if v.is_boundary]
    for _ in range(25): bmesh.ops.smooth_vert(bm, verts=rim, factor=0.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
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
sole = slab("sole", -0.003, 0.001, 1.0, M["sole"], 0.0, 1.0)
for o in (insole, sole): o.parent = shoe

# ---------------------------------------------------------------- preview: the pair, on a cushion like the art
def pair_at(x):
    objs = []
    for side in (1, -1):
        for o in [shoe, insole, sole]:
            c = o.copy(); c.data = o.data; sc.collection.objects.link(c)
            c.parent = None; c.matrix_world = o.matrix_world.copy()
            c.location.x += side * 0.055 + x; c.location.z += 0.012
            if side < 0: c.scale.x = -1
            objs.append(c)
    return objs

pair = pair_at(0)
for o in (shoe, insole, sole): o.hide_render = True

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
for o in (shoe, insole, sole): o.hide_render = False
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "redshoes.blend"))
print("done")
