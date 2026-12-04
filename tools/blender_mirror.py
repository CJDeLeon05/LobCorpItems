"""O-09-81 Mirror of Adjustment: a tall mirror in a curled, blood-streaked frame, leaning back on a wooden leg, its glass
showing nothing but a slow dark swirl. Cut from the game's portrait, straightened (tools/prep_mirror.py):
docs/ref/mirror_front.png is its paint, docs/ref/mirror_outline.json its outline.

blender -b --factory-startup -P blender_mirror.py
Writes docs/preview/mirror*.png and docs/preview/mirror.blend, with one root for the exporter:
  Mirror   the framed mirror and its leg (origin: on the floor under the middle of its foot)
Blender: z up, the glass faces -y and leans back toward +y.
"""
import bpy, bmesh, json, math, os
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "..", "docs", "preview")
REF = os.path.join(HERE, "..", "docs", "ref")
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
sc = bpy.context.scene

FRAME_W, FRAME_H = 0.85, 1.6          # the frame's straight edges (the curls stick out past them)
T = 0.05                              # its thickness
LEAN = 14                             # degrees back
info = json.load(open(os.path.join(REF, "mirror_outline.json")))
M = info["margin"]
IW, IH = FRAME_W * (1 + 2 * M), FRAME_H * (1 + 2 * M)     # the painted image's size

def srgb(r, g, b):
    f = lambda v: (v / 255) / 12.92 if v / 255 <= 0.04045 else ((v / 255 + 0.055) / 1.055) ** 2.4
    return (f(r), f(g), f(b), 1)
def mat(name, rgb, rough=0.6):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = srgb(*rgb); b.inputs["Roughness"].default_value = rough
    m.diffuse_color = srgb(*rgb)
    return m
def link(o): sc.collection.objects.link(o); return o

paint = bpy.data.materials.new("paint"); paint.use_nodes = True
tx = paint.node_tree.nodes.new("ShaderNodeTexImage"); tx.image = bpy.data.images.load(os.path.join(REF, "mirror_front.png"))
pb = paint.node_tree.nodes["Principled BSDF"]; pb.inputs["Roughness"].default_value = 0.3
paint.node_tree.links.new(tx.outputs["Color"], pb.inputs["Base Color"])
back_m = mat("back", (62, 48, 44), 0.8)          # the frame's back: its own dark paint
edge_m = mat("edge", (22, 17, 17), 0.7)          # the black line round it
wood_m = mat("wood", (112, 88, 66), 0.85)        # the leg, as the portrait's boards
wood_dark = mat("wood_dark", (58, 44, 34), 0.9)

# ---------------------------------------------------------------- the frame and glass: the outline, given thickness
pts = [((px - 0.5) * IW, (1 - py) * IH) for px, py in info["outline"]]
if sum((b[0] - a[0]) * (b[1] + a[1]) for a, b in zip(pts, pts[1:] + pts[:1])) > 0: pts.reverse()   # counter-clockwise, seen from the front
bm = bmesh.new(); uv = bm.loops.layers.uv.new("UVMap")
front = [bm.verts.new((x, -T / 2, z)) for x, z in pts]
back = [bm.verts.new((x, T / 2, z)) for x, z in pts]
ff = bm.faces.new(front[::-1]); ff.material_index = 0                 # facing -y
bf = bm.faces.new(back); bf.material_index = 1
for i in range(len(pts)):
    j = (i + 1) % len(pts)
    f = bm.faces.new((front[i], front[j], back[j], back[i])); f.material_index = 2
bmesh.ops.triangulate(bm, faces=[ff, bf])
for f in bm.faces:
    for l in f.loops:
        x, z = l.vert.co.x, l.vert.co.z
        l[uv].uv = (x / IW + 0.5, z / IH)
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
me = bpy.data.meshes.new("frame"); bm.to_mesh(me); bm.free()
for m in (paint, back_m, edge_m): me.materials.append(m)
frame = link(bpy.data.objects.new("frame", me))
zmin = min(z for _, z in pts)
frame.location.z = -zmin
bpy.context.view_layer.update()

# ---------------------------------------------------------------- the leg: two boards from its back to the floor behind
legs = []
def board(name, a, b, w=0.07, t=0.022):
    d = (b - a); L = d.length
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1)
    bmesh.ops.scale(bm, vec=(w, t, L), verts=bm.verts)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    me.materials.append(wood_m); me.materials.append(wood_dark)
    for p in me.polygons: p.material_index = 0 if abs(p.normal.y) > 0.5 else 1
    o = link(bpy.data.objects.new(name, me))
    o.location = (a + b) / 2
    o.rotation_euler = d.to_track_quat("Z", "Y").to_euler()
    return o

pivot = Matrix.Rotation(math.radians(-LEAN), 4, "X")            # the frame leans back about its foot
frame.matrix_world = pivot @ frame.matrix_world
up = 0.62 * FRAME_H                                            # where the leg meets its back
ends = []
for s_ in (-1, 1):
    top = pivot @ Vector((s_ * 0.16, T / 2 + 0.012, up))
    foot = Vector((s_ * 0.28, top.y + 0.55, 0.0))
    legs.append(board("leg", top, foot)); ends.append((top, foot))
mid = [a + (b - a) * 0.55 for a, b in ends]                     # a crosspiece holding the two together
cross = board("brace", mid[0] + Vector((0, 0.02, 0)), mid[1] + Vector((0, 0.02, 0)), w=0.05, t=0.02)

bpy.context.view_layer.update()
root = link(bpy.data.objects.new("Mirror", None))
for o in [frame, cross] + legs:
    mw = o.matrix_world.copy(); o.parent = root; o.matrix_world = mw

# ---------------------------------------------------------------- previews
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (0.05, 0.05, 0.055, 1)
fl = bpy.data.meshes.new("floor"); fl.from_pydata([(-3, -3, 0), (3, -3, 0), (3, 3, 0), (-3, 3, 0)], [], [(0, 1, 2, 3)]); fl.materials.append(mat("floor", (90, 92, 96), 0.9))
link(bpy.data.objects.new("floor", fl))
def light(loc, energy, size=1.5):
    l = link(bpy.data.objects.new("l", bpy.data.lights.new("l", "AREA"))); l.data.energy = energy; l.data.size = size; l.location = loc
    l.rotation_euler = (Vector((0, 0, 0.8)) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
light((-1.5, -3, 2.5), 700); light((2.5, -1, 2), 250); light((0.5, 2.5, 2.5), 250)
cam = link(bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))); sc.camera = cam
sc.render.engine = "BLENDER_EEVEE"
def shot(name, loc, target=(0, 0.1, 0.8), lens=35, w_=700, h_=900):
    sc.render.resolution_x, sc.render.resolution_y = w_, h_
    cam.location = loc; cam.data.lens = lens
    cam.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    sc.render.filepath = os.path.join(OUT, name + ".png"); bpy.ops.render.render(write_still=True)
shot("mirror", (0, -4.0, 1.0))
shot("mirror_side", (-3.6, 0.0, 1.0))
shot("mirror_back", (1.8, 3.4, 1.4))
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "mirror.blend"))
