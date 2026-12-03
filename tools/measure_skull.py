import bpy, sys
from mathutils import Vector
src = sys.argv[sys.argv.index("--") + 1]
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
bpy.ops.import_scene.gltf(filepath=src)
o = [o for o in bpy.data.objects if o.type == 'MESH'][0]
M = o.matrix_world
V = [M @ v.co for v in o.data.vertices]
# front midline column: z histogram, to find the gap between the teeth
front = sorted(v.z for v in V if abs(v.x) < 0.012 and v.y < -0.13)
gaps = sorted(((front[i+1]-front[i]), front[i], front[i+1]) for i in range(len(front)-1))[-6:]
print('front midline z range', round(front[0],3), round(front[-1],3), 'largest gaps', [(round(g,4), round(a,3), round(b,3)) for g,a,b in gaps])
# the most forward point at each height: profile
for z in [i*0.01 for i in range(0, 26)]:
    row = [v for v in V if abs(v.z - z) < 0.004 and abs(v.x) < 0.02]
    if row: print('z %.2f  front y %.3f  back y %.3f' % (z, min(v.y for v in row), max(v.y for v in row)), ' width %.3f' % (max(v.x for v in V if abs(v.z-z)<0.004) - min(v.x for v in V if abs(v.z-z)<0.004)))
