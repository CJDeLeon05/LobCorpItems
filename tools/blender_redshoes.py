"""The Red Shoes (O-04-08): a pair of glossy red ballet flats, round toes, dark inside, as in Lob Corp's art.

    blender -b --factory-startup -P blender_redshoes.py -- [out dir] [foot.obj]

The shoe is shaped round a real foot ("Human Foot 3D Model" by byzmod3d, CC0, source/foot/pe.obj): its width on
each side and its height are measured along its length, and the shoe is built over that with a little room.

Builds one right shoe ("RedShoe": toe towards +y, sole on z = 0, metres), renders the pair, saves redshoes.blend.
A real flat is about 24 cm long; in game the worn shoes are scaled to each player's feet.
"""
import bpy, bmesh, math, os, sys
from mathutils import Vector
from mathutils.bvhtree import BVHTree

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.abspath(argv[0]) if argv else os.path.join(HERE, "..", "docs", "preview")
FOOT = os.path.abspath(argv[1]) if len(argv) > 1 else os.path.join(HERE, "..", "source", "foot", "pe.obj")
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
    "insole": mat("insole", (52, 8, 12), 0.9),   # the footbed, a little lighter so its foot shape reads from above
    "sole": mat("sole", (70, 10, 12), 0.6),
    "cushion": mat("cushion", (196, 186, 230), 0.9),
    "floor": mat("floor", (70, 72, 76), 0.9),
}

L = 0.24                # shoe length; the foot inside is 6 mm shorter
ROOM = 0.003            # leather and a little room round the foot

def smooth(e0, e1, x):
    x = min(max((x - e0) / (e1 - e0), 0.0), 1.0)
    return x * x * (3 - 2 * x)

def measure_foot(path, n=80):
    """Profiles of the foot along its length, in metres at shoe scale: (outer half-width, inner half-width, top height)
    at n stations, heel to toe. The OBJ has y up and the toes towards +z; the big toe's side becomes the shoe's inner side."""
    V, P = [], []
    for line in open(path):
        p = line.split()
        if not p: continue
        if p[0] == "v": V.append(Vector([float(x) for x in p[1:4]]))
        elif p[0] == "f": P.append([int(x.split("/")[0]) - 1 for x in p[1:]])
    tree = BVHTree.FromPolygons(V, P)
    zs = [v.z for v in V]; y0 = min(v.y for v in V)
    z0, z1 = min(zs), max(zs)
    k = (L - 0.006) / (z1 - z0)                       # foot units -> metres
    front = [v for v in V if v.z > z1 - 0.12 * (z1 - z0)]
    big = max(front, key=lambda v: v.z)               # the longest toe is the big toe
    inner = 1 if big.x > 0 else -1
    base = [v for v in V if v.y < y0 + 0.05 / k]
    xc = (min(v.x for v in base) + max(v.x for v in base)) / 2
    out = []
    for i in range(n):
        t = (i + 0.5) / n
        z = z0 + (t * L - 0.003) / k
        xp = xn = None
        for hm in (0.004, 0.01, 0.017, 0.025):        # the widest the foot gets near the ground
            y = y0 + hm / k
            h1 = tree.ray_cast(Vector((xc + 50, y, z)), Vector((-1, 0, 0)))
            h2 = tree.ray_cast(Vector((xc - 50, y, z)), Vector((1, 0, 0)))
            if h1[0]: xp = max(xp or -1e9, h1[0].x - xc)
            if h2[0]: xn = max(xn or -1e9, xc - h2[0].x)
        top = None
        lo, hi = xc - (xn or 0.5 / k), xc + (xp or 0.5 / k)
        for j in range(11):
            x = lo + (hi - lo) * (j + 0.5) / 11
            hit = tree.ray_cast(Vector((x, y0 + 50, z)), Vector((0, -1, 0)))
            if hit[0]: top = max(top or -1e9, hit[0].y - y0)
        fp = fn = None                                  # the footprint: widths right at the ground
        for hm in (0.003, 0.007):
            y = y0 + hm / k
            h1 = tree.ray_cast(Vector((xc + 50, y, z)), Vector((-1, 0, 0)))
            h2 = tree.ray_cast(Vector((xc - 50, y, z)), Vector((1, 0, 0)))
            if h1[0]: fp = max(fp or -1e9, h1[0].x - xc)
            if h2[0]: fn = max(fn or -1e9, xc - h2[0].x)
        out.append([(xp or 0) * k, (xn or 0) * k, (top or 0) * k, (fp or 0) * k, (fn or 0) * k])
    # inner/outer: the big toe's side is the inside of the shoe
    prof = [(o[1], o[0], o[2], o[4], o[3]) if inner > 0 else tuple(o) for o in out]   # (outer, inner, top, outer, inner at the ground)
    # The ankle: from the instep back, the shoe's top doesn't follow the leg up.
    cap = prof[int(n * 0.5)][2]
    prof = [(p[0], p[1], min(p[2], cap) if i < n * 0.5 else p[2], p[3], p[4]) for i, p in enumerate(prof)]
    # Smooth, and keep the very ends from collapsing (the round-off below does that).
    def avg(col, r=2):
        vals = [p[col] for p in prof]
        mx = max(vals)
        vals = [max(v, 0.3 * mx) for v in vals]
        return [sum(vals[max(0, i - r):i + r + 1]) / len(vals[max(0, i - r):i + r + 1]) for i in range(n)]
    prof = list(zip(avg(0), avg(1), avg(2), avg(3, 4), avg(4, 4)))
    print("FOOT inner side %s, scale %.4f m/unit, widest %.3f m, instep %.3f m, toes %.3f m" % (
        "+x" if inner > 0 else "-x", k, max(p[0] + p[1] for p in prof), cap, prof[int(n * 0.85)][2]))
    return prof

