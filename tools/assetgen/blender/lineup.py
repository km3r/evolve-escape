"""Blender headless: render GLBs side by side from the game camera's angle (orthographic, 60 degrees down, facing +Z).

blender --background --factory-startup --python lineup.py -- [--yaw=<deg>] out.png <mode> <px_per_m> a.glb[@scale[@yaw]] [b.glb[@scale[@yaw]] ...]

mode "colour": workbench render with the model's texture colours (flat lighting) on the floor grey.
mode "silhouette": black fill on white (the 48 px silhouette lineup, docs/art/m6-art-plan.md section 2).
px_per_m sets the scale: 48 px / 1.72 m = ~28 is the game's max zoom at 800p; 76 / 1.72 = ~44 is the closest zoom.
Models keep their true size, so a lineup also checks the size classes.
"""

import math
import sys

import bpy

argv = sys.argv[sys.argv.index("--") + 1:]
yaw = 0.0
if argv and argv[0].startswith("--yaw="):  # optional: turn every model (degrees), e.g. 180 for a back view
    yaw = float(argv.pop(0).split("=", 1)[1])
out, mode, ppm, files = argv[0], argv[1], float(argv[2]), argv[3:]

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
x = 0.0
widths, heights = [], []
for f in files:
    scale, turn = 1.0, 0.0
    if "@" in f:  # "model.glb@2.4": the presentation scale, so a lineup shows game sizes; "@2.4@-40" adds its yawDegrees
        f, *opts = f.split("@")
        scale = float(opts[0])
        turn = float(opts[1]) if len(opts) > 1 else 0.0
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=f)
    for o in [o for o in bpy.data.objects if o not in before and o.parent is None]:
        o.scale = [c * scale for c in o.scale]
    for o in [o for o in bpy.data.objects if o not in before and o.parent is None]:
        o.rotation_mode = "XYZ"
        o.rotation_euler.z += math.radians(yaw + turn)
    bpy.context.view_layer.update()
    objs = [o for o in bpy.data.objects if o not in before and o.type == "MESH"]
    xs = [(o.matrix_world @ v.co).x for o in objs for v in o.data.vertices]
    zs = [(o.matrix_world @ v.co).z for o in objs for v in o.data.vertices]
    w = max(xs) - min(xs)
    for o in [o for o in bpy.data.objects if o not in before and o.parent is None]:
        o.location.x += x - min(xs)
    widths.append(w)
    heights.append(max(zs) - min(zs))
    x += w + 0.4
total_w = x - 0.4
tall = max(heights)

# Camera: Blender -Y is the model front (glTF +Z), so the camera sits on -Y looking down 60 degrees.
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
scene.collection.objects.link(cam)
cam.data.type = "ORTHO"
pitch = math.radians(60)
cam.rotation_euler = (math.radians(90) - pitch, 0, 0)
cx, cz = total_w / 2, tall / 2
d = 20
cam.location = (cx, -d * math.cos(pitch), cz + d * math.sin(pitch))
screen_h = tall * math.cos(pitch) + 1.2 * math.sin(pitch) + 0.4
cam.data.ortho_scale = max(total_w + 0.4, screen_h * (total_w + 0.4) / max(screen_h, 0.01))
scene.camera = cam
res_x = max(16, int((total_w + 0.4) * ppm))
res_y = max(16, int(screen_h * ppm))
cam.data.ortho_scale = max(total_w + 0.4, screen_h) if res_x >= res_y else max(total_w + 0.4, screen_h)
cam.data.sensor_fit = "HORIZONTAL" if res_x >= res_y else "VERTICAL"
cam.data.ortho_scale = (total_w + 0.4) if res_x >= res_y else screen_h
scene.render.resolution_x, scene.render.resolution_y = res_x, res_y
scene.render.resolution_percentage = 100
scene.render.filepath = out
scene.render.engine = "BLENDER_WORKBENCH"
sh = scene.display.shading
sh.light = "FLAT" if mode == "silhouette" else "STUDIO"
sh.color_type = "SINGLE" if mode == "silhouette" else "TEXTURE"
sh.single_color = (0, 0, 0)
scene.render.film_transparent = False
world = bpy.data.worlds.new("w")
scene.world = world
world.color = (1, 1, 1) if mode == "silhouette" else (0.05, 0.06, 0.07)
sh.background_type = "WORLD" if hasattr(sh, "background_type") else None
scene.view_settings.view_transform = "Standard"
bpy.ops.render.render(write_still=True)
print("lineup", out, res_x, res_y)
