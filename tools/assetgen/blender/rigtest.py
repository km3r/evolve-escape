"""Blender headless: a quick auto-rig + walk-cycle test on a static character GLB (Q-120 option (b), M6 B0).

blender --background --factory-startup --python rigtest.py -- in.glb out_prefix <frames> <px_per_m> [out.glb]

Fits a 13-bone biped to the mesh bounds (A-pose proportions from the brief: hips 45%, shoulders 72%, hands at 45% height),
skins with automatic (heat) weights, falling back to envelopes, keys a 24-frame walk, and renders <frames> evenly spaced
frames from the game camera (orthographic, 60 degrees down) as out_prefix_<n>.png. Optionally exports the rigged GLB.
A test of what the rig option would look like, not a production rig.
"""

import math
import sys

import bpy
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
src, prefix, nframes, ppm = argv[0], argv[1], int(argv[2]), float(argv[3])
out_glb = argv[4] if len(argv) > 4 else None

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
body = next(o for o in bpy.context.scene.objects if o.type == "MESH")
bpy.context.view_layer.objects.active = body
body.select_set(True)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
vs = [v.co for v in body.data.vertices]
W = max(v.x for v in vs) - min(v.x for v in vs)
H = max(v.z for v in vs)
D = max(v.y for v in vs) - min(v.y for v in vs)

arm_data = bpy.data.armatures.new("rig")
rig = bpy.data.objects.new("rig", arm_data)
bpy.context.scene.collection.objects.link(rig)
bpy.context.view_layer.objects.active = rig
bpy.ops.object.mode_set(mode="EDIT")
eb = arm_data.edit_bones


def bone(name, head, tail, parent=None):
    b = eb.new(name)
    b.head, b.tail = Vector(head), Vector(tail)
    if parent:
        b.parent = eb[parent]
    return b


hip, sh, neck = 0.45 * H, 0.72 * H, 0.78 * H
bone("hips", (0, 0, hip), (0, 0, hip + 0.1 * H))
bone("spine", (0, 0, hip + 0.1 * H), (0, 0, sh), "hips")
bone("head", (0, 0, neck), (0, 0, H), "spine")
for s, x in (("L", 1), ("R", -1)):
    lx = x * 0.13 * W
    bone(f"thigh.{s}", (lx, 0, hip), (lx, 0, 0.22 * H), "hips")
    bone(f"shin.{s}", (lx, 0, 0.22 * H), (lx, 0, 0.03 * H), f"thigh.{s}")
    ax = x * 0.24 * W
    bone(f"upperarm.{s}", (ax, 0, sh), (x * 0.36 * W, 0, 0.58 * H), "spine")
    bone(f"forearm.{s}", (x * 0.36 * W, 0, 0.58 * H), (x * 0.45 * W, 0, 0.42 * H), f"upperarm.{s}")
bpy.ops.object.mode_set(mode="OBJECT")

bpy.ops.object.select_all(action="DESELECT")
body.select_set(True)
rig.select_set(True)
bpy.context.view_layer.objects.active = rig
skin = "heat"
try:
    bpy.ops.object.parent_set(type="ARMATURE_AUTO")
    if not any(len(v.groups) for v in body.data.vertices):
        raise RuntimeError("heat weighting gave no weights")
except Exception as e:  # noqa: BLE001 - AI meshes are often not manifold; envelopes always work
    print("heat weights failed:", e)
    skin = "envelope"
    for m in list(body.modifiers):
        body.modifiers.remove(m)
    body.vertex_groups.clear()
    bpy.ops.object.parent_set(type="ARMATURE_ENVELOPE")

# A 24-frame walk: legs and arms swing opposite, a bob on the hips, a little spine twist.
scene = bpy.context.scene
scene.frame_start, scene.frame_end = 1, 24
bpy.context.view_layer.objects.active = rig
bpy.ops.object.mode_set(mode="POSE")
pb = rig.pose.bones
for pbn in pb:
    pbn.rotation_mode = "XYZ"
for f in range(1, 25):
    t = (f - 1) / 24 * 2 * math.pi
    s = math.sin(t)
    for side, sign in (("L", 1), ("R", -1)):
        pb[f"thigh.{side}"].rotation_euler = (math.radians(28) * s * sign, 0, 0)
        pb[f"shin.{side}"].rotation_euler = (math.radians(-25) * max(0.0, -s * sign), 0, 0)
        pb[f"upperarm.{side}"].rotation_euler = (math.radians(-24) * s * sign, 0, 0)
        pb[f"forearm.{side}"].rotation_euler = (math.radians(-15), 0, 0)
        for n in (f"thigh.{side}", f"shin.{side}", f"upperarm.{side}", f"forearm.{side}"):
            pb[n].keyframe_insert("rotation_euler", frame=f)
    pb["hips"].location = (0, 0.04 * H * abs(math.cos(t)), 0)
    pb["hips"].keyframe_insert("location", frame=f)
    pb["spine"].rotation_euler = (math.radians(6), 0, math.radians(5) * s)
    pb["spine"].keyframe_insert("rotation_euler", frame=f)
bpy.ops.object.mode_set(mode="OBJECT")

cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
scene.collection.objects.link(cam)
cam.data.type = "ORTHO"
pitch = math.radians(60)
cam.rotation_euler = (math.radians(90) - pitch, 0, 0)
d = 20
cam.location = (0, -d * math.cos(pitch), H / 2 + d * math.sin(pitch))
view = max(W, H) * 1.5
cam.data.ortho_scale = view
scene.camera = cam
scene.render.resolution_x = scene.render.resolution_y = int(view * ppm)
scene.render.engine = "BLENDER_WORKBENCH"
scene.display.shading.light = "STUDIO"
scene.display.shading.color_type = "TEXTURE"
world = bpy.data.worlds.new("w")
scene.world = world
world.color = (0.05, 0.06, 0.07)
scene.view_settings.view_transform = "Standard"
for i in range(nframes):
    scene.frame_set(1 + i * 24 // nframes)
    scene.render.filepath = f"{prefix}_{i}.png"
    bpy.ops.render.render(write_still=True)
if out_glb:
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.export_scene.gltf(filepath=out_glb, export_format="GLB", use_selection=True, export_animations=True)
print("rigtest", skin, prefix)
