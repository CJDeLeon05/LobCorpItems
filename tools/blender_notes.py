"""T-09-?? Notes from a Crazed Researcher: a spiral-bound notepad of scrawled pages, its top sheet's bottom corner curling up
(grey on its back), as in the game's sprite (docs/ref/notes_*.png). The page is docs/ref/notes_page.png (prep_notes.py).

blender -b --factory-startup -P blender_notes.py
Writes docs/preview/notes*.png and docs/preview/notes.blend, with one root for the exporter:
  Notes   the pad (origin: the middle of its bottom)
Blender: z up. The pad lies flat, its spiral along the top edge (+y), the page facing up.
"""
import bpy, bmesh, math, os
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "..", "docs", "preview")
PAGE = os.path.join(HERE, "..", "docs", "ref", "notes_page.png")
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
sc = bpy.context.scene

def srgb(r, g, b):
    f = lambda v: (v / 255) / 12.92 if v / 255 <= 0.04045 else ((v / 255 + 0.055) / 1.055) ** 2.4
    return (f(r), f(g), f(b), 1)
def mat(name, rgb, rough=0.8, metal=0.0):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = srgb(*rgb); b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal; m.diffuse_color = srgb(*rgb)
    return m
M = {
    "page": mat("page", (232, 230, 220), 0.9),
    "page_back": mat("page_back", (150, 150, 144), 0.9),      # the folded corner's back (the sprite's grey)
    "edges": mat("edges", (205, 203, 192), 0.95),             # the pages' edges
    "edge_line": mat("edge_line", (150, 148, 140), 0.95),
    "board": mat("board", (120, 112, 98), 0.9),               # the card at the back
    "ring": mat("ring", (150, 138, 108), 0.4, 0.7),           # the sprite's dull brass coil
    "floor": mat("floor", (70, 72, 76), 0.9),
}
img = bpy.data.images.load(PAGE)
t = M["page"].node_tree.nodes.new("ShaderNodeTexImage"); t.image = img
M["page"].node_tree.links.new(t.outputs["Color"], M["page"].node_tree.nodes["Principled BSDF"].inputs["Base Color"])

def link(o): sc.collection.objects.link(o); return o
def obj(name, bm, mats, smooth=False):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    for m in mats: me.materials.append(m)
    for p in me.polygons: p.use_smooth = smooth
    return link(bpy.data.objects.new(name, me))

PW, PL = 0.16, 0.21          # the page, 16 x 21 cm (x across, y from the bottom edge to the spiral)
T = 0.014                    # the block of pages
BT = 0.002                   # the card at the back
HOLE = 0.012                 # the punched strip under the spiral, at the top

# ---------------------------------------------------------------- the block of pages and the card under them
def block():
    bm = bmesh.new()
    def box(x0, x1, y0, y1, z0, z1, k):
        vs = [bm.verts.new(v) for v in ((x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0), (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1))]
        for f in ((0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)):
            bm.faces.new([vs[i] for i in f]).material_index = k
    box(-PW / 2, PW / 2, -PL / 2, PL / 2, 0, BT, 1)
    # the pages, in a few slabs so their edges show lines
    n = 5
    for i in range(n):
        z0 = BT + (T - BT) * i / n; z1 = BT + (T - BT) * (i + 1) / n - 0.0004
        inset = 0.0015 * ((i * 7) % 3)
        box(-PW / 2 + inset, PW / 2 - inset * 0.5, -PL / 2 + inset, PL / 2 - 0.001, z0, z1, 0)
        box(-PW / 2 + inset + 0.0005, PW / 2 - inset * 0.5 - 0.0005, -PL / 2 + inset + 0.0005, PL / 2 - 0.0015, z1, z1 + 0.0004, 2)
    return obj("block", bm, [M["edges"], M["board"], M["edge_line"]])

