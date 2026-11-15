"""Blender headless: print each GLB's size in metres (glTF axes: x width, y height, z depth) and triangle count.

blender --background --factory-startup --python bounds.py -- a.glb [b.glb ...]
"""

import json
import sys

import bpy

for f in sys.argv[sys.argv.index("--") + 1:]:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=f)
    pts = [o.matrix_world @ v.co for o in bpy.context.scene.objects if o.type == "MESH" for v in o.data.vertices]
    tris = sum(len(p.vertices) - 2 for o in bpy.context.scene.objects if o.type == "MESH" for p in o.data.polygons)
    size = [max(p[i] for p in pts) - min(p[i] for p in pts) for i in range(3)]  # Blender x, y, z
    print("BOUNDS", json.dumps({"file": f.replace("\\", "/").split("/")[-1], "width": round(size[0], 3),
                                "height": round(size[2], 3), "depth": round(size[1], 3), "tris": tris}))
