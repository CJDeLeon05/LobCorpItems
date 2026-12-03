"""O-03-03 One Sin and Hundreds of Good Deeds: a skull melded with a cross, bound by a crown of thorns.
Modelled from the game's own sprite (docs/ref/onesin_sprite_parts.png): navy cross with flared, chamfered ends and a
light-blue rim, off-white skull, dark red thorn crown at the forehead, separate jaw, dark red inside the mouth.

blender -b --factory-startup -P blender_onesin.py -- <skull .glb> <out dir>
The skull is "Skull" by Vladimir Petkovic (CC0), KhronosGroup/glTF-Sample-Assets Models/ScatteringSkull.
Writes preview renders (close-up, and next to a 1.6 m semibot stand-in) and onesin.blend.
Blender: z up, the face looks along +y (the game's front, +z, after export)."""
import bpy, bmesh, math, os, sys
from mathutils import Vector, Matrix

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
HERE = os.path.dirname(os.path.abspath(__file__))
SKULL = os.path.abspath(argv[0]) if argv else os.path.join(HERE, "..", "source", "skull", "ScatteringSkull.glb")
OUT = os.path.abspath(argv[1]) if len(argv) > 1 else os.path.join(HERE, "..", "docs", "preview")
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
    "bone": mat("bone", (224, 210, 178), 0.85),
    "socket": mat("socket", (6, 5, 6), 1.0),
    # old bone: mottled ivory, yellowed and browned toward the seams and hollows
    "bone_light": mat("bone_light", (240, 232, 212), 0.85),
    "bone_stain": mat("bone_stain", (205, 188, 152), 0.85),
    "bone_dark": mat("bone_dark", (160, 138, 100), 0.9),
    "bone_deep": mat("bone_deep", (112, 92, 64), 0.9),
    "tooth": mat("tooth", (206, 190, 108), 0.5),
    "navy": mat("navy", (14, 18, 46), 0.6),
    "rim": mat("rim", (78, 88, 128), 0.5),
    "thorn": mat("thorn", (118, 22, 24), 0.6),
    "mouth": mat("mouth", (84, 8, 18), 0.9),
    "robot": mat("robot", (150, 152, 158), 0.5),
    "floor": mat("floor", (70, 72, 76), 0.9),
}
M["socket"].node_tree.nodes.get("Principled BSDF").inputs["Specular IOR Level"].default_value = 0.0   # no shine: a hole, not an eyeball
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
# A real skull ("Skull" by Vladimir Petkovic, CC0, Khronos glTF sample assets), cut into skull and jaw at the bite,
# decimated for the game, turned to face +y and scaled up. Holes (eyes, nose, gaps) go black where little light gets in,
# the teeth olive-gold, as in the sprite.
K, Z0G = 2.4, 0.14                     # scale; the source height (just below the brow) that becomes our z = 0
SPLIT_JAW = False                      # True: cut the jaw off so it can open (rough round the hinges); False: the skull whole
bpy.ops.import_scene.gltf(filepath=SKULL)
src = [o for o in bpy.context.scene.objects if o.type == "MESH"][0]
bpy.context.view_layer.objects.active = src; src.select_set(True)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
src.data.materials.clear()
dec = src.modifiers.new("dec", "DECIMATE"); dec.ratio = 0.25
bpy.ops.object.modifier_apply(modifier=dec.name)
me = src.data
me.transform(Matrix.Diagonal((-K, -K, K, 1)) @ Matrix.Translation((0, 0, -Z0G)))   # face to +y; flips x too, so it stays right-handed
for p in me.polygons: p.use_smooth = True
for m in (M["bone"], M["socket"], M["tooth"], M["bone_light"], M["bone_stain"], M["bone_dark"], M["bone_deep"]): me.materials.append(m)

def g(v):
    """Our coordinates back to the source skull's (metres, face toward -y), where the cut and tooth rules were measured."""
    return (-v.x / K, -v.y / K, v.z / K + Z0G)

def in_jaw(c):
    x, y, z = g(c)
    if y < -0.085: return z < 0.068                                           # chin and front teeth: below the bite
    if y < -0.012: return abs(x) > 0.03 and z < 0.068 + (y + 0.085) * 0.45    # the rami rise to the hinge at the sides
    return False

