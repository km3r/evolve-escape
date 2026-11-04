"""Blender headless: import a GLB, decimate to a triangle budget, export GLB.

blender --background --factory-startup --python decimate.py -- in.glb out.glb <triangles> <report.json> [shading] [relax]

shading: "flat" (faceted, the default) or "smooth" (smooth by angle, for the toon look). relax: Laplacian smoothing
iterations before the decimate (0 = none); it irons out the lumpy surface Pixal3D gives organic shapes.

Keeps the generated texture (UVs survive a collapse decimate). Turns Pixal3D's -Z-forward output to +Z-forward.
Origin goes to the feet (min Z, centred XY),
per docs/art/pipeline.md section 4. Palette-swatch UVs and sockets are later, manual cleanup stages.
"""

import json
import sys

import bpy

argv = sys.argv[sys.argv.index("--") + 1:]
src, dst, target, report = argv[0], argv[1], int(argv[2]), argv[3]
shading = argv[4] if len(argv) > 4 else "flat"
relax = int(argv[5]) if len(argv) > 5 else 0
if shading not in ("flat", "smooth"):
    raise SystemExit(f"shading must be flat or smooth, not {shading}")

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
if not meshes:
    raise SystemExit("no mesh in " + src)

bpy.ops.object.select_all(action="DESELECT")
for o in meshes:
    o.select_set(True)
bpy.context.view_layer.objects.active = meshes[0]
if len(meshes) > 1:
    bpy.ops.object.join()
obj = bpy.context.view_layer.objects.active
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)


def tris(o):
    return sum(len(p.vertices) - 2 for p in o.data.polygons)


before = tris(obj)
if relax > 0:
    sm = obj.modifiers.new("relax", "LAPLACIANSMOOTH")
    sm.iterations = relax
    sm.lambda_factor = 0.5
    sm.use_volume_preserve = True
    bpy.ops.object.modifier_apply(modifier=sm.name)
if before > target:
    mod = obj.modifiers.new("decimate", "DECIMATE")
    mod.decimate_type = "COLLAPSE"
    mod.ratio = max(0.0001, target / before)
    mod.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier=mod.name)
after = tris(obj)

# Pixal3D faces glTF -Z (verified 2026-11-04 by rendering both sides); turn it 180 degrees about up so every
# output is +Z-forward, as pipeline.md section 4 requires.
for v in obj.data.vertices:
    v.co.x, v.co.y = -v.co.x, -v.co.y

# Feet origin: bottom centre of the bounding box at the world origin.
xs = [v.co.x for v in obj.data.vertices]
ys = [v.co.y for v in obj.data.vertices]
zs = [v.co.z for v in obj.data.vertices]
cx, cy, mz = (min(xs) + max(xs)) / 2, (min(ys) + max(ys)) / 2, min(zs)
for v in obj.data.vertices:
    v.co.x -= cx
    v.co.y -= cy
    v.co.z -= mz
obj.location = (0, 0, 0)

if shading == "smooth":
    bpy.ops.object.shade_smooth_by_angle(angle=0.7)  # ~40 degrees: soft surfaces, crisp creases
else:
    bpy.ops.object.shade_flat()
bpy.ops.export_scene.gltf(filepath=dst, export_format="GLB", use_selection=True)
with open(report, "w") as f:
    json.dump({"triangles_before": before, "triangles_after": after, "shading": shading, "relax": relax,
               "height_m": round(max(zs) - mz, 4)}, f)
