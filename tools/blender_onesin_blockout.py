"""O-03-03 One Sin and Hundreds of Good Deeds: a skull melded with a cross, bound by a crown of thorns.
Modelled from the game's own sprite (docs/ref/onesin_sprite_parts.png): navy cross with flared, chamfered ends and a
light-blue rim, off-white skull, dark red thorn crown at the forehead, separate jaw, dark red inside the mouth.

blender -b --factory-startup -P blender_onesin.py -- <out dir>
Writes preview renders (close-up, and next to a 1.6 m semibot stand-in) and onesin.blend.
Blender: z up, the face looks along +y (the game's front, +z, after export)."""
import bpy, bmesh, math, os, sys
from mathutils import Vector, Matrix

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = os.path.abspath(argv[0]) if argv else os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "docs", "preview")
os.makedirs(OUT, exist_ok=True)

for o in list(bpy.data.objects): bpy.data.objects.remove(o)
sc = bpy.context.scene

def srgb(r, g, b):
    f = lambda v: (v / 255) / 12.92 if v / 255 <= 0.04045 else ((v / 255 + 0.055) / 1.055) ** 2.4
    return (f(r), f(g), f(b), 1)

def mat(name, rgb, rough=0.8, emit=0.0):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = srgb(*rgb)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Specular IOR Level"].default_value = 0.15     # matte, like the sprite's flat paint
    if emit:
        b.inputs["Emission Color"].default_value = srgb(*rgb); b.inputs["Emission Strength"].default_value = emit
    m.diffuse_color = srgb(*rgb)
    return m

M = {
    "bone": mat("bone", (226, 220, 220), 0.7),
    "socket": mat("socket", (8, 6, 8), 1.0),
    "tooth": mat("tooth", (206, 190, 108), 0.5),
    "navy": mat("navy", (14, 18, 46), 0.6),
    "rim": mat("rim", (78, 88, 128), 0.5),
    "thorn": mat("thorn", (118, 22, 24), 0.6),
    "mouth": mat("mouth", (84, 8, 18), 0.9),
    "robot": mat("robot", (150, 152, 158), 0.5),
    "floor": mat("floor", (70, 72, 76), 0.9),
}
outline = bpy.data.materials.new("outline"); outline.use_nodes = True
outline.node_tree.nodes.get("Principled BSDF").inputs["Base Color"].default_value = (0, 0, 0, 1)
outline.use_backface_culling = True

def link(o): sc.collection.objects.link(o); return o

def obj_from_bm(name, bm, mats):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = link(bpy.data.objects.new(name, me))
    for m in mats: me.materials.append(m)
    return o

def ellipsoid(name, c, r, m, seg=48, rings=32):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=rings, radius=1)
    bmesh.ops.transform(bm, matrix=Matrix.Translation(c) @ Matrix.Diagonal((*r, 1)), verts=bm.verts)
    o = obj_from_bm(name, bm, [m])
    for p in o.data.polygons: p.use_smooth = True
    return o

def boolean(target, cutter, op="DIFFERENCE"):
    md = target.modifiers.new("b", "BOOLEAN"); md.object = cutter; md.operation = op; md.solver = "EXACT"
    if op == "DIFFERENCE": md.material_mode = "TRANSFER"   # the cut faces take the cutter's colour
    bpy.context.view_layer.objects.active = target
    bpy.ops.object.modifier_apply(modifier=md.name)
    bpy.data.objects.remove(cutter)

def add_outline(o, t=0.008):
    if outline.name not in o.data.materials: o.data.materials.append(outline)
    md = o.modifiers.new("outline", "SOLIDIFY")
    md.thickness = t; md.offset = 1; md.use_flip_normals = True; md.use_rim = False
    md.material_offset = len(o.data.materials) - 1

