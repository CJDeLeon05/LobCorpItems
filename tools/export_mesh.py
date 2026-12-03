"""Export a model from a .blend (made by one of the blender_*.py scripts) into the mod's mesh format, with a flat-colour palette.

    blender -b --factory-startup <file.blend> -P export_mesh.py -- <root object> <name> <out dir>

Exports the root object (if it is a mesh) and everything under it.
Writes <out>/<name>.mesh and <out>/<name>_albedo.png:
  .mesh: int vertexCount, int indexCount, float3 positions, float3 normals, float2 uvs, int indices
         (metres, Unity axes: y up, front +z; Blender (x, y, z) -> (x, z, y) with the winding reversed)
  palette: one 4 px cell per material colour, UV at the cell's centre.
The model's lowest point sits at y = 0, centred in x and z.
"""
import os, struct, sys
import bpy

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
ROOT, NAME = argv[0], argv[1]
OUT = os.path.abspath(argv[2]) if len(argv) > 2 else os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "assets"))
os.makedirs(OUT, exist_ok=True)

root = bpy.data.objects[ROOT]
dg = bpy.context.evaluated_depsgraph_get()
inv = root.matrix_world.inverted()

def colour(m):
    if m is None: return (255, 255, 255)
    b = m.node_tree.nodes.get("Principled BSDF") if m.use_nodes else None
    c = b.inputs["Base Color"].default_value if b else m.diffuse_color
    f = lambda v: v * 12.92 if v <= 0.0031308 else 1.055 * v ** (1 / 2.4) - 0.055   # linear -> sRGB
    return tuple(int(round(max(0, min(1, f(c[i]))) * 255)) for i in range(3))

palette = []          # colours in cell order
def cell(rgb):
    if rgb not in palette: palette.append(rgb)
    return palette.index(rgb)

tris = []             # (pos[3], nrm[3], cell)
for o in [root] + list(root.children_recursive):
    if o.type != "MESH": continue
    ev = o.evaluated_get(dg)
    me = ev.to_mesh()
    me.calc_loop_triangles()
    mw = inv @ o.matrix_world
    nw = mw.to_3x3().inverted().transposed()
    mats = [colour(s.material) for s in ev.material_slots] or [(255, 255, 255)]
    try: corner = me.corner_normals            # Blender 4.1+
    except AttributeError: me.calc_normals_split(); corner = None
    for t in me.loop_triangles:
        rgb = mats[min(t.material_index, len(mats) - 1)]
        ps, ns = [], []
        for li, vi in zip(t.loops, t.vertices):
            ps.append(mw @ me.vertices[vi].co)
            n = corner[li].vector if corner is not None else me.loops[li].normal
            if not t.use_smooth: n = t.normal
            ns.append((nw @ n).normalized())
        tris.append((ps, ns, cell(rgb)))
    ev.to_mesh_clear()

xs = [p.x for t in tris for p in t[0]]; ys = [p.y for t in tris for p in t[0]]; zs = [p.z for t in tris for p in t[0]]
cx, cy, z0 = (min(xs) + max(xs)) / 2, (min(ys) + max(ys)) / 2, min(zs)

n = len(palette)
verts, index, seen = [], [], {}
for ps, ns, k in tris:
    uv = ((k + 0.5) / n, 0.5)
    ids = []
    for p, nr in zip(ps, ns):
        key = (round(p.x - cx, 5), round(p.z - z0, 5), round(p.y - cy, 5), round(nr.x, 3), round(nr.z, 3), round(nr.y, 3), k)
        if key not in seen:
            seen[key] = len(verts)
            verts.append(((p.x - cx, p.z - z0, p.y - cy), (nr.x, nr.z, nr.y), uv))
        ids.append(seen[key])
    index += [ids[0], ids[2], ids[1]]          # y/z swap mirrors: reverse the winding

with open(os.path.join(OUT, NAME + ".mesh"), "wb") as f:
    f.write(struct.pack("<ii", len(verts), len(index)))
    for v in verts: f.write(struct.pack("<3f", *v[0]))
    for v in verts: f.write(struct.pack("<3f", *v[1]))
    for v in verts: f.write(struct.pack("<2f", *v[2]))
    f.write(struct.pack("<%di" % len(index), *index))

img = bpy.data.images.new(NAME + "_albedo", 4 * n, 4, alpha=True)
img.colorspace_settings.name = "sRGB"
px = []
for y in range(4):
    for x in range(4 * n):
        r, g, b = palette[x // 4]
        px += [r / 255, g / 255, b / 255, 1.0]
img.pixels = px
img.filepath_raw = os.path.join(OUT, NAME + "_albedo.png"); img.file_format = "PNG"; img.save()

size = (max(xs) - min(xs), max(zs) - min(zs), max(ys) - min(ys))
print("EXPORT verts=%d tris=%d colours=%d size(w,h,d)=%.3f,%.3f,%.3f" % (len(verts), len(index) // 3, n, *size))
print("EXPORT palette", palette)
