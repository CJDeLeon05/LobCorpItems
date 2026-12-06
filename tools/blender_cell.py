"""README pictures: each abnormality in the corner of a containment unit, in the spirit of Lobotomy Corporation's (our own
set, not their art): cream wall panels with rivets, a dark plate with the cell's number, a hazard-striped panel, a pipe
up the side wall, and for the small tools a pod (dark caps lit blue, glass between). Black outlines (Freestyle) for
the game's drawn look.

blender -b --factory-startup -P blender_cell.py -- <item> [<item> ...]      (or "all")
Writes docs/images/<item>.jpg.
"""
import bpy, bmesh, math, os, sys, struct
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
PREVIEW = os.path.join(HERE, "..", "docs", "preview")
ASSETS = os.path.join(HERE, "..", "assets")
OUT = os.path.join(HERE, "..", "docs", "images")
os.makedirs(OUT, exist_ok=True)

# item: (source, roots or meshes, height it is shown at (m), in a pod?, cell number, extra)
ITEMS = {
    "onesin":   ("onesin.blend", ["OneSin"], 1.25, False, "03", {"lift": 0.75, "turn": 215, "halo": 0.39}),
    "redshoes": ("redshoes.blend", ["RedShoe"], 0.048, False, "08", {"pair": True, "pedestal": True, "cam": ((0.15, -2.1, 1.25), (0.0, 0.2, 0.68))}),   # real size, on their cushion and stand as in Lob Corp
    "theresia": ("theresia.blend", ["Theresia", "TheresiaDancer"], 0.8, True, "09", {}),
    "bald":     ("mesh", [("bald", "bald_notbald")], 0.85, False, "11", {"lift": 0.55}),
    "dtm":      ("mesh", [("dtm", "dtm_albedo"), ("dtm_button", "dtm_albedo")], 0.95, False, "47", {}),
    "fleshidol": ("fleshidol.blend", ["FleshIdol", "FleshIdolFlesh"], 1.9, False, "79", {}),
    "clock":    ("clock", None, 1.85, False, "04", {}),                    # as tall as in game (2.5x the old model): taller than an employee
    "bracelet": ("bracelet.blend", ["Bracelet", "BraceletGem"], 0.42, True, "95", {"stand": True}),
    "heart":    ("heart.blend", ["Heart", "HeartClump", "HeartCore"], 0.58, True, "77", {}),
    "notes":    ("notes.blend", ["Notes"], 0.68, True, "21", {"stand": True}),
    "sap":      ("sap.blend", ["Sap"], 0.6, True, "80", {}),
    "maiden":   ("mesh", [("maiden_left", "maiden_albedo"), ("maiden_right", "maiden_albedo")], 1.8, False, "85", {"turn": 180}),   # its game size
    "mirror":   ("mesh", [("mirror", "mirror_albedo")], 1.69, False, "81", {"turn": 180}),
    "happy":    ("happy", None, 2.38, False, "94", {"turn": 180}),
    "eggs":     ("eggs", None, 0.55, False, "", {"cam": ((0.1, -2.3, 1.05), (0.0, 0.25, 0.22))}),   # the three in their nests, twice their game size
}

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else ["heart"]
names = list(ITEMS) if argv == ["all"] else argv

def srgb(r, g, b, a=1):
    f = lambda v: (v / 255) / 12.92 if v / 255 <= 0.04045 else ((v / 255 + 0.055) / 1.055) ** 2.4
    return (f(r), f(g), f(b), a)
def mat(name, rgb, rough=0.7, metal=0.0, emit=0.0, alpha=1.0):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = srgb(*rgb); b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal; m.diffuse_color = srgb(*rgb)
    if emit: b.inputs["Emission Color"].default_value = srgb(*rgb); b.inputs["Emission Strength"].default_value = emit
    if alpha < 1: b.inputs["Alpha"].default_value = alpha; m.surface_render_method = "BLENDED"
    return m

def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)

def link(o): bpy.context.scene.collection.objects.link(o); return o
def box(name, x0, x1, y0, y1, z0, z1, m, bevel=0.0):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1)
    bmesh.ops.scale(bm, vec=(x1 - x0, y1 - y0, z1 - z0), verts=bm.verts)
    bmesh.ops.translate(bm, vec=((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), verts=bm.verts)
    if bevel: bmesh.ops.bevel(bm, geom=bm.edges[:], offset=bevel, segments=2, affect="EDGES")
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); me.materials.append(m)
    return link(bpy.data.objects.new(name, me))