def is_tooth(c):
    """The crowns, measured on the source skull: from the lower gum (6.1 cm up) to the upper gum, which is highest at
    the front teeth (8.5 cm) and lower toward the back; only inside the dental arch."""
    x, y, z = g(c)
    upper_gum = max(0.077, 0.0855 - 0.28 * abs(x))
    lower_gum = 0.0605 if abs(x) < 0.022 else 0.057 if abs(x) < 0.04 else 0.052             # past the front teeth the lower crowns reach lower
    return lower_gum < z < upper_gum and y < -0.035 and abs(x) < (0.034 if y < -0.135 else 0.056 if y < -0.075 else 0.047)

# eye sockets and nose hole, seen from the front (source x, z): centre and radii. Everything behind the rim is black.
HOLES = [((0.045, 0.163), (0.031, 0.023), -0.112), ((-0.045, 0.163), (0.031, 0.023), -0.112), ((0.0, 0.113), (0.012, 0.019), -0.125)]
def in_hole(c):
    x, y, z = g(c)
    # only the socket itself, from the rim a few cm in: the back of the skull lines up with the holes too
    return any(((x - hx) / rx) ** 2 + ((z - hz) / rz) ** 2 < 1 and rim < y < rim + 0.06 for (hx, hz), (rx, rz), rim in HOLES)

# how open each face is: rays out over its hemisphere; the ones that get away
from mathutils.bvhtree import BVHTree
import random
random.seed(1)
bvh = BVHTree.FromPolygons([v.co.copy() for v in me.vertices], [tuple(p.vertices) for p in me.polygons])
dirs = []
while len(dirs) < 14:
    d = Vector((random.gauss(0, 1), random.gauss(0, 1), random.gauss(0, 1)))
    if d.length > 1e-3: dirs.append(d.normalized())
# how hollow each spot is: a vertex sunk below its neighbours (along its normal) is in a seam or a hollow
import numpy as np
from mathutils import noise
nv = len(me.vertices)
co = np.empty(nv * 3); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
nrm = np.empty(nv * 3); me.vertices.foreach_get("normal", nrm); nrm = nrm.reshape(-1, 3)
ed = np.empty(len(me.edges) * 2, int); me.edges.foreach_get("vertices", ed); ed = ed.reshape(-1, 2)
acc = np.zeros((nv, 3)); cnt = np.zeros(nv)
for a, b in ((0, 1), (1, 0)):
    np.add.at(acc, ed[:, a], co[ed[:, b]]); np.add.at(cnt, ed[:, a], 1)
sink = ((acc / np.maximum(cnt, 1)[:, None] - co) * nrm).sum(1)        # metres; + is hollow
for _ in range(3):                                                      # spread it a little
    a2 = np.zeros(nv); np.add.at(a2, ed[:, 0], sink[ed[:, 1]]); np.add.at(a2, ed[:, 1], sink[ed[:, 0]])
    sink = 0.5 * sink + 0.5 * a2 / np.maximum(cnt, 1)
def aged(p):
    """One of the bone shades for an outside face: patchy staining plus dirt in the hollows."""
    c = p.center
    h = sum(sink[v] for v in p.vertices) / len(p.vertices)
    stain = noise.noise(c * 9) * 0.6 + noise.noise(c * 28) * 0.35 + noise.noise(c * 70) * 0.2
    v = stain + h * 1400
    return 3 if v < -0.55 else 0 if v < -0.05 else 4 if v < 0.4 else 5 if v < 0.8 else 6

for p in me.polygons:
    if not SPLIT_JAW:                  # whole skull: just colour it; the plugs below make the eyes and nose black
        p.material_index = 1 if in_hole(p.center) else (2 if is_tooth(p.center) else aged(p))
        continue
    n = p.normal; o = p.center + n * 0.003
    free = 0; tot = 0
    for d in dirs:
        if d.dot(n) < 0: d = -d
        tot += 1
        if bvh.ray_cast(o, d, 0.25)[0] is None: free += 1
    open_ = free / tot
    p.material_index = 1 if open_ < 0.22 else (2 if is_tooth(p.center) else 0)