# ---------------------------------------------------------------- skull
# Big round cranium; the face is the lower part, narrower, tapering to a small row of teeth (as in the sprite).
skull = ellipsoid("onesin_skull", (0, 0, 0), (0.25, 0.25, 0.27), M["bone"], 96, 64)
for c, r in [((0, 0.07, -0.14), (0.175, 0.165, 0.15)),            # face
             ((0, 0.1, -0.22), (0.125, 0.125, 0.075)),            # upper jaw, carrying the teeth
             ((0.12, 0.12, -0.135), (0.05, 0.045, 0.028)),        # cheekbones: flat, subtle
             ((-0.12, 0.12, -0.135), (0.05, 0.045, 0.028))]:
    boolean(skull, ellipsoid("part", c, r, M["bone"]), "UNION")

def prism(name, pts, y0, y1):
    """A 2D outline in the x-z plane pushed through from y0 to y1: the cutters for eyes and nose."""
    bm = bmesh.new()
    f = bm.faces.new([bm.verts.new((x, y0, z)) for x, z in pts])
    ext = bmesh.ops.extrude_face_region(bm, geom=[f])
    bmesh.ops.translate(bm, vec=(0, y1 - y0, 0), verts=[v for v in ext["geom"] if isinstance(v, bmesh.types.BMVert)])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return obj_from_bm(name, bm, [M["socket"]])

def oval(cx, cz, rx, rz, tilt, n=40):
    t = math.radians(tilt)
    return [(cx + rx * math.cos(a) * math.cos(t) - rz * math.sin(a) * math.sin(t),
             cz + rx * math.cos(a) * math.sin(t) + rz * math.sin(a) * math.cos(t))
            for a in (2 * math.pi * i / n for i in range(n))]

def heart(cx, cz, w, h, n=48):
    """Upside-down heart: the point at the top, the two lobes below (the nose hole in the sprite)."""
    pts = []
    for i in range(n):
        t = 2 * math.pi * i / n
        x = 16 * math.sin(t) ** 3
        z = 13 * math.cos(t) - 5 * math.cos(2 * t) - 2 * math.cos(3 * t) - math.cos(4 * t)
        pts.append((cx + x / 32 * w, cz - z / 30 * h))
    return pts[::-1]

def grow(poly, k=1.04):
    """The outline a touch bigger, so the cut's own walls (which lie exactly on it) count as inside."""
    cx = sum(x for x, _ in poly) / len(poly); cz = sum(z for _, z in poly) / len(poly)
    return [(cx + (x - cx) * k, cz + (z - cz) * k) for x, z in poly]

def inside(pt, poly):
    x, z = pt; ins = False
    for i in range(len(poly)):
        (x1, z1), (x2, z2) = poly[i], poly[i - 1]
        if (z1 > z) != (z2 > z) and x < x1 + (z - z1) * (x2 - x1) / (z2 - z1): ins = not ins
    return ins

# wide horizontal ovals, low on the face, tilted down at the outer corners; the nose between and below them
HOLES = [oval(s * 0.09, -0.085, 0.08, 0.056, s * -8) for s in (-1, 1)] + [heart(0, -0.17, 0.075, 0.072)]
for poly in HOLES: boolean(skull, prism("cut", poly, 0.08, 0.4))
mouth_cut = ((0, 0.1, -0.29), (0.11, 0.11, 0.03))
boolean(skull, ellipsoid("cut", *mouth_cut, M["mouth"]))
for p in skull.data.polygons: p.use_smooth = p.material_index == 0
# the inside of the mouth, dark red (the red splotch in the sprite): seen when the jaw drops
mouth_in = ellipsoid("onesin_mouth", (0, 0.06, -0.25), (0.1, 0.1, 0.04), M["mouth"])

