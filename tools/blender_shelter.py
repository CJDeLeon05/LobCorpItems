"""T-09-82 Shelter from the 27th of March: a steel bunker door set into a wall, and the shelter behind it.
The room follows the game's portrait (docs/ref/shelter_portrait.png): grey concrete, two great pillars marked A01 and
A02, supply crates with Company P's logo stacked against the far wall, pale light through tall windows, old blood.

blender -b --factory-startup -P blender_shelter.py
Writes docs/preview/shelter*.png, docs/preview/shelter.blend, and assets/shelter_room.cols, with two roots:
  ShelterDoor   the door in its frame (origin: the foot of the doorway, on the wall's face; it stands out along +y)
  ShelterRoom   the room (origin: the middle of its floor); its exit door is the same door, placed by the game
Blender: z up, +y is the game's +z. shelter_room.cols: int n, then n boxes of 6 floats (centre xyz, size xyz) in the
game's axes, for the room's colliders.
"""
import bpy, bmesh, math, os, random, struct
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "..", "docs", "preview")
ASSETS = os.path.join(HERE, "..", "assets")
random.seed(2703)
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
sc = bpy.context.scene

def srgb(r, g, b):
    f = lambda v: (v / 255) / 12.92 if v / 255 <= 0.04045 else ((v / 255 + 0.055) / 1.055) ** 2.4
    return (f(r), f(g), f(b), 1)
def mat(name, rgb, rough=0.8, metal=0.0, emit=0.0):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = srgb(*rgb); b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal; m.diffuse_color = srgb(*rgb)
    if emit: b.inputs["Emission Color"].default_value = srgb(*rgb); b.inputs["Emission Strength"].default_value = emit
    return m
M = {
    "steel": mat("steel", (132, 137, 142), 0.5, 0.6), "steel_dark": mat("steel_dark", (78, 82, 87), 0.6, 0.6),
    "frame": mat("frame", (98, 102, 107), 0.6, 0.5), "rust": mat("rust", (106, 64, 40), 0.9),
    "hazard_y": mat("hazard_y", (196, 160, 40), 0.7), "hazard_k": mat("hazard_k", (28, 28, 28), 0.7),
    "stencil": mat("stencil", (206, 204, 196), 0.8), "blood": mat("blood", (96, 10, 12), 0.5),
    "blood_old": mat("blood_old", (70, 14, 14), 0.7), "logo_w": mat("logo_w", (220, 222, 226), 0.6),
    "logo_b": mat("logo_b", (34, 64, 150), 0.6),
    "concrete": mat("concrete", (120, 120, 116)), "concrete_dark": mat("concrete_dark", (92, 92, 90)),
    "concrete_floor": mat("concrete_floor", (134, 132, 126)), "pillar": mat("pillar", (100, 98, 96)),
    "crate": mat("crate", (48, 48, 50), 0.6, 0.3), "crate_slot": mat("crate_slot", (30, 30, 32), 0.7),
    "window": mat("window", (200, 204, 206), 0.3, 0, 1.5), "mullion": mat("mullion", (70, 72, 72)),
    "floor": mat("floor", (70, 72, 76), 0.9),
}
def link(o): sc.collection.objects.link(o); return o
def obj_from_bm(name, bm, mats):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    for m in mats: me.materials.append(m)
    return link(bpy.data.objects.new(name, me))
def box(parts, name, c, s, m, bevel=0.0):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1)
    bmesh.ops.scale(bm, vec=s, verts=bm.verts); bmesh.ops.translate(bm, vec=c, verts=bm.verts)
    o = obj_from_bm(name, bm, [M[m]])
    if bevel: bv = o.modifiers.new("b", "BEVEL"); bv.width = bevel; bv.segments = 1
    parts.append(o); return o
def cyl(parts, name, c, r, h, m, axis="Z", seg=24):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r, radius2=r, depth=h)
    if axis == "Y": bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=Matrix.Rotation(math.pi / 2, 3, "X"), verts=bm.verts)
    if axis == "X": bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=Matrix.Rotation(math.pi / 2, 3, "Y"), verts=bm.verts)
    bmesh.ops.translate(bm, vec=c, verts=bm.verts)
    o = obj_from_bm(name, bm, [M[m]]); parts.append(o); return o