def cyl(name, x, y, z0, z1, r, m, seg=32, axis="Z"):
    bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r, radius2=r, depth=z1 - z0)
    if axis == "X": bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(math.pi / 2, 3, "Y"))
    bmesh.ops.translate(bm, vec=(x, y, (z0 + z1) / 2) if axis == "Z" else (x, y, z0), verts=bm.verts)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); me.materials.append(m)
    for p in me.polygons: p.use_smooth = True
    return link(bpy.data.objects.new(name, me))

# ---------------------------------------------------------------- the corner
WALL_Y = 1.0            # the back wall's face
SIDE_X = -1.55          # the side wall's face
def corner(number):
    M = {
        "panel": mat("panel", (226, 222, 204), 0.85), "seam": mat("seam", (150, 146, 130), 0.9),
        "rivet": mat("rivet", (190, 186, 168), 0.6, 0.3),
        "plate": mat("plate", (70, 74, 74), 0.7), "stencil": mat("stencil", (38, 40, 42), 0.8),
        "floor": mat("floor", (178, 176, 160), 0.9), "floor_seam": mat("floor_seam", (130, 128, 116), 0.9),
        "side": mat("side", (204, 206, 190), 0.85),
        "pipe": mat("pipe", (126, 152, 146), 0.5, 0.3), "pipe_band": mat("pipe_band", (196, 88, 70), 0.6),
        "ceiling": mat("ceiling", (88, 90, 86), 0.8),
    }
    # back wall: panels with seams and rivets
    box("wall", -3, 3, WALL_Y, WALL_Y + 0.1, 0, 3.2, M["panel"])
    for x in (-1.0, 0.0, 1.0, 2.0):
        box("seam_v", x - 0.012, x + 0.012, WALL_Y - 0.006, WALL_Y, 0, 3.2, M["seam"])
    for z in (1.15, 2.6):
        box("seam_h", -3, 3, WALL_Y - 0.006, WALL_Y, z - 0.012, z + 0.012, M["seam"])
    for x in (-1.0, 0.0, 1.0, 2.0):
        for z in [0.3 + 0.42 * k for k in range(7)]:
            for dx in (-0.06, 0.06):
                s = cyl("rivet", x + dx, WALL_Y - 0.006, 0, 0.01, 0.014, M["rivet"], 10, "X")
                s.rotation_euler = (0, 0, 0); s.location = (0, 0, 0)
                s.data.transform(Matrix.Translation((0, 0, z)) @ Matrix.Rotation(math.pi / 2, 4, "X")); s.data.transform(Matrix.Translation((0, 0, 0)))
    # behind the abnormality: a dark plate with the cell's number above a hazard-striped panel
    box("plate", 0.72, 1.72, WALL_Y - 0.03, WALL_Y, 1.3, 2.3, M["plate"], 0.01)
    t = bpy.data.curves.new("num", "FONT"); t.body = number; t.size = 0.62; t.align_x = "CENTER"; t.extrude = 0.004
    try: t.font = bpy.data.fonts.load("C:/Windows/Fonts/impact.ttf")
    except Exception: pass
    num = link(bpy.data.objects.new("number", t)); num.data.materials.append(M["stencil"])
    num.location = (1.22, WALL_Y - 0.035, 1.58); num.rotation_euler = (math.pi / 2, 0, 0)
    stripes(M)
    # side wall, with a pipe running up it
    box("side", SIDE_X - 0.1, SIDE_X, -1.5, WALL_Y + 0.1, 0, 3.2, M["side"])
    for y in (-0.2, 0.55):
        box("side_seam", SIDE_X, SIDE_X + 0.006, y - 0.012, y + 0.012, 0, 3.2, M["seam"])
    cyl("pipe", SIDE_X + 0.16, WALL_Y - 0.2, 0, 3.2, 0.085, M["pipe"])
    for z in (0.5, 1.9):
        cyl("pipe_band", SIDE_X + 0.16, WALL_Y - 0.2, z, z + 0.12, 0.1, M["pipe_band"])
    for z in (0.25, 2.9):
        box("bracket", SIDE_X, SIDE_X + 0.16, WALL_Y - 0.24, WALL_Y - 0.16, z, z + 0.05, M["plate"])
    cyl("pipe_h", SIDE_X + 0.16, WALL_Y - 0.2, 2.75, 2.75, 0.06, M["pipe"], 24, "X").data.transform(Matrix.Identity(4))
    # floor, in plates; a dark band of ceiling at the top
    box("floor", -3, 3, -2, WALL_Y + 0.1, -0.1, 0, M["floor"])
    for y in (-0.6, 0.3):
        box("floor_seam", -3, 3, y - 0.01, y + 0.01, 0, 0.002, M["floor_seam"])
    box("ceiling", -3, 3, -2, WALL_Y + 0.1, 3.0, 3.2, M["ceiling"])

