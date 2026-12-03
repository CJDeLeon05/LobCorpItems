import bpy, sys, os
src = sys.argv[sys.argv.index("--") + 1]; out = sys.argv[sys.argv.index("--") + 2]
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
bpy.ops.import_scene.gltf(filepath=src)
from mathutils import Vector
for o in bpy.data.objects:
    if o.type != 'MESH': print(o.name, o.type); continue
    bb = [o.matrix_world @ Vector(c) for c in o.bound_box]
    mn = Vector((min(v.x for v in bb), min(v.y for v in bb), min(v.z for v in bb))); mx = Vector((max(v.x for v in bb), max(v.y for v in bb), max(v.z for v in bb)))
    print(o.name, 'verts', len(o.data.vertices), 'faces', len(o.data.polygons), 'min', tuple(round(v,3) for v in mn), 'max', tuple(round(v,3) for v in mx), 'mats', [m.name for m in o.data.materials])
    import bmesh
    bm = bmesh.new(); bm.from_mesh(o.data); bm.verts.ensure_lookup_table()
    # count loose shells
    seen = set(); shells = []
    for v in bm.verts:
        if v.index in seen: continue
        stack=[v]; seen.add(v.index); n=0; zs=[]
        while stack:
            a=stack.pop(); n+=1; zs.append(a.co.z)
            for e in a.link_edges:
                b=e.other_vert(a)
                if b.index not in seen: seen.add(b.index); stack.append(b)
        shells.append((n, round(min(zs),3), round(max(zs),3)))
    shells.sort(reverse=True); print('  shells', len(shells), shells[:8])
# quick renders from front and side
sc = bpy.context.scene; sc.render.engine = 'BLENDER_EEVEE'; sc.render.resolution_x = sc.render.resolution_y = 600
for o in bpy.data.objects:
    if o.type=='MESH':
        o.data.materials.clear()
cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera = cam
L = bpy.data.objects.new('l', bpy.data.lights.new('l','SUN')); sc.collection.objects.link(L); L.rotation_euler=(0.6,0.2,0.5)
objs=[o for o in bpy.data.objects if o.type=='MESH']
pts=[o.matrix_world @ Vector(c) for o in objs for c in o.bound_box]
c=sum(pts,Vector())/len(pts); size=max((max(getattr(p,a) for p in pts)-min(getattr(p,a) for p in pts)) for a in 'xyz')
for name, d in (('px',(1,0,0)),('ny',(0,-1,0)),('py',(0,1,0)),('pz',(0,0,1))):
    cam.location = c + Vector(d)*size*2.5
    cam.rotation_euler = (c-cam.location).to_track_quat('-Z','Y' if d!=(0,0,1) else 'X').to_euler()
    sc.render.filepath = os.path.join(out, f'skull_{name}.png'); bpy.ops.render.render(write_still=True)