def torus(parts, name, c, R, r, m):
    bm = bmesh.new(); seg, ring = 32, 8; rows = []
    for i in range(seg):
        a = 2 * math.pi * i / seg; row = []
        for j in range(ring):
            b = 2 * math.pi * j / ring
            p = Vector(((R + r * math.cos(b)) * math.cos(a), r * math.sin(b), (R + r * math.cos(b)) * math.sin(a)))
            row.append(bm.verts.new(p + Vector(c)))
        rows.append(row)
    for i in range(seg):
        for j in range(ring):
            a, b = rows[i], rows[(i + 1) % seg]
            bm.faces.new((a[j], b[j], b[(j + 1) % ring], a[(j + 1) % ring]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    o = obj_from_bm(name, bm, [M[m]])
    for f in o.data.polygons: f.use_smooth = True
    parts.append(o); return o
def text(parts, name, body, c, size, m, facing="+y", depth=0.004, rot_z=0.0):
    cu = bpy.data.curves.new(name, "FONT"); cu.body = body; cu.size = size; cu.extrude = depth
    cu.align_x = "CENTER"; cu.align_y = "CENTER"
    t = link(bpy.data.objects.new(name + "_t", cu))
    t.rotation_euler = (math.pi / 2, 0, {"+y": math.pi, "-y": 0.0, "+x": math.pi / 2, "-x": -math.pi / 2}[facing] + rot_z)
    t.location = c
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(t.evaluated_get(dg)); me.transform(t.matrix_world)
    bpy.data.objects.remove(t)
    me.materials.clear(); me.materials.append(M[m])
    o = link(bpy.data.objects.new(name, me)); parts.append(o); return o
def splat(parts, name, c, r, normal, m="blood", n=14):
    """an irregular flat stain, laid on a surface facing `normal`"""
    bm = bmesh.new(); rim = []
    for k in range(n):
        a = 2 * math.pi * k / n
        rr = r * random.uniform(0.45, 1.15)
        rim.append(bm.verts.new((math.cos(a) * rr, math.sin(a) * rr * random.uniform(0.6, 1.0), 0)))
    bm.faces.new(rim)
    for _ in range(random.randint(2, 5)):                     # drips and spatter
        a = random.uniform(0, 2 * math.pi); d = r * random.uniform(1.2, 2.2); s = r * random.uniform(0.08, 0.22)
        dots = [bm.verts.new((math.cos(a) * d + math.cos(b) * s, math.sin(a) * d + math.sin(b) * s, 0)) for b in [2 * math.pi * i / 6 for i in range(6)]]
        bm.faces.new(dots)
    q = Vector((0, 0, 1)).rotation_difference(Vector(normal))
    bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=q.to_matrix(), verts=bm.verts)
    bmesh.ops.translate(bm, vec=c, verts=bm.verts)
    o = obj_from_bm(name, bm, [M[m]]); parts.append(o); return o

# ================================================================ the door, standing out of a wall along +y
door = []
FW, FH, FD = 1.5, 2.45, 0.14          # the frame
OW, OH = 1.1, 2.1                     # the opening
box(door, "frame_l", (-(FW + OW) / 4, FD / 2, FH / 2), ((FW - OW) / 2, FD, FH), "frame", 0.01)
box(door, "frame_r", ((FW + OW) / 4, FD / 2, FH / 2), ((FW - OW) / 2, FD, FH), "frame", 0.01)
box(door, "frame_t", (0, FD / 2, (FH + OH) / 2), (OW, FD, FH - OH), "frame", 0.01)
box(door, "sill", (0, FD / 2 + 0.01, 0.02), (FW, FD + 0.02, 0.04), "steel_dark", 0.005)
# a hazard band across the lintel
for k in range(9):
    x = -OW / 2 + (k + 0.5) * OW / 9
    b = box(door, f"hz{k}", (x, FD + 0.002, (FH + OH) / 2), (OW / 9, 0.004, 0.12), "hazard_y" if k % 2 == 0 else "hazard_k")
    b.rotation_euler = (0, math.radians(0), 0)
text(door, "stencil", "27.03", (0, FD + 0.005, FH - 0.06), 0.09, "stencil", "+y")
# the leaf: heavy, set a little back in the frame
LD = 0.1
leaf_y = FD - 0.03 - LD / 2
box(door, "leaf", (0, leaf_y, OH / 2), (OW - 0.03, LD, OH - 0.03), "steel", 0.012)
for z in (0.35, 1.05, 1.75):                                   # reinforcing ribs
    box(door, f"rib{z}", (0, leaf_y + LD / 2 + 0.012, z), (OW - 0.14, 0.024, 0.07), "steel_dark", 0.006)
for x in (-OW / 2 + 0.09, OW / 2 - 0.09):
    box(door, f"stile{x}", (x, leaf_y + LD / 2 + 0.012, OH / 2), (0.07, 0.024, OH - 0.14), "steel_dark", 0.006)
# rivets along the stiles
for x in (-OW / 2 + 0.09, OW / 2 - 0.09):
    for k in range(9):
        cyl(door, f"rivet{x}{k}", (x, leaf_y + LD / 2 + 0.026, 0.15 + k * 0.225), 0.011, 0.012, "steel", "Y", 8)
# the wheel lock
WZ = 1.12
cyl(door, "hub", (0, leaf_y + LD / 2 + 0.03, WZ), 0.05, 0.06, "steel_dark", "Y", 20)
torus(door, "wheel", (0, leaf_y + LD / 2 + 0.07, WZ), 0.2, 0.018, "steel_dark")
for k in range(4):
    a = math.pi / 4 + k * math.pi / 2
    s = box(door, f"spoke{k}", (math.cos(a) * 0.1, leaf_y + LD / 2 + 0.07, WZ + math.sin(a) * 0.1), (0.2, 0.02, 0.02), "steel_dark")
    s.rotation_euler = (0, -a, 0)
    s.location = Vector((0, leaf_y + LD / 2 + 0.07, WZ)) + Matrix.Rotation(-a, 3, "Y") @ Vector((0.1, 0, 0)) - Vector((0, 0, 0))
    s.data.transform(Matrix.Translation(-Vector((math.cos(a) * 0.1, leaf_y + LD / 2 + 0.07, WZ + math.sin(a) * 0.1))))
# hinges, the viewer's right (-x)
for z in (0.3, 1.05, 1.8):
    cyl(door, f"hinge{z}", (-OW / 2 + 0.005, leaf_y + LD / 2 + 0.02, z), 0.035, 0.22, "steel_dark", "Z", 12)
# Company P's mark, a plate up on the leaf
cyl(door, "logo_plate", (0, leaf_y + LD / 2 + 0.004, 1.53), 0.14, 0.008, "steel_dark", "Y", 32)   # the game lays the logo on it
# rust and old blood
splat(door, "rust_a", (0.3, leaf_y + LD / 2 + 0.003, 0.25), 0.12, (0, 1, 0), "rust")
splat(door, "rust_b", (-0.25, leaf_y + LD / 2 + 0.003, 1.4), 0.07, (0, 1, 0), "rust")
splat(door, "blood_a", (0.32, leaf_y + LD / 2 + 0.004, 1.0), 0.1, (0, 1, 0), "blood_old")
splat(door, "blood_b", (0.5, FD + 0.004, 0.8), 0.06, (0, 1, 0), "blood")

# ================================================================ the room (the game's axes, in Blender's: y is depth)
room = []
cols = []
def slab(name, c, s, m, collide=True, bevel=0.0):
    box(room, name, c, s, m, bevel)
    if collide: cols.append((c, s))
W, D, H = 8.0, 10.0, 4.2
T = 0.4
# the concrete shell: its own pieces, so the game can give each a concrete texture of its own
shell = {"floor": [], "ceiling": [], "walls": [], "pillars": []}
def shell_slab(group, name, c, s_, m):
    slab(name, c, s_, m); shell[group].append(room.pop())
shell_slab("floor", "floor", (0, 0, -T / 2), (W + 2 * T, D + 2 * T, T), "concrete_floor")
shell_slab("ceiling", "ceiling", (0, 0, H + T / 2), (W + 2 * T, D + 2 * T, T), "concrete_dark")
shell_slab("walls", "wall_l", (-W / 2 - T / 2, 0, H / 2), (T, D, H), "concrete")
shell_slab("walls", "wall_r", (W / 2 + T / 2, 0, H / 2), (T, D, H), "concrete")
shell_slab("walls", "wall_back", (0, -D / 2 - T / 2, H / 2), (W + 2 * T, T, H), "concrete")          # the exit door goes here
shell_slab("walls", "wall_far", (0, D / 2 + T / 2, H / 2), (W + 2 * T, T, H), "concrete")
# the windows are on the back wall, either side of the exit, where the portrait's camera stands: their light falls on
# the bare far wall (the game draws the panes' light there)
for x in (-2.5, 2.5):
    box(room, f"win{x}", (x, -D / 2 + 0.01, 2.3), (1.5, 0.02, 2.4), "window")
    box(room, f"mull_v{x}", (x, -D / 2 + 0.03, 2.3), (0.08, 0.03, 2.4), "mullion")
    box(room, f"mull_h{x}", (x, -D / 2 + 0.03, 2.3), (1.5, 0.03, 0.08), "mullion")
    box(room, f"sill{x}", (x, -D / 2 + 0.06, 1.08), (1.6, 0.12, 0.05), "concrete_dark")
# a skirting band round the walls
for name, c, s in (("sk_l", (-W / 2 + 0.01, 0, 0.15), (0.02, D, 0.3)), ("sk_r", (W / 2 - 0.01, 0, 0.15), (0.02, D, 0.3)),
                   ("sk_f", (0, D / 2 - 0.01, 0.15), (W, 0.02, 0.3)), ("sk_b", (0, -D / 2 + 0.01, 0.15), (W, 0.02, 0.3))):
    box(room, name, c, s, "concrete_dark")
# the two pillars, their names painted round them on a pale band (as in the portrait)
M["band"] = mat("band", (150, 148, 142))
def wrap_on_pillar(o, cx, cy, R):
    """bend a flat piece (laid in the plane y = cy - R, facing -y) round the pillar's curve"""
    for v in o.data.vertices:
        dx = v.co.x - cx; out = (cy - R) - v.co.y          # how far it stands proud of the plane
        a = dx / R; r = R + 0.003 + max(out, 0.0)
        v.co.x = cx + r * math.sin(a); v.co.y = cy - r * math.cos(a)
for x, label in ((-1.6, "A01"), (1.6, "A02")):
    PR = 0.55
    cyl(room, f"pillar{label}", (x, 0.8, H / 2), PR, H, "pillar", "Z", 48); shell["pillars"].append(room.pop())
    cols.append(((x, 0.8, H / 2), (0.9, 0.9, H)))
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=False, segments=48, radius1=PR + 0.002, radius2=PR + 0.002, depth=0.5)
    bmesh.ops.translate(bm, vec=(x, 0.8, 1.0), verts=bm.verts)
    room.append(obj_from_bm(f"band{label}", bm, [M["band"]]))
    t = text(room, f"label{label}", label, (x, 0.8 - PR, 1.0), 0.36, "stencil", "-y", 0.002)
    wrap_on_pillar(t, x, 0.8, PR)
