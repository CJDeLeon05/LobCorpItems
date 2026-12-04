"""We Can Change Anything: a semibot-shaped iron maiden, 1.8 m tall, a little taller than a player. White outside with
the poster's ^ ^ eyes and pixel heart; split down its front into two doors that swing open on a hinge at its back,
showing a dark iron inside studded with spikes. Its shape is blender_maiden_profile.py, its paint
docs/ref/maiden_atlas.png (tools/prep_maiden.py).

blender -b --factory-startup -P blender_maiden.py
Writes docs/preview/maiden*.png and docs/preview/maiden.blend, with two roots for the exporter (export with "keep"):
  MaidenLeft    the half on its own left (+x seen from the front is its left... see below), origin on the hinge
  MaidenRight   the other half, origin on the hinge
Blender: z up, its face looks along -y. The hinge is the vertical line x = 0, y = +HINGE_Y (at its back).
"MaidenLeft" is the half at -x: on the viewer's left, looking at its face.
"""
import bpy, bmesh, math, os, sys
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import blender_maiden_profile as P
OUT = os.path.join(HERE, "..", "docs", "preview")
REF = os.path.join(HERE, "..", "docs", "ref")
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
sc = bpy.context.scene

HINGE_Y = 0.55                # just behind its head, so the halves swing clear of each other
SEG = 40                      # around each half
TW = 0.5                      # the outside paint is the atlas's left half, the inside its right

def srgb(r, g, b):
    f = lambda v: (v / 255) / 12.92 if v / 255 <= 0.04045 else ((v / 255 + 0.055) / 1.055) ** 2.4
    return (f(r), f(g), f(b), 1)
def mat(name, rgb, rough=0.5, metal=0.0):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = srgb(*rgb); b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal; m.diffuse_color = srgb(*rgb)
    return m
def link(o): sc.collection.objects.link(o); return o

paint = bpy.data.materials.new("paint"); paint.use_nodes = True
tex = paint.node_tree.nodes.new("ShaderNodeTexImage")
tex.image = bpy.data.images.load(os.path.join(REF, "maiden_atlas.png")); tex.interpolation = "Closest"
pb = paint.node_tree.nodes["Principled BSDF"]; pb.inputs["Roughness"].default_value = 0.55
paint.node_tree.links.new(tex.outputs["Color"], pb.inputs["Base Color"])
spike_m = mat("spike", (150, 146, 142), 0.4, 0.6)

# ---------------------------------------------------------------- the profile: outside, and inside (offset in by the wall)
def profile_outer(n=90):
    zs = [0.0] + [P.H * (1 - math.cos(math.pi * k / n)) / 2 for k in range(1, n)] + [P.H]
    pts = [(0.0, 0.0)]
    for z in zs[1:-1]: pts.append((P.radius(z), z))
    pts.append((0.0, P.H))
    # the foot's flat underside: from the middle out to the rim
    return pts
OUTER = profile_outer()
def offset_in(pts, t):
    res = []
    for i, (r, z) in enumerate(pts):
        a = pts[max(i - 1, 0)]; b = pts[min(i + 1, len(pts) - 1)]
        tr, tz = b[0] - a[0], b[1] - a[1]; L = math.hypot(tr, tz) or 1
        nr, nz = tz / L, -tr / L                      # outward normal of a path going up the outside
        res.append((max(0.0, r - nr * t), z - nz * t))
    res[0] = (0.0, t); res[-1] = (0.0, P.H - t)
    return res
INNER = offset_in(OUTER, P.THICK)

def front_uv(x, z):
    return ((x + 0.6) / 1.2) * TW, z / P.H
BLACK_UV = (6 / 1024, 1 - 6 / 768)
WHITE_UV = ((512 - 6) / 1024, 1 - 6 / 768)