PROFILE = measure_foot(FOOT)

def at(t, col):
    n = len(PROFILE); f = min(max(t * n - 0.5, 0), n - 1.001); i = int(f); u = f - i
    return PROFILE[i][col] * (1 - u) + PROFILE[i + 1][col] * u

# Following the foot closely made the shoe hug it: the arch pinched the inside in and the shoe looked bent. So the foot
# only gives the key sizes, and smooth curves run through them, with a little more room than a tight fit.
ROOM = 0.005
_tot = [p[0] + p[1] for p in PROFILE]
BALL_T = min((max(range(len(_tot)), key=lambda i: _tot[i]) + 0.5) / len(_tot), 0.68)   # where the foot is widest (spread toes aside)
BALL_W = max(_tot) / 2 + ROOM                                                    # half-width there
HEEL_W = (at(0.15, 0) / 2 + at(0.15, 1) / 2) * 0.9 + ROOM
INSTEP_H = at(0.5, 2) + ROOM
TOE_H = at(0.78, 2) + ROOM
print("SIZES ball at %.2f, ball %.3f m, heel %.3f m, instep %.3f m, toes %.3f m" % (BALL_T, 2 * BALL_W, 2 * HEEL_W, INSTEP_H, TOE_H))

def sides(t, arch=True):
    """The sole's half-widths at t (0 heel .. 1 toe): (+x, the outside of a right shoe; -x, the inside). A footprint,
    drawn: a narrow round heel; the outside runs nearly straight out to the little toe's joint; the inside curves in
    at the arch, then swells to the big toe's joint, further forward; the toe slants back from the big toe."""
    heel = HEEL_W * 0.8
    out = heel + (BALL_W * 0.95 - heel) * smooth(0.18, 0.62, t)
    out *= 1 - 0.42 * smooth(0.62, 1.0, t) ** 1.2
    inn = heel + (BALL_W * 1.06 - heel) * smooth(0.18, 0.72, t)
    if arch: inn -= 0.013 * math.exp(-((t - 0.42) / 0.13) ** 2)           # the arch
    inn *= 1 - 0.12 * smooth(0.72, 1.0, t)
    return out, inn