# a bunker's ceiling: pipes along it, a ventilation duct down the middle
for x in (-3.5, -3.25, 3.4):
    cyl(room, f"pipe{x}", (x, 0, H - 0.25), 0.07 if x != -3.25 else 0.045, D, "steel_dark", "Y", 16)
    for y in (-3.5, 0.0, 3.5):
        box(room, f"pipe_clamp{x}{y}", (x, y, H - 0.12), (0.18, 0.05, 0.2), "frame")
box(room, "duct", (0, 0, H - 0.22), (0.7, D, 0.4), "frame", 0.01)
for y in (-3.0, 1.5):
    box(room, f"vent{y}", (0, y, H - 0.425), (0.5, 0.5, 0.02), "steel_dark")
    for k in range(5): box(room, f"vent_slat{y}{k}", (0, y - 0.2 + k * 0.1, H - 0.44), (0.46, 0.02, 0.02), "frame")
# a hazard stripe on the floor before the way out
for k in range(10):
    x = -1.0 + (k + 0.5) * 0.2
    b = box(room, f"floor_hz{k}", (x, -D / 2 + 0.9, 0.002), (0.2, 0.25, 0.004), "hazard_y" if k % 2 == 0 else "hazard_k")
# supply crates with the P mark, stacked by the far wall
M["chest_trim"] = mat("chest_trim", (86, 88, 92), 0.45, 0.6); M["chest_seam"] = mat("chest_seam", (18, 18, 20), 0.8)
M["chest_accent"] = mat("chest_accent", (40, 86, 170), 0.4)
def crate(name, c, w=1.2, h=0.8, d=0.8):
    """Company P's supply chest: a chamfered metal case, its lid seam, armoured corners, vents, a latch, a blue strip"""
    slab(name, c, (w, d, h), "crate", True, 0.035)
    x0, y0, z0 = c; fy = y0 - d / 2
    box(room, f"{name}_seam", (x0, y0, z0 + h * 0.28), (w + 0.006, d + 0.006, 0.018), "chest_seam")
    box(room, f"{name}_lid", (x0, y0, z0 + h / 2 + 0.006), (w - 0.12, d - 0.12, 0.012), "chest_trim", 0.003)   # stands proud of the top (flush, the two faces fight)
    for sx in (-1, 1):
        for sz in (-1, 1):
            box(room, f"{name}_corner{sx}{sz}", (x0 + sx * (w / 2 - 0.035), fy + 0.03, z0 + sz * (h / 2 - 0.06)), (0.09, 0.08, 0.13), "chest_trim", 0.012)
            box(room, f"{name}_cornerb{sx}{sz}", (x0 + sx * (w / 2 - 0.035), y0 + d / 2 - 0.03, z0 + sz * (h / 2 - 0.06)), (0.09, 0.08, 0.13), "chest_trim", 0.012)
    for k in range(3):
        box(room, f"{name}_slot{k}", (x0 - w / 2 + 0.2 + k * 0.11, fy - 0.004, z0 - 0.02), (0.06, 0.012, h * 0.45), "crate_slot", 0.004)
    box(room, f"{name}_latch", (x0, fy - 0.012, z0 + h * 0.28), (0.12, 0.03, 0.07), "chest_trim", 0.006)
    box(room, f"{name}_strip", (x0, fy - 0.003, z0 - h / 2 + 0.07), (w - 0.2, 0.008, 0.025), "chest_accent")
    # Company P's mark goes on at (x0 + w/2 - 0.2, front, z0 - 0.02): the game lays the portrait's own logo there