# split off the jaw
bm = bmesh.new(); bm.from_mesh(me)
jaw_faces = [f for f in bm.faces if SPLIT_JAW and in_jaw(f.calc_center_median())]
jbm = bmesh.new()
vmap = {}
for f in jaw_faces:
    vs = []
    for v in f.verts:
        if v not in vmap: vmap[v] = jbm.verts.new(v.co)
        vs.append(vmap[v])
    nf = jbm.faces.new(vs); nf.material_index = f.material_index; nf.smooth = True
bmesh.ops.delete(bm, geom=jaw_faces, context="FACES")
bm.to_mesh(me); bm.free()
skull = src; skull.name = "onesin_skull"
jaw = obj_from_bm("onesin_jaw", jbm, [M["bone"], M["socket"], M["tooth"]])
print("skull faces", len(skull.data.polygons), "jaw faces", len(jaw.data.polygons))

# inside the mouth, dark red (the red splotch in the sprite), so an open mouth isn't see-through
mouth_in = ellipsoid("onesin_mouth", (0, 0.17, -0.165), (0.1, 0.14, 0.03), M["mouth"])
mouth_floor = ellipsoid("onesin_mouth_floor", (0, 0.17, -0.2), (0.09, 0.13, 0.015), M["mouth"])
mouth_back = ellipsoid("onesin_mouth_back", (0, 0.07, -0.17), (0.1, 0.05, 0.045), M["mouth"])
# black inside the braincase, so what shows through the eyes and nose is dark, not the far side of the skull
dark = ellipsoid("onesin_dark", (0, 0.0, 0.03), (0.15, 0.17, 0.13), M["socket"])
# solid black in the eye sockets and the nose hole, as in the sprite: a plug just behind each rim
# deep at the back of each socket, so the holes read as hollow (no light coming through from inside the skull)
plugs = [ellipsoid("onesin_eye", (s * 0.108, 0.13, 0.048), (0.07, 0.04, 0.05), M["socket"]) for s in (-1, 1)]
plugs.append(ellipsoid("onesin_nose", (0, 0.2, -0.065), (0.035, 0.035, 0.045), M["socket"]))
JAW_PIVOT = Vector((0, 0.03, -0.11))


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

BAR_Z, BAR_Y, DEPTH = 0.075, 0.0, 0.09
cross = [
    arm("onesin_cross_r", 0.53, 0.062, 0.15, 0.17, DEPTH, Matrix.Translation((0, BAR_Y, BAR_Z))),
    arm("onesin_cross_l", 0.53, 0.062, 0.15, 0.17, DEPTH, Matrix.Translation((0, BAR_Y, BAR_Z)) @ Matrix.Rotation(math.pi, 4, "Y")),
    arm("onesin_cross_t", 0.56, 0.07, 0.135, 0.16, DEPTH, Matrix.Translation((0, BAR_Y, BAR_Z)) @ Matrix.Rotation(-math.pi / 2, 4, "Y")),
    # the bottom arm: shorter, no flare, just a chamfered end; it shows below and behind the jaw
    arm("onesin_cross_b", 0.52, 0.07, 0.07, 0.03, DEPTH, Matrix.Translation((0, BAR_Y, BAR_Z)) @ Matrix.Rotation(math.pi / 2, 4, "Y")),
]

