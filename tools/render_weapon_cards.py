"""README card pictures for the E.G.O. weapons, rendered from the very meshes and textures the mod loads.

    blender -b --factory-startup --python tools/render_weapon_cards.py

Writes docs/images/<mesh>.jpg (900 x 699, like the other cards): the weapon lying diagonally on a dark backdrop,
seen from its broad side.
"""
import math, os, struct
import bpy
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
ASSETS = os.path.join(HERE, "..", "assets")
OUT = os.path.join(HERE, "..", "docs", "images")
FLIP = {"goldrush"}
NO_SHELL = {"mimicry", "magicbullet"}   # Sketchfab models: no ink shell, and wound the other way
WEAPONS = ["goldrush", "magicbullet", "mimicry", "paradiselost", "lovehate", "swordtears"]


def tex(name):
    for ext in (".png", ".jpg"):
        p = os.path.join(ASSETS, name + ext)
        if os.path.exists(p): return bpy.data.images.load(p)
    return None


def load(name):
    b = open(os.path.join(ASSETS, name + ".mesh"), "rb").read()
    nv, ni = struct.unpack_from("<ii", b, 0); o = 8
    v = [struct.unpack_from("<fff", b, o + 12 * i) for i in range(nv)]; o += 12 * nv
    n = [struct.unpack_from("<fff", b, o + 12 * i) for i in range(nv)]; o += 12 * nv
    uv = [struct.unpack_from("<ff", b, o + 8 * i) for i in range(nv)]; o += 8 * nv
    idx = struct.unpack_from("<%di" % ni, b, o)
    # Unity (x, y up, z forward, left-handed) to Blender (x, y, z up, right-handed): swap y and z; the swap is a
    # mirror; Unity's front faces wind clockwise, Blender's anticlockwise, so each triangle is turned round
    verts = [(x, z, y) for x, y, z in v]
    faces = [(idx[i], idx[i + 2], idx[i + 1]) for i in range(0, ni, 3)]
    me = bpy.data.meshes.new(name); me.from_pydata(verts, [], faces)
    lay = me.uv_layers.new()
    for poly in me.polygons:
        for li in poly.loop_indices:
            u, w = uv[me.loops[li].vertex_index]; lay.data[li].uv = (u, w)
    me.normals_split_custom_set_from_vertices([(x, z, y) for x, y, z in n])
    ob = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(ob)

    mat = bpy.data.materials.new(name); mat.use_nodes = True; mat.use_backface_culling = name not in NO_SHELL   # only the outline shells need culling
    nt = mat.node_tree; bsdf = nt.nodes["Principled BSDF"]
    bsdf.inputs["Roughness"].default_value = 0.8 if name == "mimicry" else 0.5
    alb = tex(name + "_albedo")
    if alb:
        t = nt.nodes.new("ShaderNodeTexImage"); t.image = alb; t.extension = "EXTEND"
        nt.links.new(t.outputs["Color"], bsdf.inputs["Base Color"])
    em = tex(name + "_emission")
    if em:
        t = nt.nodes.new("ShaderNodeTexImage"); t.image = em; t.extension = "EXTEND"
        nt.links.new(t.outputs["Color"], bsdf.inputs["Emission Color"])
        bsdf.inputs["Emission Strength"].default_value = 2.0
    me.materials.append(mat)
    return ob


def scene():
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_EEVEE"
    sc.render.resolution_x, sc.render.resolution_y = 900, 699
    sc.render.image_settings.file_format = "JPEG"; sc.render.image_settings.quality = 92
    sc.view_settings.view_transform = "AgX"; sc.view_settings.look = "AgX - Medium High Contrast"
    try: sc.eevee.use_bloom = True
    except Exception: pass
    w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (0.018, 0.02, 0.026, 1)
    w.node_tree.nodes["Background"].inputs[1].default_value = 1.0
    return sc


for name in WEAPONS:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = scene()
    ob = load(name)
    # centre it, then turn its longest side up the picture's diagonal, broad side to the camera
    co_ = [v.co.copy() for v in ob.data.vertices]
    lo_ = Vector([min(c[k] for c in co_) for k in range(3)]); hi_ = Vector([max(c[k] for c in co_) for k in range(3)])
    for v in ob.data.vertices: v.co -= (lo_ + hi_) / 2
    size = hi_ - lo_
    order = sorted(range(3), key=lambda k: size[k])            # thinnest, middle, longest
    axes = [Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))]
    # world: longest -> z, thinnest -> towards the camera (-y), middle -> x
    m = Matrix((axes[order[1]], axes[order[0]] * -1, axes[order[2]])).transposed().inverted()
    if m.determinant() < 0: m = Matrix((axes[order[1]] * -1, axes[order[0]] * -1, axes[order[2]])).transposed().inverted()
    for v in ob.data.vertices: v.co = m @ v.co
    turn = Matrix.Rotation(math.radians(-25), 3, "Z") @ Matrix.Rotation(math.radians(-50), 3, "Y")
    for v in ob.data.vertices: v.co = turn @ v.co
    if name in FLIP:                                          # seen from its other side, pointing the other way
        spin = Matrix.Rotation(math.pi, 3, "Z")
        for v in ob.data.vertices: v.co = spin @ v.co
    ob.data.update()
    cam_dir = Vector((0, -1, 0))
    cam = bpy.data.cameras.new("c"); cam.type = "ORTHO"
    co = bpy.data.objects.new("c", cam); sc.collection.objects.link(co); sc.camera = co
    xs = [v.co.x for v in ob.data.vertices]; zs = [v.co.z for v in ob.data.vertices]
    w_, h_ = max(xs) - min(xs), max(zs) - min(zs)
    cam.ortho_scale = max(w_, h_ * 900 / 699) * 1.15
    co.location = Vector(((max(xs) + min(xs)) / 2, -4, (max(zs) + min(zs)) / 2))
    co.rotation_euler = (math.radians(90), 0, 0)
    length = max(size)
    # a warm key from the front left and above, a cool rim from behind, a soft fill from the camera
    def light(pos, energy, col):
        L = bpy.data.lights.new("l", "AREA"); L.energy = energy; L.color = col; L.size = 2.5
        lo = bpy.data.objects.new("l", L); sc.collection.objects.link(lo)
        lo.location = pos; lo.rotation_euler = (-pos).to_track_quat("-Z", "Z").to_euler()
    light(Matrix.Rotation(math.radians(55), 3, "Z") @ cam_dir * 3 + Vector((0, 0, 2.2)), 260, (1, 0.96, 0.9))
    light(-cam_dir * 3 + Vector((0, 0, 1.2)), 240, (0.55, 0.7, 1))
    light(cam_dir * 3, 60, (1, 1, 1))
    sc.render.filepath = os.path.join(OUT, name + ".jpg")
    bpy.ops.render.render(write_still=True)
    print("CARD", name, round(length, 2))