crate("crate_a", (0.0, D / 2 - 0.9, 0.4)); crate("crate_b", (0.0, D / 2 - 0.9, 1.2))
crate("crate_c", (-1.35, D / 2 - 0.9, 0.4), 1.0); crate("crate_d", (1.6, D / 2 - 0.9, 0.4), 1.3)
crate("crate_e", (-3.3, D / 2 - 2.6, 0.4), 1.0)
# ---------------------------------------------------------------- roots
def root(name, kids):
    r = link(bpy.data.objects.new(name, None))
    for p in kids: p.parent = r
    return r
root("ShelterDoor", door)
root("ShelterRoom", room)
for g, objs in shell.items(): root("Shelter" + g.capitalize(), objs)
for objs in shell.values(): room.extend(objs)          # (the previews below show the whole room)
with open(os.path.join(ASSETS, "shelter_room.cols"), "wb") as f:
    f.write(struct.pack("<i", len(cols)))
    for (cx, cy, cz), (sx, sy, sz) in cols: f.write(struct.pack("<6f", cx, cz, cy, sx, sz, sy))   # to the game's axes
print("COLS", len(cols))

# ---------------------------------------------------------------- previews
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (0.05, 0.05, 0.06, 1)
cam = link(bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))); sc.camera = cam
sc.render.engine = "CYCLES"; sc.cycles.samples = 48
def light(loc, energy, size=2, target=(0, 0, 1)):
    l = link(bpy.data.objects.new("l", bpy.data.lights.new("l", "AREA"))); l.data.energy = energy; l.data.size = size; l.location = loc
    l.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler(); return l
