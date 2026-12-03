import bpy, sys, os
from mathutils import Vector
src, out = sys.argv[sys.argv.index("--") + 1:][:2]
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
bpy.ops.import_scene.gltf(filepath=src)
o = [o for o in bpy.data.objects if o.type == 'MESH'][0]; o.data.materials.clear()
sc = bpy.context.scene; sc.render.engine = 'BLENDER_EEVEE'; sc.render.resolution_x = sc.render.resolution_y = 1000
for i in range(0, 27):
    bpy.ops.mesh.primitive_cube_add(size=1, location=(0.2, 0, i * 0.01)); c = bpy.context.object
    c.scale = (0.001, 0.5, 0.0006 if i % 5 else 0.0015)
cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera = cam
cam.data.type = 'ORTHO'; cam.data.ortho_scale = 0.4
L = bpy.data.objects.new('l', bpy.data.lights.new('l', 'SUN')); sc.collection.objects.link(L); L.rotation_euler = (0.6, 0.3, 1.2)
cam.location = (1, 0, 0.13); cam.rotation_euler = (1.5708, 0, 1.5708)
sc.render.filepath = os.path.join(out, 'side_grid.png'); bpy.ops.render.render(write_still=True)
cam.location = (0, -1, 0.13); cam.rotation_euler = (1.5708, 0, 0)
for c in [x for x in bpy.data.objects if x.name.startswith('Cube')]: c.location.x = 0; c.location.y = -0.25; c.scale = (0.5, 0.001, c.scale.z)
sc.render.filepath = os.path.join(out, 'front_grid.png'); bpy.ops.render.render(write_still=True)
