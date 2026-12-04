"""T-09-94 You Must Be Happy: the machine, a booth you stand in. A round metal floor and a round metal cap joined by a
waisted ring of thin rods (the shape of Lethal Company's ship teleporter, which the user pointed to), and on the cap
the riveted box from the game's portrait (docs/ref/happy_panel.png), whose screen the game lights with YES or NO.

blender -b --factory-startup -P blender_happy.py
Writes docs/preview/happy*.png and docs/preview/happy.blend, with one root for the exporter:
  Happy   the machine (origin: the floor, under its middle)
Blender: z up, the screen faces -y. The screen's glass: x -SW/2..SW/2, z SZ0..SZ1, at y = SCREEN_Y (the game puts the
words there).
"""
import bpy, bmesh, math, os
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "..", "docs", "preview")
REF = os.path.join(HERE, "..", "docs", "ref")
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
sc = bpy.context.scene

R = 0.55                         # the floor's and cap's radius
BASE_H, RODS_TOP, CAP_H = 0.12, 1.85, 0.14
BOX_W, BOX_H, BOX_D = 0.66, 0.41, 0.3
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
# the portrait's greys
steel = mat("steel", (128, 128, 130), 0.55); dark = mat("dark", (62, 62, 66), 0.6); light = mat("light", (168, 168, 170), 0.45)
black = mat("black", (14, 14, 15), 0.7, 0.0)
panel = bpy.data.materials.new("panel"); panel.use_nodes = True
tx = panel.node_tree.nodes.new("ShaderNodeTexImage"); tx.image = bpy.data.images.load(os.path.join(REF, "happy_panel.png"))
pb = panel.node_tree.nodes["Principled BSDF"]; pb.inputs["Metallic"].default_value = 0.5; pb.inputs["Roughness"].default_value = 0.5
panel.node_tree.links.new(tx.outputs["Color"], pb.inputs["Base Color"])

parts = []
def disc(name, z0, z1, r, m, seg=48, bevel=0.012):
    bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r, radius2=r, depth=z1 - z0)
    bmesh.ops.translate(bm, vec=(0, 0, (z0 + z1) / 2), verts=bm.verts)
    if bevel: bmesh.ops.bevel(bm, geom=[e for e in bm.edges if len(e.link_faces) == 2 and abs(e.link_faces[0].normal.z) > 0.9 or abs(e.link_faces[1].normal.z) > 0.9], offset=bevel, segments=2, affect="EDGES")
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); me.materials.append(m)
    for p in me.polygons: p.use_smooth = abs(p.normal.z) < 0.9
    o = link(bpy.data.objects.new(name, me)); parts.append(o); return o
def tube(name, pts, r, m, seg=8):
    bm = bmesh.new(); rings = []
    for i, p in enumerate(pts):
        t = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        a = t.cross(Vector((1, 0, 0))).normalized(); b = t.cross(a)
        rings.append([bm.verts.new(p + (a * math.cos(2 * math.pi * k / seg) + b * math.sin(2 * math.pi * k / seg)) * r) for k in range(seg)])
    for i in range(len(rings) - 1):
        for k in range(seg):
            bm.faces.new((rings[i][k], rings[i][(k + 1) % seg], rings[i + 1][(k + 1) % seg], rings[i + 1][k]))
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); me.materials.append(m)
    for p in me.polygons: p.use_smooth = True
    o = link(bpy.data.objects.new(name, me)); parts.append(o); return o

# the floor: a thick round plate, a darker ring let into it, rivets round its rim
disc("base", 0.0, BASE_H, R, steel)
disc("base_ring", BASE_H - 0.004, BASE_H + 0.006, R * 0.86, dark, bevel=0)
disc("base_plate", BASE_H, BASE_H + 0.01, R * 0.78, light, bevel=0)
# the cap, the same, upside down
disc("cap", RODS_TOP, RODS_TOP + CAP_H, R, steel)
disc("cap_ring", RODS_TOP - 0.008, RODS_TOP + 0.004, R * 0.86, dark, bevel=0)
for k in range(16):
    a = 2 * math.pi * k / 16
    for z in (BASE_H * 0.55, RODS_TOP + CAP_H * 0.5):
        bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=8, v_segments=5, radius=0.012)
        bmesh.ops.translate(bm, vec=(R * math.cos(a), R * math.sin(a), z), verts=bm.verts)
        me = bpy.data.meshes.new("rivet"); bm.to_mesh(me); bm.free(); me.materials.append(dark)
        parts.append(link(bpy.data.objects.new("rivet", me)))
# the rods: a waisted ring of them, floor to cap, leaving the front open to step in
for k in range(10):
    a = 2 * math.pi * (k + 0.5) / 10 - math.pi / 2
    if abs(math.atan2(math.sin(a + math.pi / 2), math.cos(a + math.pi / 2))) < 0.45: continue      # the way in, at the front
    pts = []
    for i in range(13):
        s = i / 12; z = BASE_H + (RODS_TOP - BASE_H) * s
        r = R * 0.9 * (1 - 0.18 * math.sin(math.pi * s))
        pts.append(Vector((r * math.cos(a), r * math.sin(a), z)))
    tube("rod", pts, 0.011, light)
# the box on top, the portrait's panel on its front
bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1)
bmesh.ops.scale(bm, vec=(BOX_W, BOX_D, BOX_H), verts=bm.verts)
z0 = RODS_TOP + CAP_H
bmesh.ops.translate(bm, vec=(0, -R + BOX_D / 2 + 0.04, z0 + BOX_H / 2), verts=bm.verts)
uv = bm.loops.layers.uv.new("UVMap")
for f in bm.faces:
    front = f.normal.y < -0.9
    f.material_index = 1 if front else 0
    for l in f.loops:
        l[uv].uv = ((l.vert.co.x + BOX_W / 2) / BOX_W, (l.vert.co.z - z0) / BOX_H) if front else (0.5, 0.5)
me = bpy.data.meshes.new("box"); bm.to_mesh(me); bm.free(); me.materials.append(steel); me.materials.append(panel)
box = link(bpy.data.objects.new("box", me)); parts.append(box)
SCREEN_Y = -R + 0.04 - 0.002
print("SCREEN", "y", round(SCREEN_Y, 4), "x", round(BOX_W * 60 / 484 - BOX_W / 2, 4), round(BOX_W * 424 / 484 - BOX_W / 2, 4),
      "z", round(z0 + BOX_H * (1 - 270 / 300), 4), round(z0 + BOX_H * (1 - 50 / 300), 4))

root = link(bpy.data.objects.new("Happy", None))
for o in parts: o.parent = root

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
def shot(name, loc, target=(0, 0, 1.15), lens=35, w_=700, h_=900):
    sc.render.resolution_x, sc.render.resolution_y = w_, h_
    cam.location = loc; cam.data.lens = lens
    cam.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    sc.render.filepath = os.path.join(OUT, name + ".png"); bpy.ops.render.render(write_still=True)
shot("happy", (0, -4.6, 1.3))
shot("happy_angle", (-2.8, -3.4, 2.0))
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "happy.blend"))
