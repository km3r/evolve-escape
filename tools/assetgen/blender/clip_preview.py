"""Blender headless: render frames of one clip of a rigged GLB from the game camera (60 degrees down, orthographic).

blender --background --factory-startup --python clip_preview.py -- in.glb <clip> <frames> <px_per_m> out_prefix [yaw_deg]

Writes out_prefix_<n>.png. yaw_deg turns the model (0 = facing the camera's side, 90 = profile).
"""

import math
import sys

import bpy

argv = sys.argv[sys.argv.index("--") + 1:]
src, clip, n, ppm, prefix = argv[0], argv[1], int(argv[2]), float(argv[3]), argv[4]
yaw = float(argv[5]) if len(argv) > 5 else 0.0

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
scene = bpy.context.scene
rig = next(o for o in scene.objects if o.type == "ARMATURE")
act = next(a for a in bpy.data.actions if a.name == clip or a.name.startswith(clip + "_") or a.name.endswith("|" + clip))
rig.animation_data_create()
rig.animation_data.action = act
for t in list(rig.animation_data.nla_tracks):
    rig.animation_data.nla_tracks.remove(t)
top = rig.parent or rig
top.rotation_mode = "XYZ"  # glTF imports use quaternions; euler edits are ignored otherwise
top.rotation_euler.z += math.radians(yaw)
start, end = act.frame_range
scene.frame_set(int(start))
deps = bpy.context.evaluated_depsgraph_get()
zs = [(o.matrix_world @ v.co).z for o in scene.objects if o.type == "MESH" for v in o.evaluated_get(deps).data.vertices]
H = max(zs) - min(zs)

cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
scene.collection.objects.link(cam)
cam.data.type = "ORTHO"
pitch = math.radians(60)
cam.rotation_euler = (math.radians(90) - pitch, 0, 0)
cam.location = (0, -20 * math.cos(pitch), H / 2 + 20 * math.sin(pitch))
cam.data.ortho_scale = H * 1.6
scene.camera = cam
scene.render.resolution_x = scene.render.resolution_y = int(H * 1.6 * ppm)
scene.render.engine = "BLENDER_WORKBENCH"
scene.display.shading.light = "STUDIO"
scene.display.shading.color_type = "TEXTURE"
scene.world = bpy.data.worlds.new("w")
scene.world.color = (0.05, 0.06, 0.07)
scene.view_settings.view_transform = "Standard"
for i in range(n):
    scene.frame_set(int(start + (end - start) * i / max(1, n - (0 if clip in ("down", "revive", "dash", "hit") else 0))))
    scene.render.filepath = f"{prefix}_{i}.png"
    bpy.ops.render.render(write_still=True)
print("CLIP", act.name, start, end)
