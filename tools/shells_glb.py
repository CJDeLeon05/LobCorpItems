import bpy, bmesh, sys, os, colorsys
from mathutils import Vector
src, out = sys.argv[sys.argv.index("--") + 1:][:2]
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
bpy.ops.import_scene.gltf(filepath=src)
o = [o for o in bpy.data.objects if o.type == 'MESH'][0]
bpy.context.view_layer.objects.active = o; o.select_set(True)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.separate(type='LOOSE'); bpy.ops.object.mode_set(mode='OBJECT')
parts = sorted([p for p in bpy.data.objects if p.type == 'MESH'], key=lambda p: -len(p.data.vertices))
for i, p in enumerate(parts):
    vs = [v.co for v in p.data.vertices]
    mn = Vector((min(v.x for v in vs), min(v.y for v in vs), min(v.z for v in vs))); mx = Vector((max(v.x for v in vs), max(v.y for v in vs), max(v.z for v in vs)))
    p.data.materials.clear()
    m = bpy.data.materials.new(f'm{i}'); m.use_nodes = True
    r, g, b = colorsys.hsv_to_rgb(i / len(parts), 0.8, 1)
    m.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (r, g, b, 1); p.data.materials.append(m)
    print(i, p.name, len(p.data.vertices), 'min', tuple(round(v, 3) for v in mn), 'max', tuple(round(v, 3) for v in mx), 'hue', round(i / len(parts), 2))
sc = bpy.context.scene; sc.render.engine = 'BLENDER_EEVEE'; sc.render.resolution_x = sc.render.resolution_y = 800
cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera = cam
L = bpy.data.objects.new('l', bpy.data.lights.new('l', 'SUN')); sc.collection.objects.link(L); L.rotation_euler = (0.9, 0, -0.6)
for name, loc in (('front', (0.25, -0.75, 0.15)), ('side', (0.8, -0.1, 0.13))):
    cam.location = loc; cam.rotation_euler = (Vector((0, 0, 0.12)) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    sc.render.filepath = os.path.join(out, f'shells_{name}.png'); bpy.ops.render.render(write_still=True)