FLARE = 0.005    # the walls lean out this far by the top edge, so the opening is wide

def uppers(t):
    """Half-widths of the top edge: a streamlined shoe outline (the footprint without its arch), set out by FLARE.
    The walls change from the footprint at the bottom to this at the top."""
    o, i = sides(t)
    so, si = sides(t, arch=False)
    return max(so, o) + FLARE, max(si, i) + FLARE

def height(t):
    """Top of the last: instep height back to the heel, sloping smoothly down to the toes."""
    return INSTEP_H + (TOE_H - INSTEP_H) * smooth(0.38, 0.74, t) - 0.18 * TOE_H * smooth(0.8, 1.0, t)

def ends(t):
    """Round the heel and toe off in plan and in profile."""
    e = 1.0
    if t < 0.13: e = math.sqrt(max(0.0, 1 - ((0.13 - t) / 0.13) ** 2))
    if t > 0.83: e = math.sqrt(max(0.0, 1 - ((t - 0.83) / 0.17) ** 2))
    return e

def topline(t):
    """Faces above this height are cut away. A ballet flat is cut low and long: a heel cup at the back, low sides,
    and a short vamp that only covers the toes (its edge, the throat, is cut in plan: see THROAT)."""
    return 0.03 + 0.009 * (1 - smooth(0.0, 0.4, t))

THROAT = (0.5, 0.7)    # the throat, seen from above, is a round U: it starts closing at the first t, meets at the second

def section(theta, wr, wl, h, t):
    """The cross-section, theta 0 at the top centre round to pi at the bottom. A flat sole the width of the footprint;
    where the shoe is open, walls that rise straight and lean a little out (a U); over the toes, a dome.
    wr is the sole's half-width on the +x side, wl on the -x side."""
    cx, cz = math.sin(theta), math.cos(theta)
    w = wr if cx >= 0 else wl
    vamp = smooth(0.48, 0.72, t)
    ur, ul = uppers(t)
    up = w + ((ur if cx >= 0 else ul) - w) * (1 - vamp)     # half-width at the top of the wall
    p = 0.22 + 0.78 * vamp                    # small: straight walls; 1: a round dome (an ellipse over the toes)
    if cz >= 0: return up * math.copysign(abs(cx) ** p, cx), h * 0.25 + h * 0.75 * cz ** (0.8 + 0.2 * vamp)
    return math.copysign(abs(cx) ** 0.35, cx) * (w + (up - w) * (1 - abs(cz))), h * 0.25 * (1 - abs(cz) ** 0.5)