def stripes(M):
    """the hazard panel behind and below: yellow and black at 45 degrees, in a dark frame"""
    W_, H_ = 1024, 512
    import numpy as np
    yy, xx = np.mgrid[0:H_, 0:W_]
    band = ((xx + yy) // 64) % 2 == 0
    c = np.where(band[..., None], np.array((228, 186, 40)), np.array((34, 32, 30))) / 255.0
    c = np.concatenate([c, np.ones((H_, W_, 1))], 2)
    im = bpy.data.images.new("hazard", W_, H_); im.pixels.foreach_set(c.astype("float32").ravel())
    m = mat("hazard", (228, 186, 40), 0.7)
    tx = m.node_tree.nodes.new("ShaderNodeTexImage"); tx.image = im; tx.interpolation = "Closest"
    m.node_tree.links.new(tx.outputs["Color"], m.node_tree.nodes["Principled BSDF"].inputs["Base Color"])
    o = box("hazard", -0.95, 0.95, WALL_Y - 0.02, WALL_Y, 0.0, 1.18, m)
    uv = o.data.uv_layers.new(name="UVMap")
    for p in o.data.polygons:
        for li in p.loop_indices:
            co = o.data.vertices[o.data.loops[li].vertex_index].co
            uv.data[li].uv = ((co.x + 0.95) / 1.9, co.z / 1.18 * 0.62)
    box("hazard_frame", -1.0, 1.0, WALL_Y - 0.035, WALL_Y - 0.0, 1.18, 1.25, M["plate"], 0.008)

# ---------------------------------------------------------------- the pod for the small tools
POD_TOP = 2.15
def pod():
    P = {"cap": mat("pod_cap", (58, 56, 54), 0.5, 0.4), "edge": mat("pod_edge", (104, 98, 86), 0.5, 0.5),
         "light": mat("pod_light", (90, 170, 255), 0.3, 0, 6.0), "glass": mat("pod_glass", (190, 235, 215), 0.05, 0, 0, 0.1),
         "rail": mat("pod_rail", (84, 90, 88), 0.5, 0.5)}
    box("pod_base", -0.6, 0.6, -0.45, 0.45, 0, 0.32, P["cap"], 0.03)
    box("pod_base_lip", -0.64, 0.64, -0.49, 0.49, 0.3, 0.4, P["edge"], 0.02)
    cyl("pod_light_lo", 0, 0, 0.4, 0.43, 0.34, P["light"], 40)
    box("pod_top", -0.6, 0.6, -0.45, 0.45, POD_TOP + 0.08, POD_TOP + 0.4, P["cap"], 0.03)
    box("pod_top_lip", -0.64, 0.64, -0.49, 0.49, POD_TOP, POD_TOP + 0.1, P["edge"], 0.02)
    cyl("pod_light_hi", 0, 0, POD_TOP - 0.03, POD_TOP, 0.34, P["light"], 40)
    box("pod_glass", -0.5, 0.5, -0.38, 0.38, 0.43, POD_TOP - 0.03, P["glass"])
    for x in (-0.42, 0.42):
        box("pod_rail", x - 0.03, x + 0.03, 0.3, 0.36, 0.43, POD_TOP, P["rail"])
    for z in (0.42, POD_TOP - 0.02):
        l = link(bpy.data.objects.new("pod_glow", bpy.data.lights.new("pod_glow", "POINT")))
        l.data.energy = 25; l.data.color = (0.45, 0.75, 1.0); l.location = (0, 0, z + (0.15 if z < 1 else -0.15))
    return 0.43, POD_TOP - 0.03          # the space inside

def pedestal():
    """the Red Shoes' stand in Lob Corp: a white goblet of a stand, a lavender cushion on it. Returns the cushion's top"""
    prof = [(0, 0), (0.2, 0), (0.2, 0.025), (0.12, 0.05), (0.04, 0.09), (0.03, 0.16), (0.03, 0.66), (0.05, 0.74),
            (0.14, 0.82), (0.22, 0.87), (0.25, 0.9), (0.24, 0.915), (0, 0.9)]
    bm = bmesh.new(); seg = 48; rings = []
    for k in range(seg):
        a = 2 * math.pi * k / seg
        rings.append([bm.verts.new((r * math.cos(a), r * math.sin(a), z)) for r, z in prof])
    for k in range(seg):
        A, B = rings[k], rings[(k + 1) % seg]
        for i in range(len(prof) - 1):
            if prof[i][0] == 0 and prof[i + 1][0] == 0: continue
            vs = [A[i], B[i], B[i + 1], A[i + 1]]
            if prof[i][0] == 0: vs = [A[i], B[i + 1], A[i + 1]]
            elif prof[i + 1][0] == 0: vs = [A[i], B[i], A[i + 1]]
            try: bm.faces.new(vs)
            except ValueError: pass
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new("stand"); bm.to_mesh(me); bm.free(); me.materials.append(mat("stand", (236, 236, 240), 0.25))
    for p in me.polygons: p.use_smooth = True
    link(bpy.data.objects.new("stand", me))
    # the pillow: puffed in the middle, pinched to its seam at the edges and corners
    N, W, T = 24, 0.21, 0.07
    bm = bmesh.new(); top, bot = {}, {}
    for i in range(N + 1):
        for j in range(N + 1):
            u, v = 2 * i / N - 1, 2 * j / N - 1
            puff = T * ((1 - u * u) * (1 - v * v)) ** 0.45
            x, y = W * u * (1 - 0.06 * v * v), W * v * (1 - 0.06 * u * u)     # the sides draw in a little, as a stuffed pillow's do
            top[i, j] = bm.verts.new((x, y, puff)); bot[i, j] = top[i, j] if i in (0, N) or j in (0, N) else bm.verts.new((x, y, -puff * 0.6))
    for i in range(N):
        for j in range(N):
            for d, flip in ((top, False), (bot, True)):
                q = [d[i, j], d[i + 1, j], d[i + 1, j + 1], d[i, j + 1]]
                try: bm.faces.new(q[::-1] if flip else q)
                except ValueError: pass
    me = bpy.data.meshes.new("pillow"); bm.to_mesh(me); bm.free(); me.materials.append(mat("pillow", (160, 140, 200), 0.85))
    for p in me.polygons: p.use_smooth = True
    pl = link(bpy.data.objects.new("pillow", me)); pl.location = (0, 0, 0.93)
    return pl

# ---------------------------------------------------------------- the abnormality
def read_mesh(name, albedo):
    """an assets/*.mesh (Unity axes) back into Blender, with its albedo"""
    b = open(os.path.join(ASSETS, name + ".mesh"), "rb").read()
    nv, ni = struct.unpack_from("<ii", b, 0); o = 8
    P = [struct.unpack_from("<fff", b, o + 12 * i) for i in range(nv)]; o += 12 * nv
    o += 12 * nv
    UV = [struct.unpack_from("<ff", b, o + 8 * i) for i in range(nv)]; o += 8 * nv
    I = struct.unpack_from("<%di" % ni, b, o)
    verts = [(x, z, y) for x, y, z in P]
    faces = [(I[i], I[i + 2], I[i + 1]) for i in range(0, ni, 3)]
    me = bpy.data.meshes.new(name); me.from_pydata(verts, [], faces)
    uv = me.uv_layers.new(name="UVMap")
    for p in me.polygons:
        p.use_smooth = True
        for li in p.loop_indices: uv.data[li].uv = UV[me.loops[li].vertex_index]
    m = bpy.data.materials.new(name); m.use_nodes = True
    tx = m.node_tree.nodes.new("ShaderNodeTexImage"); tx.image = bpy.data.images.load(os.path.join(ASSETS, albedo + ".png"))
    m.node_tree.links.new(tx.outputs["Color"], m.node_tree.nodes["Principled BSDF"].inputs["Base Color"])
    m.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.6
    me.materials.append(m)
    me.transform(Matrix.Rotation(math.pi, 4, "Z"))      # the game's meshes face +z (Unity), +y here: turn them to us
    return link(bpy.data.objects.new(name, me))

def unity(x, y, z):
    """a point in a game model's space, where read_mesh puts it"""
    return Vector((-x, -z, y))

def clock_parts():
    """the Backward Clock as the game builds it (Plugin/BackwardClock.cs), its four nixies lit, counting 0104"""
    objs = [read_mesh("clock", "clock_albedo")]
    crank = read_mesh("clock_crank", "clock_crank_albedo"); crank.location = unity(-0.434, 0.27, 0); objs.append(crank)
    glass = mat("nixie glass", (255, 150, 70), 0.7, emit=0.25, alpha=0.3)
    for i, (x, d) in enumerate(zip((0.24, 0.08, -0.08, -0.24), "0104")):
        t = read_mesh("clock_tube", "clock_tube_albedo"); t.location = unity(x, 0.469, 0)
        t.data.materials[0] = glass; objs.append(t)
        w, h = 0.034, 0.046                                   # the digit, as DigitQuad
        c = unity(x, 0.469 + 0.08, 0.05)
        me = bpy.data.meshes.new("digit"); me.from_pydata([(-w, 0, -h), (w, 0, -h), (w, 0, h), (-w, 0, h)], [], [(0, 1, 2, 3)])
        uv = me.uv_layers.new(name="UVMap")
        for li, q in zip(range(4), ((0, 0), (1, 0), (1, 1), (0, 1))): uv.data[li].uv = q
        m = bpy.data.materials.new("digit " + d); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear()
        tx = nt.nodes.new("ShaderNodeTexImage"); tx.image = bpy.data.images.load(os.path.join(ASSETS, "clock_d" + d + ".png"))
        em = nt.nodes.new("ShaderNodeEmission"); em.inputs["Strength"].default_value = 1.3
        tr = nt.nodes.new("ShaderNodeBsdfTransparent"); mix = nt.nodes.new("ShaderNodeMixShader"); out = nt.nodes.new("ShaderNodeOutputMaterial")
        nt.links.new(tx.outputs["Color"], em.inputs["Color"]); nt.links.new(tx.outputs["Alpha"], mix.inputs[0])
        nt.links.new(tr.outputs[0], mix.inputs[1]); nt.links.new(em.outputs[0], mix.inputs[2]); nt.links.new(mix.outputs[0], out.inputs[0])
        me.materials.append(m)
        g = link(bpy.data.objects.new("digit", me)); g.location = c; objs.append(g)
        lg = link(bpy.data.objects.new("nixie", bpy.data.lights.new("nixie", "POINT")))
        lg.data.energy = 1.5; lg.data.color = (1.0, 0.62, 0.2); lg.data.shadow_soft_size = 0.02
        lg.location = unity(x, 0.469 + 0.09, -0.12); objs.append(lg)   # behind, so it lights the cabinet, not a glare on the glass
    return objs

def happy_parts():
    """You Must Be Happy as the game builds it (Plugin/YouMustBeHappy.cs): its screen saying YES, and its blue glow"""
    objs = [read_mesh("happy", "happy_albedo")]
    w, h = 0.327 / 2, 0.173 / 2
    c = unity(-0.008, 2.042, -0.596 - 0.002)             # in its window, a hair in front of the glass
    # unity() flips x, so the game's left edge (u = 0) lands at +x here
    me = bpy.data.meshes.new("screen"); me.from_pydata([(w, 0, -h), (-w, 0, -h), (-w, 0, h), (w, 0, h)], [], [(0, 1, 2, 3)])
    uv = me.uv_layers.new(name="UVMap")
    for li, q in zip(range(4), ((0, 0), (1, 0), (1, 1), (0, 1))): uv.data[li].uv = q
    m = bpy.data.materials.new("happy yes"); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear()
    tx = nt.nodes.new("ShaderNodeTexImage"); tx.image = bpy.data.images.load(os.path.join(ASSETS, "happy_yes.png"))
    em = nt.nodes.new("ShaderNodeEmission"); em.inputs["Strength"].default_value = 0.8
    tr = nt.nodes.new("ShaderNodeBsdfTransparent"); mix = nt.nodes.new("ShaderNodeMixShader"); out = nt.nodes.new("ShaderNodeOutputMaterial")
    nt.links.new(tx.outputs["Color"], em.inputs["Color"]); nt.links.new(tx.outputs["Alpha"], mix.inputs[0])
    nt.links.new(tr.outputs[0], mix.inputs[1]); nt.links.new(em.outputs[0], mix.inputs[2]); nt.links.new(mix.outputs[0], out.inputs[0])
    me.materials.append(m)
    g = link(bpy.data.objects.new("screen", me)); g.location = c; g.rotation_euler = (math.radians(18), 0, 0); objs.append(g)   # leaning back with the dome
    lg = link(bpy.data.objects.new("glow", bpy.data.lights.new("glow", "POINT")))
    lg.data.energy = 6; lg.data.color = (0.2, 0.45, 1.0); lg.data.shadow_soft_size = 0.05
    lg.location = unity(0, 2.042, -0.596 - 0.35); objs.append(lg)
    return objs

def egg_nests():
    """Apocalypse Bird's three eggs, each in its own nest of black twigs (as in Lob Corp, where each sits in a dark,
    shaggy nest), close together"""
    import random
    twig = mat("nest", (24, 20, 18), 0.95)
    objs = []
    for k, (n, (x, y, turn)) in enumerate(zip(("big", "long", "small"), ((-0.36, 0.0, 14), (0.0, 0.22, 0), (0.36, -0.02, -14)))):
        rnd = random.Random(k + 7)
        parts = []
        bpy.ops.mesh.primitive_cylinder_add(radius=0.11, depth=0.02, vertices=24, location=(x, y, 0.01))   # its floor
        parts.append(bpy.context.active_object)
        for i in range(140):
            a = rnd.uniform(0, 2 * math.pi)
            r = rnd.uniform(0.1, 0.17); h = rnd.uniform(0.01, 0.075) * (0.6 + 0.4 * (r - 0.1) / 0.07)
            L = rnd.uniform(0.09, 0.16)
            bpy.ops.mesh.primitive_cylinder_add(radius=rnd.uniform(0.003, 0.006), depth=L, vertices=5,
                                                location=(x + r * math.cos(a), y + r * math.sin(a), h))
            t = bpy.context.active_object
            # laid round the ring, give or take, tipped up or down a little
            t.rotation_euler = (math.pi / 2 + rnd.uniform(-0.35, 0.35), 0, a + rnd.uniform(-0.45, 0.45))
            parts.append(t)
        bpy.ops.object.select_all(action="DESELECT")
        for o in parts: o.select_set(True)
        bpy.context.view_layer.objects.active = parts[0]
        bpy.ops.object.join()
        nest = bpy.context.active_object; nest.name = "nest_" + n
        nest.data.materials.clear(); nest.data.materials.append(twig)
        egg = read_mesh("egg_" + n, "egg_" + n + "_albedo")
        egg.location = (x, y, 0.02); egg.rotation_euler.z = math.radians(turn)
        objs += [nest, egg]
    return objs

def load_item(src, roots):
    if src == "clock":
        objs = clock_parts()
    elif src == "happy":
        objs = happy_parts()
    elif src == "eggs":
        objs = egg_nests()
    elif src == "mesh":
        objs = [read_mesh(n, a) for n, a in roots]
    else:
        with bpy.data.libraries.load(os.path.join(PREVIEW, src)) as (f, t): t.objects = list(f.objects)
        keep = set()
        for o in t.objects:
            r = o
            while r.parent: r = r.parent
            if r.name in roots: keep.add(o)
        objs = []
        for o in t.objects:
            if o in keep: link(o); objs.append(o)
    top = bpy.data.objects.new("item", None); link(top)
    for o in objs:
        if not o.parent: o.parent = top
    bpy.context.view_layer.update()
    pts = [o.matrix_world @ Vector(c) for o in objs if o.type == "MESH" for c in o.bound_box]
    lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    return top, lo, hi

def place(top, lo, hi, height, z0, stand=False):
    if stand:     # a flat thing stood up, facing us
        top.rotation_euler = (math.radians(70), 0, 0)
        bpy.context.view_layer.update()
        pts = [o.matrix_world @ Vector(c) for o in top.children_recursive if o.type == "MESH" for c in o.bound_box]
        lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
        hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    s = height / max(1e-6, hi.z - lo.z)
    c = (lo + hi) / 2
    top.scale = (s, s, s)
    top.location = Vector((-c.x * s, -c.y * s, z0 - lo.z * s))
    return s

def halo(c, height):
    """One Sin's halo as the game shows it (Plugin/OneSin.cs): golden rings swelling out from his middle, one a second,
    each living 6 s; here the inner ones caught at once, facing us, and the warm light they throw"""
    lerp = lambda keys, t: next(a[1] + (b[1] - a[1]) * (t - a[0]) / (b[0] - a[0]) for a, b in zip(keys, keys[1:]) if t <= b[0])
    full = 2.6 * height / 1.093                       # the game: 2.6 x Size, the model 1.093 x Size tall
    img = bpy.data.images.load(os.path.join(ASSETS, "onesin_halo.png"))
    for k in range(3):                               # the three youngest: the older, wider ones only wash the room out here
        t = (k + 0.5) / 6
        d = full * lerp([(0, 0), (0.48, 0.73), (1, 1)], t); a = 0.38 * lerp([(0, 1), (0.29, 1), (0.66, 0.69), (0.98, 0), (1, 0)], t)
        me = bpy.data.meshes.new("halo"); r = d / 2
        me.from_pydata([(-r, 0, -r), (r, 0, -r), (r, 0, r), (-r, 0, r)], [], [(0, 1, 2, 3)])
        uv = me.uv_layers.new(name="UVMap")
        for li, q in zip(range(4), ((0, 0), (1, 0), (1, 1), (0, 1))): uv.data[li].uv = q
        m = bpy.data.materials.new("halo"); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear()
        tx = nt.nodes.new("ShaderNodeTexImage"); tx.image = img
        em = nt.nodes.new("ShaderNodeEmission"); em.inputs["Strength"].default_value = 1.8
        mul = nt.nodes.new("ShaderNodeMath"); mul.operation = "MULTIPLY"; mul.inputs[1].default_value = a
        tr = nt.nodes.new("ShaderNodeBsdfTransparent"); mix = nt.nodes.new("ShaderNodeMixShader"); add = nt.nodes.new("ShaderNodeOutputMaterial")
        nt.links.new(tx.outputs["Color"], em.inputs["Color"]); nt.links.new(tx.outputs["Alpha"], mul.inputs[0]); nt.links.new(mul.outputs[0], mix.inputs[0])
        nt.links.new(tr.outputs[0], mix.inputs[1]); nt.links.new(em.outputs[0], mix.inputs[2]); nt.links.new(mix.outputs[0], add.inputs[0])
        m.surface_render_method = "BLENDED"; me.materials.append(m)
        o = link(bpy.data.objects.new("halo", me)); o.location = c + Vector((0, 0.05 + 0.01 * k, 0))
    l = link(bpy.data.objects.new("halo light", bpy.data.lights.new("halo light", "POINT")))
    l.data.energy = 15; l.data.color = (1.0, 0.92, 0.5); l.data.shadow_soft_size = 0.3; l.location = c + Vector((0, -0.2, 0))

# ---------------------------------------------------------------- render
def render(name):
    reset()
    src, roots, height, in_pod, number, extra = ITEMS[name]
    sc = bpy.context.scene
    corner(number)
    z0 = 0.0
    if in_pod:
        lo_, hi_ = pod()
        z0 = (lo_ + hi_) / 2 - height / 2
    else:
        z0 = extra.get("lift", 0.0)
        pillow = pedestal() if extra.get("pedestal") else None
        if pillow: z0 = pillow.location.z + 0.06          # on the puff, sinking in a little
    top, lo, hi = load_item(src, roots)
    place(top, lo, hi, height, z0, extra.get("stand", False))
    if extra.get("turn"): top.rotation_euler.z += math.radians(extra["turn"])
    if extra.get("pair"):
        twin = top.copy(); link(twin)
        for o in list(top.children):
            c = o.copy(); link(c); c.parent = twin
        w_ = (hi.x - lo.x) * top.scale.x
        top.location.x -= w_ * 0.6; twin.location.x += w_ * 0.6
        top.rotation_euler.z = math.radians(10); twin.rotation_euler.z = math.radians(-6)
    if extra.get("halo") is not None: halo(Vector((0, 0, z0 + height * extra["halo"])), height)
    if not in_pod and extra.get("pedestal"):          # the shoes side on, toes to the right, and the pillow tipped up toward us, as in Lob Corp
        tilt = link(bpy.data.objects.new("tilt", None)); tilt.location = pillow.location
        bpy.context.view_layer.update()
        for o in [pillow] + [o for o in bpy.context.scene.objects if o.type == "EMPTY" and o.name.startswith("item")]:
            mw = o.matrix_world.copy(); o.parent = tilt; o.matrix_world = mw
        tilt.rotation_mode = "ZYX"; tilt.rotation_euler = (math.radians(18), 0, math.radians(-75))   # toes to our right, then tipped up
    # REPO's light: a dim, warm room, one ceiling lamp, and the player's flashlight on the abnormality
    w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (0.05, 0.045, 0.04, 1); w.node_tree.nodes["Background"].inputs[1].default_value = 1.0
    lamp = link(bpy.data.objects.new("lamp", bpy.data.lights.new("lamp", "AREA")))
    lamp.data.energy = 140; lamp.data.size = 0.8; lamp.data.color = (1.0, 0.82, 0.6); lamp.location = (0.2, 0.0, 2.95)
    cam = link(bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))); sc.camera = cam
    cam.data.lens = 34; cam.location = (0.45, -4.9, 1.45)
    aim = Vector((0.35, 0.6, 1.2))
    if extra.get("cam"): cam.location = extra["cam"][0]; aim = Vector(extra["cam"][1])
    cam.rotation_euler = (aim - cam.location).to_track_quat("-Z", "Y").to_euler()
    fl = link(bpy.data.objects.new("flashlight", bpy.data.lights.new("flashlight", "SPOT")))
    fl.data.energy = 520; fl.data.spot_size = math.radians(38); fl.data.spot_blend = 0.6; fl.data.color = (1.0, 0.93, 0.8)
    fl.location = cam.location + Vector((0.25, 0.3, -0.25))
    fl.data.energy *= min(1.0, ((cam.location - aim).length / 5.6) ** 2)      # the same light on it, however close we stand
    fl.rotation_euler = (Vector((0, 0.2, z0 + height * 0.5)) - fl.location).to_track_quat("-Z", "Y").to_euler()
    sc.render.engine = "BLENDER_EEVEE"
    LOW = 3                                           # REPO renders small and blows it up: chunky pixels
    sc.render.resolution_x, sc.render.resolution_y = 900 // LOW, 700 // LOW
    sc.view_settings.view_transform = "AgX"; sc.view_settings.look = "AgX - Medium High Contrast"
    sc.render.image_settings.file_format = "PNG"
    raw = os.path.join(OUT, "_" + name + ".png")
    sc.render.filepath = raw
    bpy.ops.render.render(write_still=True)
    finish(raw, os.path.join(OUT, name + ".jpg"), LOW)