# ---------------------------------------------------------------- crown of thorns
def crown():
    """Two thick vines in a loose zig-zag round the forehead, crossing each other, with big triangular thorns;
    with a coil round each arm of the cross."""
    import random; random.seed(5)
    z0 = 0.15
    # built level in the world, round the head as it finally sits (after the pitch below), not tilted with it
    sk = BVHTree.FromObject(skull, bpy.context.evaluated_depsgraph_get())
    W = skull.matrix_world; Wi = W.inverted(); W3 = W.to_3x3(); Wi3 = Wi.to_3x3()
    def surface(t, z):
        d = Vector((math.sin(t), math.cos(t), 0))
        o = Vector((0, 0, z)) + d * 1.0
        hit = sk.ray_cast(Wi @ o, (Wi3 @ -d).normalized(), 2.0)[0]
        return (W @ hit - Vector((0, 0, z))).length if hit else 0.25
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
            z = z0 + 0.04 * math.sin(k)
            r = surface(t, z) + 0.009 + 0.004 * math.cos(k)       # snug on the bone
            pts.append((r * math.sin(t), r * math.cos(t), z))
        strand(f"vine{s}", pts, True)
    ncrown = len(path)                        # the points before this are the crown's, after it the coils'
    for side in (-1, 1):                      # a coil round each arm, starting right against the side of the skull
        x0 = surface(side * math.pi / 2, BAR_Z) - 0.01
        coil = []
        for i in range(40):
            t = i / 39
            a = 2 * math.pi * 1.6 * t
            coil.append((side * (x0 + 0.11 * t), BAR_Y + 0.058 * math.cos(a), BAR_Z + 0.075 * math.sin(a)))
        strand("coil%d" % side, coil, False, 0.012)
    # thorns: flat triangular spikes leaning along the vine
    bm = bmesh.new()
    for i in range(0, len(path), 3):
        p = Vector(path[i]); q = Vector(path[(i + 1) % len(path)])
        along = (q - p).normalized() if (q - p).length > 1e-6 else Vector((1, 0, 0))
        out = Vector((p.x, p.y - BAR_Y * 0, 0)).normalized() if i < ncrown else (p - Vector((p.x, BAR_Y, BAR_Z))).normalized()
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


PARTS = [skull, jaw, mouth_in, mouth_floor, mouth_back, dark] + plugs + cross
if not SPLIT_JAW:
    for o in (jaw, mouth_in, mouth_floor, mouth_back): bpy.data.objects.remove(o)
    PARTS = [skull, dark] + plugs + cross
for o in cross: add_outline(o, 0.008)       # outline on the cross and crown only: on the skull it shows along its seams

# The source skull leans back, chin out: turn the head (and all that's fitted to it) chin-down to sit upright in the cross.
HEAD_PITCH = 18.0
HEAD_PIVOT = Vector((0, 0.0, -0.05))
R = Matrix.Translation(HEAD_PIVOT) @ Matrix.Rotation(math.radians(-HEAD_PITCH), 4, "X") @ Matrix.Translation(-HEAD_PIVOT)
for o in PARTS:
    if o not in cross: o.matrix_world = R @ o.matrix_world
bpy.context.view_layer.update()
crown_o = crown(); add_outline(crown_o, 0.006); PARTS.append(crown_o)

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

# close-up from the sprite's angle, jaw a little open as in the sprite; then front with the jaw wide open
fl.hide_render = True
root.location = (0, 0, 1.0)
if SPLIT_JAW:
    for o in (jaw, mouth_floor): o.matrix_parent_inverse = Matrix.Identity(4)
def jaw_open(deg):
    if not SPLIT_JAW: return
    m = Matrix.Translation(JAW_PIVOT) @ Matrix.Rotation(math.radians(-deg), 4, "X") @ Matrix.Translation(-JAW_PIVOT)
    for o in (jaw, mouth_floor): o.matrix_basis = m
jaw_open(9)
shot("onesin_front.png", (0.75, 2.6, 1.2), (0, 0, 0.95), 55)
jaw_open(24)
shot("onesin_jaw_open.png" if SPLIT_JAW else "onesin_face.png", (0.0, 2.4, 0.95), (0, 0, 0.92), 60)
jaw_open(0)
shot("onesin_side.png", (2.8, 0.0, 0.95), (0, 0, 0.95), 55)       # from his left: is the skull upright in the cross?
shot("onesin_back.png", (0.4, -2.6, 1.1), (0, 0, 0.95), 55)
# with a semibot, him floating at head height
fl.hide_render = False
root.location = (0, 0, 1.45)
semibot(-0.9)
shot("onesin_with_semibot.png", (1.2, 5.2, 1.6), (-0.4, 0, 1.0), 40)

bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "onesin.blend"))
print("done")
