"""Blender headless: recolour regions of a flat-palette GLB (palette.py mode "flat") by height band.

blender --background --factory-startup --python recolor.py -- in.glb out.glb <palette.json> <rule> [<rule> ...]

rule = "<y_min>-<y_max>:<from ids, comma-separated or *>:<to id>", heights as fractions of the model height,
e.g. "0.72-1:grey-dark,ink,charcoal:skin-light" turns a dark hair cap into a bald head. A review tool for
"same mesh, different colours" options; a brief's "recolor" list feeds it in the pipeline.
"""

import json
import sys

import bpy

argv = sys.argv[sys.argv.index("--") + 1:]
src, dst, pal_path, rules = argv[0], argv[1], argv[2], argv[3:]
pal = json.load(open(pal_path))
sw, cols = pal["swatches"], pal["columns"]
rows = -(-len(sw) // cols)
ids = [s["id"] for s in sw]


def cell(u, v):
    c = int(u * cols)
    r = rows - 1 - int(v * rows)
    return r * cols + c


def centre(i):
    r, c = divmod(i, cols)
    return ((c + 0.5) / cols, (rows - r - 0.5) / rows)


bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
obj = next(o for o in bpy.context.scene.objects if o.type == "MESH")
me = obj.data
uv = me.uv_layers.active.data
zs = [v.co.z for v in me.vertices]
z0, H = min(zs), max(zs) - min(zs)
changed = {}
for rule in rules:
    band, frm, to = rule.split(":")
    lo, hi = (float(x) for x in band.split("-"))
    frm = None if frm == "*" else set(frm.split(","))
    t = ids.index(to)
    tu, tv = centre(t)
    for p in me.polygons:
        h = (p.center.z - z0) / H
        if not lo <= h <= hi:
            continue
        cur = ids[cell(*uv[p.loop_indices[0]].uv)]
        if frm is None or cur in frm:
            for li in p.loop_indices:
                uv[li].uv = (tu, tv)
            changed[rule] = changed.get(rule, 0) + 1
bpy.ops.object.select_all(action="SELECT")
bpy.ops.export_scene.gltf(filepath=dst, export_format="GLB", use_selection=True)
print("RECOLOR", json.dumps(changed))