def teeth(name, z, n=12, r=0.105, span=62, y0=0.07, h=0.024):
    """Small, square, olive-gold teeth in a thin row, a hair apart."""
    bm = bmesh.new()
    w = 2 * r * math.sin(math.radians(span / n)) * 0.86
    for i in range(n):
        a = math.radians(-span + 2 * span * (i + 0.5) / n)
        g = bmesh.ops.create_cube(bm, size=1)["verts"]
        m = Matrix.Translation((r * math.sin(a), y0 + r * math.cos(a), z)) @ Matrix.Rotation(-a, 4, "Z") @ Matrix.Diagonal((w, 0.022, h, 1))
        bmesh.ops.transform(bm, verts=g, matrix=m)
    return obj_from_bm(name, bm, [M["tooth"]])

upper = teeth("onesin_teeth_up", -0.283)

# ---------------------------------------------------------------- jaw (its own part: it can open and chatter)
def jaw_mesh():
    bm = bmesh.new()
    # a thin U under the teeth, closed at the chin; the rami rise steeply at the back to the hinge
    ring = []
    N = 28
    for i in range(N + 1):
        a = math.radians(-112 + 224 * i / N)
        back = max(0.0, abs(math.degrees(a)) - 62) / 50
        rr = 0.112 + 0.03 * back
        x, y = rr * math.sin(a), 0.07 + 0.11 * math.cos(a) - 0.03 * back
        top = -0.296 + 0.13 * back ** 1.6
        bot = -0.335 + 0.02 * back
        ring.append((x, y, top, bot, a))
    rows = []
    for x, y, top, bot, a in ring:
        nx, ny = math.sin(a), math.cos(a)
        t = 0.016
        rows.append([bm.verts.new((x + nx * t, y + ny * t, top)), bm.verts.new((x + nx * t, y + ny * t, bot)),
                     bm.verts.new((x - nx * t, y - ny * t, bot)), bm.verts.new((x - nx * t, y - ny * t, top))])
    for i in range(N):
        for k in range(4):
            bm.faces.new((rows[i][k], rows[i + 1][k], rows[i + 1][(k + 1) % 4], rows[i][(k + 1) % 4]))
    bm.faces.new(rows[0][::-1]); bm.faces.new(rows[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm

jaw = obj_from_bm("onesin_jaw", jaw_mesh(), [M["bone"]])
mod = jaw.modifiers.new("sub", "SUBSURF"); mod.levels = 1; mod.render_levels = 1
for p in jaw.data.polygons: p.use_smooth = True
lower = teeth("onesin_teeth_low", -0.307, y0=0.068, r=0.1)
# tongue-floor that drops with the jaw, and a back wall, so an open mouth is dark red inside, not see-through
mouth_floor = ellipsoid("onesin_mouth_floor", (0, 0.06, -0.318), (0.1, 0.11, 0.016), M["mouth"])
mouth_back = ellipsoid("onesin_mouth_back", (0, 0.02, -0.28), (0.12, 0.07, 0.05), M["mouth"])


# ---------------------------------------------------------------- cross
def arm(name, L, h, H, f, depth, rot):
    """One arm of the cross along +u: bar half-height h, flaring to H over the last f metres, chamfered corners.
    Light-blue prism with a navy panel inset on front and back."""
    pts = [(0, -h), (L - f, -h), (L - 0.025, -H), (L, -H + 0.035), (L, H - 0.035), (L - 0.025, H), (L - f, h), (0, h)]
    bm = bmesh.new()
    vs = [bm.verts.new((u, -depth / 2, v)) for u, v in pts]
    f0 = bm.faces.new(vs)
    ext = bmesh.ops.extrude_face_region(bm, geom=[f0])
    top = [e for e in ext["geom"] if isinstance(e, bmesh.types.BMFace)][0]
    bmesh.ops.translate(bm, vec=(0, depth, 0), verts=top.verts)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for fc in bm.faces: fc.material_index = 1
    caps = [fc for fc in bm.faces if abs(fc.normal.y) > 0.9]
    r = bmesh.ops.inset_individual(bm, faces=caps, thickness=0.02, depth=0.006)
    for fc in caps: fc.material_index = 0
    o = obj_from_bm(name, bm, [M["navy"], M["rim"]])
    o.matrix_world = rot
    return o

BAR_Z, BAR_Y, DEPTH = 0.045, -0.03, 0.09
cross = [
    arm("onesin_cross_r", 0.53, 0.062, 0.15, 0.17, DEPTH, Matrix.Translation((0, BAR_Y, BAR_Z))),
    arm("onesin_cross_l", 0.53, 0.062, 0.15, 0.17, DEPTH, Matrix.Translation((0, BAR_Y, BAR_Z)) @ Matrix.Rotation(math.pi, 4, "Y")),
    arm("onesin_cross_t", 0.56, 0.07, 0.135, 0.16, DEPTH, Matrix.Translation((0, BAR_Y, BAR_Z)) @ Matrix.Rotation(-math.pi / 2, 4, "Y")),
]

# ---------------------------------------------------------------- crown of thorns
def crown():
    """Two thick vines in a loose zig-zag round the forehead, crossing each other, with big triangular thorns;
    on the viewer's right (-x) one loops round the cross arm, as in the sprite."""
    import random; random.seed(5)
    z0, rx, ry = 0.075, 0.25, 0.25
    objs, path = [], []
    def strand(name, pts, cyclic, r=0.013):
        cu = bpy.data.curves.new(name, "CURVE"); cu.dimensions = "3D"; cu.bevel_depth = r; cu.bevel_resolution = 3
        sp = cu.splines.new("NURBS"); sp.points.add(len(pts) - 1)
        for i, p in enumerate(pts): sp.points[i].co = (*p, 1)
        sp.use_cyclic_u = cyclic; sp.use_endpoint_u = not cyclic; sp.order_u = 4
        o = link(bpy.data.objects.new(name, cu)); cu.materials.append(M["thorn"]); objs.append(o)
        path.extend(pts)
    for s, ph in enumerate((0.0, math.pi)):
        pts = []
        for i in range(80):
            t = 2 * math.pi * i / 80
            k = 5 * t + ph
            z = z0 + 0.04 * math.sin(k) - 0.015 * math.cos(t)
            rad = 1.035 + 0.025 * math.cos(k)
            sx = math.sqrt(max(0.0, 1 - (z / 0.27) ** 2))              # hug the cranium at that height
            pts.append((rx * sx * rad * math.sin(t), ry * sx * rad * math.cos(t), z))
        strand(f"vine{s}", pts, True)
    # the loop round the arm on the viewer's right: a short coil, x from -0.24 to -0.36
    coil = []
    for i in range(40):
        t = i / 39
        a = 2 * math.pi * 1.6 * t
        coil.append((-0.235 - 0.13 * t, BAR_Y + 0.085 * math.cos(a), BAR_Z + 0.09 * math.sin(a)))
    strand("coil", coil, False, 0.012)
    # thorns: flat triangular spikes leaning along the vine
    bm = bmesh.new()
    for i in range(0, len(path), 3):
        p = Vector(path[i]); q = Vector(path[(i + 1) % len(path)])
        along = (q - p).normalized() if (q - p).length > 1e-6 else Vector((1, 0, 0))
        out = Vector((p.x, p.y - BAR_Y * 0, 0)).normalized() if abs(p.x) < 0.24 else (p - Vector((p.x, BAR_Y, BAR_Z))).normalized()
        side = out.cross(along).normalized()
        d = (out * random.uniform(0.2, 1.0) + side * random.uniform(-1, 1) + along * random.uniform(-0.6, 0.6)).normalized()
        L, wb = random.uniform(0.035, 0.06), random.uniform(0.012, 0.018)
        base = p + d * 0.01
        perp = d.cross(along).normalized() if d.cross(along).length > 1e-4 else side
        a = bm.verts.new(base - along * wb); b = bm.verts.new(base + along * wb)
        c = bm.verts.new(base + d * L); e = bm.verts.new(base + perp * 0.006); f = bm.verts.new(base - perp * 0.006)
        for tri in ((a, b, c), (a, e, c), (e, b, c), (b, f, c), (f, a, c), (a, f, b), (b, e, a)):
            try: bm.faces.new(tri)
            except ValueError: pass
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    objs.append(obj_from_bm("thorns", bm, [M["thorn"]]))
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.convert(target="MESH")
    bpy.ops.object.join()
    c = bpy.context.view_layer.objects.active; c.name = "onesin_crown"
    return c


crown_o = crown()

PARTS = [skull, upper, jaw, lower, mouth_in, mouth_floor, mouth_back, crown_o] + cross
for o in PARTS:
    add_outline(o, 0.006 if o in (crown_o, upper, lower) else 0.01)

root = link(bpy.data.objects.new("OneSin", None))
for o in PARTS: o.parent = root

# ---------------------------------------------------------------- scene
bpy.ops.mesh.primitive_plane_add(size=30); fl = bpy.context.object; fl.data.materials.append(M["floor"])

def semibot(x):
    """A stand-in for REPO's semibot: 1.6 m tall, a round head on a short body."""
    parts = []
    bpy.ops.mesh.primitive_cylinder_add(radius=0.05, depth=0.6, location=(x, 0, 0.3)); parts.append(bpy.context.object)
    bpy.ops.mesh.primitive_uv_sphere_add(radius=0.3, location=(x, 0, 0.85)); parts.append(bpy.context.object)
    bpy.context.object.scale = (1, 0.8, 0.9)
    bpy.ops.mesh.primitive_uv_sphere_add(radius=0.33, location=(x, 0, 1.27)); parts.append(bpy.context.object)
    for p in parts:
        p.data.materials.append(M["robot"])
        for f in p.data.polygons: f.use_smooth = True
    return parts

sc.render.engine = "BLENDER_EEVEE" if "BLENDER_EEVEE" in [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items] else "BLENDER_EEVEE_NEXT"
sc.render.resolution_x, sc.render.resolution_y = 1000, 1000
sc.view_settings.view_transform = "Standard"
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
w.node_tree.nodes["Background"].inputs[0].default_value = (0.05, 0.05, 0.06, 1)
w.node_tree.nodes["Background"].inputs[1].default_value = 1.0

def light(loc, energy, size=2):
    L = bpy.data.lights.new("l", "AREA"); L.energy = energy; L.size = size
    o = link(bpy.data.objects.new("l", L)); o.location = loc
    o.rotation_euler = (Vector((0, 0, 1.0)) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
light((2, 3, 3), 600); light((-3, 2, 2), 250); light((0, -3, 3), 300)

cam = link(bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))); sc.camera = cam

def shot(name, loc, target, lens):
    cam.location = loc; cam.data.lens = lens
    cam.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    sc.render.filepath = os.path.join(OUT, name); bpy.ops.render.render(write_still=True)

# close-up, front three-quarter, floor hidden
fl.hide_render = True
root.location = (0, 0, 1.0)
shot("onesin_front.png", (-0.75, 2.6, 1.2), (0, 0, 0.95), 55)
jaw.rotation_euler = (0, 0, 0)
# jaw open: hinge at the back of the jaw
for o in (jaw, lower, mouth_floor):
    o.matrix_parent_inverse = Matrix.Identity(4)
pivot = Vector((0, -0.03, -0.18))
open_m = Matrix.Translation(pivot) @ Matrix.Rotation(math.radians(-25), 4, "X") @ Matrix.Translation(-pivot)
for o in (jaw, lower, mouth_floor): o.matrix_basis = open_m
upper.hide_render = False
shot("onesin_jaw_open.png", (0.0, 2.4, 0.95), (0, 0, 0.92), 60)
for o in (jaw, lower, mouth_floor): o.matrix_basis = Matrix.Identity(4)
# with a semibot, him floating at head height
fl.hide_render = False
root.location = (0, 0, 1.45)
semibot(-0.9)
shot("onesin_with_semibot.png", (1.2, 5.2, 1.6), (-0.4, 0, 1.0), 40)

bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "onesin.blend"))
print("done")