def last():
    """A foot-shaped shell. Each ring is an arc from the opening's edge on one side, under the sole, up to the edge on
    the other; where the vamp covers the foot the arc closes over the top. So the edge is a smooth curve by construction."""
    bm = bmesh.new()
    N, R = 150, 64
    rings = []
    ts = [0.5 - 0.5 * math.cos(math.pi * i / N) for i in range(N + 1)]     # rings packed closer at the round heel and toe
    ta, tf = THROAT                                    # and many more where the throat's U closes, so its front is round
    # rings spaced evenly along the U's curve (as seen from above), so its round front gets as many as its sides
    curve = [(k / 2000, (1 - (k / 2000) ** 2.5) ** 0.4) for k in range(2001)]
    arc = [0.0]
    for (u0, x0), (u1, x1) in zip(curve, curve[1:]): arc.append(arc[-1] + math.hypot((u1 - u0) * (tf - ta) * L, (x1 - x0) * 0.047))
    extra = []
    for k in range(1, 48):
        want = arc[-1] * k / 48
        extra.append(curve[min(range(len(arc)), key=lambda q: abs(arc[q] - want))][0])
    ts = sorted(set([round(t, 6) for t in ts if not (ta < t < tf)] + [round(ta + (tf - ta) * u, 6) for u in extra if 0 < u < 1]))
    for i, t in enumerate(ts):
        y = (t - 0.5) * L
        (wr, wl), h, e = sides(t), height(t), ends(t)
        zc = h * 0.3
        top = topline(t)
        if top >= h: th0 = 0.0
        else:                           # where the section's height comes down to the topline
            lo, hi = 0.0, math.pi
            for _ in range(40):
                mid = (lo + hi) / 2
                if section(mid, wr, wl, h, t)[1] > top: lo = mid
                else: hi = mid
            th0 = lo
        ta, tf = THROAT
        if t >= tf: th0 = 0.0
        elif t > ta:                    # the throat: the opening narrows as a round U (an ellipse's end), seen from above
            want = section(th0, wr, wl, h, t)[0] * (1 - ((t - ta) / (tf - ta)) ** 2.5) ** 0.4   # a squarish U, round in front
            lo, hi = 0.0, th0
            for _ in range(40):
                mid = (lo + hi) / 2
                if section(mid, wr, wl, h, t)[0] < want: lo = mid
                else: hi = mid
            th0 = lo if want > 0.004 else 0.0      # the last sliver: close it, so the U's front is flat, not a notch
        ring = []
        for j in range(R + 1):
            th = th0 + (2 * math.pi - 2 * th0) * j / R
            x, z = section(th, wr, wl, h, t)
            # the heel is a straight back (rounded in plan only); the toe rounds off in profile too
            ring.append(bm.verts.new((x * e, y, z if t < 0.5 else zc + (z - zc) * e)))
        rings.append(ring)
    for i in range(len(rings) - 1):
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
        t = t0 + (t1 - t0) * (0.5 - 0.5 * math.cos(math.pi * i / N))
        y = (t - 0.5) * L; wr, wl = sides(t); e = ends(t) * scale
        wr, wl = max(wr * e, 0.0005), max(wl * e, 0.0005)
        top.append((bm.verts.new((wr, y, z1)), bm.verts.new((-wl, y, z1))))
        bot.append((bm.verts.new((wr, y, z0)), bm.verts.new((-wl, y, z0))))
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

insole = slab("insole", 0.0035, 0.0045, 0.9, M["insole"], 0.03, 0.95)
sole = slab("sole", -0.002, 0.001, 0.97, M["sole"], 0.0, 1.0)
# The sole isn't flat: the heel sits on a small heel, the arch rises off the ground between heel and ball, and the
# toe springs up. Bend the shoe (upper, insole and sole) along its length; the ground is z = -0.002 (the sole's bottom).
HEEL, SPRING = 0.007, 0.007
def lift(t):
    return HEEL * (1 - smooth(0.16, 0.62, t)) + SPRING * smooth(0.72, 1.0, t) ** 1.7
for o in (shoe, insole, sole):
    for v in o.data.vertices: v.co.z += lift(v.co.y / L + 0.5)
    o.data.update()
# Soften the sole's edge.
bv = sole.modifiers.new("edge", "BEVEL"); bv.width = 0.0012; bv.segments = 2
bpy.context.view_layer.objects.active = sole; bpy.ops.object.modifier_apply(modifier="edge")
# The heel: from the ground up to the lifted sole, a little narrower than the sole, its front edge square.
heel = slab("heel", -0.002, -0.002 + HEEL * 0.92, 0.82, M["sole"], 0.012, 0.2)
bv = heel.modifiers.new("edge", "BEVEL"); bv.width = 0.001; bv.segments = 2
bpy.context.view_layer.objects.active = heel; bpy.ops.object.modifier_apply(modifier="edge")
for o in (insole, sole, heel): o.parent = shoe

# ---------------------------------------------------------------- preview: the pair, on a cushion like the art
def pair_at(x):
    objs = []
    for side in (1, -1):
        for o in [shoe, insole, sole, heel]:
            c = o.copy(); c.data = o.data; sc.collection.objects.link(c)
            c.parent = None; c.matrix_world = o.matrix_world.copy()
            c.location.x += side * 0.055 + x; c.location.z += 0.002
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