def shot(name, loc, target, lens, w_=900, h_=700):
    sc.render.resolution_x, sc.render.resolution_y = w_, h_
    cam.location = loc; cam.data.lens = lens
    cam.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    sc.render.filepath = os.path.join(OUT, name + ".png"); bpy.ops.render.render(write_still=True)
# the door on a wall
for o in room: o.hide_render = True
wall = bpy.data.meshes.new("wall"); wall.from_pydata([(-3, 0, 0), (3, 0, 0), (3, 0, 3), (-3, 0, 3)], [], [(0, 1, 2, 3)]); wall.materials.append(M["concrete"])
wo = link(bpy.data.objects.new("wall", wall))
fl = bpy.data.meshes.new("fl"); fl.from_pydata([(-3, 0, 0), (3, 0, 0), (3, 4, 0), (-3, 4, 0)], [], [(0, 1, 2, 3)]); fl.materials.append(M["floor"])
flo = link(bpy.data.objects.new("fl", fl))
l1 = light((-1.5, 3, 2.5), 250, target=(0, 0, 1.1)); l2 = light((2, 2, 1.5), 90, target=(0, 0, 1.1))
shot("shelter_door", (1.2, 3.6, 1.5), (0, 0, 1.15), 40, 700, 900)
for o in (wo, flo, l1, l2): bpy.data.objects.remove(o)
for o in door: o.hide_render = True
for o in room: o.hide_render = False
# a copy of the door on the back wall, inside
for o in door:
    c = o.copy(); c.data = o.data; c.parent = None; c.hide_render = False
    c.matrix_world = Matrix.Translation((0, -D / 2, 0)) @ o.matrix_world; link(c)
for x, y in ((-2, -2), (2, -2), (-2, 2.5), (2, 2.5)):
    p = link(bpy.data.objects.new("pl", bpy.data.lights.new("pl", "POINT"))); p.data.energy = 120; p.location = (x, y, H - 0.4)
shot("shelter_room", (0, -4.2, 1.6), (0, 3, 1.3), 24, 1000, 700)
shot("shelter_room_back", (0.5, 3.0, 1.6), (0, -5, 1.1), 26, 1000, 700)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "shelter.blend"))
