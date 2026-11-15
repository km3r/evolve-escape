"""Blender headless: import a GLB, decimate to a triangle budget, export GLB.

blender --background --factory-startup --python decimate.py -- in.glb out.glb <triangles> <report.json> [shading] [relax] [post_relax] [normal_smooth]

shading: "flat" (faceted, the default), "smooth" (smooth by angle, keeps creases: hard-surface) or "soft" (everything
smooth: organic shapes; M6 B0 user note "too jagged and rough"). relax: Laplacian smoothing iterations before the
decimate (0 = none); it irons out the lumpy surface Pixal3D gives organic shapes. post_relax: a gentle smoothing after
the decimate, for the saw-tooth edges a collapse decimate leaves on rounded forms. normal_smooth: shade with normals
taken from a copy smoothed this many times (custom normals), so the toon ramp's hard light/shadow step follows the big
forms instead of every lump of the AI surface (M6 B0 r5: the "glitchy" blotches on the Baseline's suit).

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
post_relax = int(argv[6]) if len(argv) > 6 else 0
normal_smooth = int(argv[7]) if len(argv) > 7 else 0
if shading not in ("flat", "smooth", "soft"):
    raise SystemExit(f"shading must be flat, smooth or soft, not {shading}")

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

# glTF import splits vertices along UV seams, so the surface is many loose UV islands. Collapse decimation then shrinks
# each island on its own and tears the surface into spikes (M6 B0: the 300-tri Crawler). Weld them first; UVs are
# per-loop, so the texture mapping survives the weld.
welded_from = len(obj.data.vertices)
bpy.ops.object.mode_set(mode="EDIT")
bpy.ops.mesh.select_all(action="SELECT")
bpy.ops.mesh.remove_doubles(threshold=0.0005)
bpy.ops.object.mode_set(mode="OBJECT")
welded_to = len(obj.data.vertices)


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
if post_relax > 0:
    sm = obj.modifiers.new("post_relax", "LAPLACIANSMOOTH")
    sm.iterations = post_relax
    sm.lambda_factor = 0.3
    sm.use_volume_preserve = True
    bpy.ops.object.modifier_apply(modifier=sm.name)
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

# Pixal3D writes a linear-light albedo into a texture tagged sRGB, so everything comes out about gamma 2.2 too dark
# (M6 B0: concept mean 0.50, texture mean 0.25 = 0.5^2.2; the light grey Baseline jumpsuit looked near-black).
# Re-encode the base colour with the sRGB curve. Only the base colour: metal/roughness maps are non-colour data.
srgb_fixed = []
for mat in obj.data.materials:
    if not (mat and mat.use_nodes):
        continue
    for n in mat.node_tree.nodes:
        if n.type == "TEX_IMAGE" and n.image and n.image.colorspace_settings.name == "sRGB" and n.image.name not in srgb_fixed:
            import numpy as np
            im = n.image
            a = np.array(im.pixels[:], dtype=np.float32).reshape(-1, 4)
            c = np.clip(a[:, :3], 0.0, 1.0)
            a[:, :3] = np.where(c <= 0.0031308, 12.92 * c, 1.055 * np.power(c, 1 / 2.4) - 0.055)
            im.pixels[:] = a.reshape(-1)
            im.pack()
            srgb_fixed.append(im.name)

if shading == "soft":
    bpy.ops.object.shade_smooth()
elif shading == "smooth":
    bpy.ops.object.shade_smooth_by_angle(angle=0.7)  # ~40 degrees: soft surfaces, crisp creases
else:
    bpy.ops.object.shade_flat()
if normal_smooth > 0:
    blur = obj.copy()
    blur.data = obj.data.copy()
    bpy.context.scene.collection.objects.link(blur)
    sm = blur.modifiers.new("blur", "LAPLACIANSMOOTH")
    sm.iterations = normal_smooth
    sm.lambda_factor = 0.8
    sm.use_volume_preserve = True
    bpy.ops.object.select_all(action="DESELECT")
    bpy.context.view_layer.objects.active = blur
    blur.select_set(True)
    bpy.ops.object.modifier_apply(modifier=sm.name)
    bpy.ops.object.shade_smooth()
    dt = obj.modifiers.new("normals", "DATA_TRANSFER")
    dt.object = blur
    dt.use_loop_data = True
    dt.data_types_loops = {"CUSTOM_NORMAL"}
    dt.loop_mapping = "POLYINTERP_NEAREST"
    bpy.ops.object.select_all(action="DESELECT")
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    bpy.ops.object.modifier_apply(modifier=dt.name)
    bpy.data.objects.remove(blur, do_unlink=True)
    obj.select_set(True)
bpy.ops.export_scene.gltf(filepath=dst, export_format="GLB", use_selection=True)
with open(report, "w") as f:
    json.dump({"welded_vertices": [welded_from, welded_to], "srgb_fixed": srgb_fixed, "triangles_before": before, "triangles_after": after, "shading": shading, "relax": relax, "post_relax": post_relax, "normal_smooth": normal_smooth,
               "height_m": round(max(zs) - mz, 4)}, f)