def finish(raw, out, k):
    """REPO's screen: nearest-neighbour pixels, film grain, a vignette, a touch of colour fringe"""
    import numpy as np
    im = bpy.data.images.load(raw); w_, h_ = im.size
    a = np.array(im.pixels[:], dtype="float32").reshape(h_, w_, 4)[..., :3]
    a = a.repeat(k, 0).repeat(k, 1)
    H_, W_ = a.shape[:2]
    rng = np.random.default_rng(len(out))
    a = a + rng.normal(0, 0.035, a.shape[:2])[..., None]
    yy, xx = np.mgrid[0:H_, 0:W_]
    r = np.hypot((xx - W_ / 2) / (W_ / 2), (yy - H_ / 2) / (H_ / 2))
    a *= (1 - 0.45 * np.clip(r - 0.45, 0, 1) ** 1.5)[..., None]
    a[..., 0] = np.roll(a[..., 0], 2, 1); a[..., 2] = np.roll(a[..., 2], -2, 1)
    a = np.clip(a, 0, 1)
    o = bpy.data.images.new("out", W_, H_)
    o.pixels.foreach_set(np.concatenate([a, np.ones((H_, W_, 1))], 2).astype("float32").ravel())
    o.filepath_raw = out; o.file_format = "JPEG"; o.save()
    os.remove(raw)

for n in names: render(n)