# ---------------------------------------------------------------- the top sheet: its writing, its top-right corner folded over
FOLD_A = Vector((-PW / 2 + 0.035, -PL / 2, 0))               # the fold runs from here (on the bottom edge)
FOLD_B = Vector((PW / 2, -PL / 2 + 0.12, 0))                 # to here (on the right edge): the bottom corner curls up
TURN_AT_FOLD, TURN_LOSS = 125.0, 70.0                        # the flap's angle at the fold, and how much it leans back out by its tip
def sheet():
    bm = bmesh.new(); uv = bm.loops.layers.uv.new("UVMap")
    nx, ny = 32, 42
    fold_d = (FOLD_B - FOLD_A).normalized()
    fold_n = Vector((fold_d.y, -fold_d.x, 0))            # points away from the corner... make it point to the corner
    if fold_n.dot(Vector((PW / 2, -PL / 2, 0)) - FOLD_A) < 0: fold_n = -fold_n
    z = T + 0.0003
    grid = {}
    for j in range(ny + 1):
        for i in range(nx + 1):
            p = Vector((-PW / 2 + PW * i / nx, -PL / 2 + (PL - HOLE * 0.4) * j / ny, z))
            grid[i, j] = p
    flat, flap = [], []
    for j in range(ny):
        for i in range(nx):
            q = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]
            ctr = sum((grid[k] for k in q), Vector()) / 4
            (flap if (ctr - FOLD_A).dot(fold_n) > 0 else flat).append(q)
    def put(quads, folded, back=False):
        vmap = {}
        for q in quads:
            vs = []
            for k in q:
                if k not in vmap:
                    p = grid[k].copy()
                    if folded:
                        # lifted off the page and curling: steep at the fold, leaning back out at its tip
                        o = Vector((FOLD_A.x, FOLD_A.y, z))
                        dd = (p - o).dot(fold_n)
                        along = (p - o).dot(fold_d)
                        q_ = Vector((0, 0, 0)); steps = 24
                        for st in range(steps):
                            sd = dd * (st + 0.5) / steps
                            a = math.radians(TURN_AT_FOLD - TURN_LOSS * min(1.0, sd / 0.11))
                            q_ += (fold_n * math.cos(a) + Vector((0, 0, 1)) * math.sin(a)) * (dd / steps)
                        p = o + fold_d * along + q_
                        if back:
                            a = math.radians(TURN_AT_FOLD - TURN_LOSS * min(1.0, dd / 0.11))
                            p -= (Vector((0, 0, 1)) * math.cos(a) - fold_n * math.sin(a)) * 0.0004
                    vmap[k] = bm.verts.new(p)
                vs.append(vmap[k])
            if back: vs = vs[::-1]
            f = bm.faces.new(vs); f.material_index = 0
            for l, k in zip(f.loops, (q[::-1] if back else q)):
                l[uv].uv = ((2 + (1 - k[0] / nx)) / 3 if back else (k[0] / nx) / 3, k[1] / ny)   # the top sheet; its back (mirrored, to read from behind)
    put(flat, False)
    put(flap, True)
    put(flap, True, back=True)
    # the strip under the fold: the next page, showing where the corner came away
    return obj("sheet", bm, [M["page"], M["page_back"]], smooth=True)

def under_corner():
    """the page underneath, where the folded corner was: written on too"""
    bm = bmesh.new(); uv = bm.loops.layers.uv.new("UVMap")
    fold_d = (FOLD_B - FOLD_A).normalized()
    c = Vector((PW / 2, PL / 2 - HOLE * 0.4, 0))
    pts = [FOLD_A, Vector((PW / 2, -PL / 2, 0)), FOLD_B]
    vs = [bm.verts.new((p.x, p.y, T + 0.0001)) for p in pts]
    f = bm.faces.new(vs)
    for l, p in zip(f.loops, pts): l[uv].uv = ((1 + (p.x + PW / 2) / PW) / 3, (p.y + PL / 2) / (PL - HOLE * 0.4))   # the right page: the next one
    return obj("under", bm, [M["page"]])

# ---------------------------------------------------------------- the coil: rings through the top edge
def rings():
    bm = bmesh.new()
    n = 9; R = 0.0095; r = 0.0013
    for k in range(n):
        x = -PW / 2 + 0.012 + (PW - 0.024) * k / (n - 1)
        cy, cz = PL / 2 - HOLE * 0.45, T * 0.55
        seg, sides = 20, 6
        loops = []
        for s in range(seg):
            a = 2 * math.pi * s / seg
            ctr = Vector((x + 0.0012 * math.sin(a), cy + R * math.cos(a), cz + R * 1.15 * math.sin(a)))
            tang = Vector((0, -math.sin(a), math.cos(a)))
            n1 = Vector((1, 0, 0)); n2 = tang.cross(n1)
            loops.append([bm.verts.new(ctr + r * (math.cos(2 * math.pi * q / sides) * n1 + math.sin(2 * math.pi * q / sides) * n2)) for q in range(sides)])
        for s in range(seg):
            a, b = loops[s], loops[(s + 1) % seg]
            for q in range(sides):
                bm.faces.new((a[q], a[(q + 1) % sides], b[(q + 1) % sides], b[q]))
    return obj("rings", bm, [M["ring"]], smooth=True)

parts = [block(), sheet(), under_corner(), rings()]
root = link(bpy.data.objects.new("Notes", None))
for p in parts: p.parent = root

# ---------------------------------------------------------------- previews
fl = bpy.data.meshes.new("floor"); fl.from_pydata([(-1, -1, 0), (1, -1, 0), (1, 1, 0), (-1, 1, 0)], [], [(0, 1, 2, 3)]); fl.materials.append(M["floor"])
link(bpy.data.objects.new("floor", fl))
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (0.03, 0.03, 0.035, 1)
def light(loc, energy, size=0.6):
    l = link(bpy.data.objects.new("l", bpy.data.lights.new("l", "AREA"))); l.data.energy = energy; l.data.size = size; l.location = loc
    l.rotation_euler = (Vector((0, 0, 0)) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
light((-0.4, -0.5, 0.7), 25); light((0.5, 0.3, 0.4), 8)
cam = link(bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))); sc.camera = cam
sc.render.engine = "CYCLES"; sc.cycles.samples = 48
def shot(name, loc, target, lens, w_=700, h_=700):
    sc.render.resolution_x, sc.render.resolution_y = w_, h_
    cam.location = loc; cam.data.lens = lens
    cam.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    sc.render.filepath = os.path.join(OUT, name + ".png"); bpy.ops.render.render(write_still=True)
shot("notes", (-0.25, -0.42, 0.45), (0, 0, 0.005), 50)
shot("notes_top", (0, 0, 0.6), (0, 0, 0), 50)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "notes.blend"))