def half(name, sign):
    """sign -1: the half at -x. Angles run from the back (+y) round the side to the front (-y)."""
    bm = bmesh.new(); uv = bm.loops.layers.uv.new("UVMap")
    angs = [math.pi / 2 - sign * math.pi * k / SEG for k in range(SEG + 1)]   # +y .. -x/+x .. -y
    def ring(prof):
        return [[bm.verts.new((r * math.cos(a), r * math.sin(a), z)) for a in angs] for r, z in prof]
    O, I = ring(OUTER), ring(INNER)
    def face(vs, uvs, m=0):
        try: f = bm.faces.new(vs)
        except ValueError: return
        f.material_index = m
        for l, u in zip(f.loops, uvs): l[uv].uv = u
        f.smooth = True
        return f
    flip = sign > 0
    def q(vs, uvs, m=0):
        if flip: vs, uvs = vs[::-1], uvs[::-1]
        return face(vs, uvs, m)
    nP = len(OUTER)
    # the outside: painted as seen from the front where it faces us, plain white behind
    for i in range(nP - 1):
        for k in range(SEG):
            vs = [O[i][k], O[i][k + 1], O[i + 1][k + 1], O[i + 1][k]]
            c = sum((v.co for v in vs), Vector()) / 4
            uvs = [front_uv(v.co.x, v.co.z) for v in vs] if c.y < 0.02 else [WHITE_UV] * 4
            q(vs[::-1], uvs[::-1])
    # the inside: dark iron, unrolled (the atlas's right half)
    for i in range(nP - 1):
        for k in range(SEG):
            vs = [I[i][k], I[i][k + 1], I[i + 1][k + 1], I[i + 1][k]]
            uvs = [(TW + TW * (kk / SEG), z) for kk, z in ((k, INNER[i][1] / P.H), (k + 1, INNER[i][1] / P.H), (k + 1, INNER[i + 1][1] / P.H), (k, INNER[i + 1][1] / P.H))]
            q(vs, uvs)
    # the cut edges, front and back, where the two halves meet: black, as the sprite's outlines
    for k in (0, SEG):
        for i in range(nP - 1):
            vs = [O[i][k], O[i + 1][k], I[i + 1][k], I[i][k]]
            if k == SEG: vs = vs[::-1]
            q(vs, [BLACK_UV] * 4)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    me.materials.append(paint)
    shell = link(bpy.data.objects.new(name + "Shell", me))

    # the spikes: cones on the inside pointing in, in rows round it, clear of the cut edges and the very top and foot
    sb = bmesh.new()
    rows = [0.18, 0.34, 0.5, 0.66, 0.8, 1.02, 1.18, 1.34, 1.5, 1.64]
    for j, z in enumerate(rows):
        r = P.radius(z) - P.THICK
        n = max(3, int(r * math.pi / 0.11))
        for k in range(n):
            a = math.pi / 2 - sign * math.pi * (k + 0.5 + 0.5 * (j % 2)) / (n + 0.5)
            if not (0.12 < (math.pi / 2 - a) * sign < math.pi - 0.12): continue
            base = Vector((r * math.cos(a), r * math.sin(a), z))
            inward = Vector((-math.cos(a), -math.sin(a), 0.0))
            # the head's spikes tip toward its middle, the body's straight in
            if z > P.NECK: inward = (Vector((0, 0, P.HEAD_Z)) - base).normalized()
            L = 0.07 if z < P.NECK else 0.06
            mx = Matrix.Translation(base + inward * L / 2) @ inward.to_track_quat("Z", "Y").to_matrix().to_4x4()
            bmesh.ops.create_cone(sb, cap_ends=True, segments=6, radius1=0.016, radius2=0.0, depth=L, matrix=mx)
    sme = bpy.data.meshes.new(name + "Spikes"); sb.to_mesh(sme); sb.free(); sme.materials.append(spike_m)
    spikes = link(bpy.data.objects.new(name + "Spikes", sme))

    root = link(bpy.data.objects.new(name, None)); root.location = (0, HINGE_Y, 0)
    for o in (shell, spikes):
        o.parent = root; o.location = (0, -HINGE_Y, 0)
    return root

L = half("MaidenLeft", -1)
R = half("MaidenRight", 1)

# ---------------------------------------------------------------- previews
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (0.05, 0.05, 0.055, 1)
fl = bpy.data.meshes.new("floor"); fl.from_pydata([(-3, -3, 0), (3, -3, 0), (3, 3, 0), (-3, 3, 0)], [], [(0, 1, 2, 3)]); fl.materials.append(mat("floor", (90, 92, 96), 0.9))
link(bpy.data.objects.new("floor", fl))
def light(loc, energy, size=1.5):
    l = link(bpy.data.objects.new("l", bpy.data.lights.new("l", "AREA"))); l.data.energy = energy; l.data.size = size; l.location = loc
    l.rotation_euler = (Vector((0, 0, 0.9)) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
light((-2, -3, 3), 900); light((2.5, -1, 2), 300); light((0.5, 2.5, 2.5), 250)
cam = link(bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))); sc.camera = cam
sc.render.engine = "BLENDER_EEVEE"
def shot(name, loc, target=(0, 0, 0.9), lens=35, w_=700, h_=900):
    sc.render.resolution_x, sc.render.resolution_y = w_, h_
    cam.location = loc; cam.data.lens = lens
    cam.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    sc.render.filepath = os.path.join(OUT, name + ".png"); bpy.ops.render.render(write_still=True)
shot("maiden", (0, -4.2, 1.0))
shot("maiden_angle", (-2.6, -3.2, 1.6))
L.rotation_euler.z = math.radians(-100); R.rotation_euler.z = math.radians(100)
shot("maiden_open", (0.6, -4.2, 1.2))
L.rotation_euler.z = 0; R.rotation_euler.z = 0
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "maiden.blend"))
