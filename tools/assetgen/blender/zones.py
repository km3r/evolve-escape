"""Blender headless: flat colour zones cut into a mesh with planes (N1 Issue 18, user on Triage: "Still jagged").

blender --background --factory-startup --python zones.py -- in.glb out.glb <palette.json> <zones.json> <report.json>

The generated texture's colour borders are ragged, and snapping it to the palette keeps them ragged. Here the texture is
dropped: planes cut the mesh where one colour ends and the next begins, and every face takes one pal_master swatch, so
each border is a straight, clean edge at any size.

zones.json (a brief's "zones"). Coordinates are GLB axes (x = the model's left, y up, z forward) as fractions of the
model's height, feet at the origin:
  "cuts"    in order, starting with one zone called "body":
            {"in": zone, "at": [x,y,z], "normal": [x,y,z], "above": zone, "below": zone, "mirror": bool}
            The faces of `in` are cut by the plane; the side the normal points to becomes `above`, the rest `below`.
            Leave one out and that side keeps the name `in`. "mirror" cuts the other half (x < 0) with the mirrored plane.
  "colours" zone -> swatch id
  "smooth"  optional zone -> passes: irons lumps out of a zone (generated hands and folds), its borders fixed
  "scale"   optional [{"above": y, "by": s}]: everything over height y is scaled about (0, y, 0), e.g. a smaller head
  "parts"   extra clean shapes, each rigid on one bone (rig.py binds them):
            {"shape": "sphere"|"cylinder"|"box", "radius", "length" (cylinder), "size": [x,y,z] (box), "squash",
            "segments", "at": [x,y,z], "tilt": degrees about z, "bone", "colour", "mirror": bool (a ".L" bone's copy
            rides on its ".R" twin)}. "at" with z null: put it on the front surface at that x, y.
"""

import json
import math
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

src, dst, pal_path, spec_path, report = sys.argv[sys.argv.index("--") + 1:][:5]
pal = json.load(open(pal_path, encoding="utf-8"))
spec = json.load(open(spec_path, encoding="utf-8"))
swatches, cols, sw_px = pal["swatches"], pal["columns"], pal["swatch_px"]
index = {s["id"]: i for i, s in enumerate(swatches)}
rows = -(-len(swatches) // cols)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
obj = next(o for o in bpy.context.scene.objects if o.type == "MESH")
bpy.ops.object.select_all(action="DESELECT")
bpy.context.view_layer.objects.active = obj
obj.select_set(True)
bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
for o in [o for o in bpy.context.scene.objects if o is not obj]:
    bpy.data.objects.remove(o, do_unlink=True)
H = max(v.co.z for v in obj.data.vertices)


def point(p):  # GLB axes, fractions of the height -> Blender metres
    return Vector((p[0], -p[2], p[1])) * H


def direction(p):
    return Vector((p[0], -p[2], p[1])).normalized()


bm = bmesh.new()
bm.from_mesh(obj.data)
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4 * H)  # the texture seams split vertices; one skin again
for rule in spec.get("scale", []):
    base = rule["above"] * H
    for v in bm.verts:
        if v.co.z > base:
            v.co = Vector((v.co.x * rule["by"], v.co.y * rule["by"], base + (v.co.z - base) * rule["by"]))
names = ["body"]
zone = bm.faces.layers.int.new("zone")


def zone_id(name):
    if name not in names:
        names.append(name)
    return names.index(name)


for cut in spec["cuts"]:
    here = zone_id(cut["in"])
    above, below = zone_id(cut.get("above", cut["in"])), zone_id(cut.get("below", cut["in"]))
    sides = [1, -1] if cut.get("mirror") else [0]
    done = []
    for side in sides:
        at, no = list(cut["at"]), list(cut["normal"])
        if side < 0:
            at[0], no[0] = -at[0], -no[0]
        co, n = point(at), direction(no)
        faces = [f for f in bm.faces if f[zone] == here and (not side or f.calc_center_median().x * side > 0)]
        geom = list({v for f in faces for v in f.verts} | {e for f in faces for e in f.edges}) + faces
        bmesh.ops.bisect_plane(bm, geom=geom, plane_co=co, plane_no=n, dist=2e-3 * H)
        done += [(f, above if (f.calc_center_median() - co).dot(n) > 0 else below) for f in bm.faces
                 if f[zone] == here and (not side or f.calc_center_median().x * side > 0)]
    for f, z in done:
        f[zone] = z
for name, passes in spec.get("smooth", {}).items():  # borders stay put, so the cuts stay straight
    z = names.index(name)
    inside = [v for v in bm.verts if v.link_faces and all(f[zone] == z for f in v.link_faces)]
    for _ in range(passes):
        bmesh.ops.smooth_vert(bm, verts=inside, factor=0.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
bmesh.ops.triangulate(bm, faces=bm.faces)
bmesh.ops.dissolve_degenerate(bm, edges=bm.edges, dist=1e-4 * H)
bmesh.ops.triangulate(bm, faces=bm.faces)

image = bpy.data.images.new("pal_master", cols * sw_px, rows * sw_px, alpha=False)
pixels = [1.0] * (cols * sw_px * rows * sw_px * 4)
for i, s in enumerate(swatches):
    rgb = [int(s["hex"][k:k + 2], 16) / 255 for k in (1, 3, 5)]
    r, c = divmod(i, cols)
    for y in range((rows - r - 1) * sw_px, (rows - r) * sw_px):
        for x in range(c * sw_px, (c + 1) * sw_px):
            pixels[(y * cols * sw_px + x) * 4:(y * cols * sw_px + x) * 4 + 3] = rgb
image.pixels[:] = pixels
image.pack()
mat = bpy.data.materials.new("pal_master")
mat.use_nodes = True
bsdf = mat.node_tree.nodes["Principled BSDF"]
tex = mat.node_tree.nodes.new("ShaderNodeTexImage")
tex.image, tex.interpolation = image, "Closest"
mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
bsdf.inputs["Roughness"].default_value, bsdf.inputs["Metallic"].default_value = 1.0, 0.0


def cell(swatch):
    r, c = divmod(index[swatch], cols)
    return Vector(((c + 0.5) / cols, (rows - r - 0.5) / rows))


def paint(mesh_bm, colour_of):
    while len(mesh_bm.loops.layers.uv):  # a voxel rebuild leaves two; each removal invalidates the other handles
        mesh_bm.loops.layers.uv.remove(mesh_bm.loops.layers.uv[0])
    uv = mesh_bm.loops.layers.uv.new("UVMap")
    for f in mesh_bm.faces:
        f.smooth, f.material_index = True, 0
        for lp in f.loops:
            lp[uv].uv = colour_of(f)


tree = BVHTree.FromBMesh(bm)
counts = {n: sum(1 for f in bm.faces if f[zone] == i) for i, n in enumerate(names)}
missing = [n for n in names if counts[n] and n not in spec["colours"]]
if missing:
    raise SystemExit(f"zones without a colour: {missing}")
cells = [cell(spec["colours"][n]) if n in spec["colours"] else None for n in names]
paint(bm, lambda f: cells[f[zone]])
bm.faces.layers.int.remove(zone)
body = bpy.data.objects.new("body", bpy.data.meshes.new("body"))
bm.to_mesh(body.data)
bm.free()
body.data.materials.append(mat)
bpy.data.objects.remove(obj, do_unlink=True)
bpy.context.scene.collection.objects.link(body)

for i, part in enumerate(spec.get("parts", [])):
    for side in ([1, -1] if part.get("mirror") else [1]):
        x, y, z = part["at"]
        x *= side
        if z is None:
            hit = tree.ray_cast(point([x, y, 2]), Vector((0, 1, 0)))[0]
            at = hit if hit else point([x, y, 0])
        else:
            at = point([x, y, z])
        pm = bmesh.new()
        seg, r = int(part.get("segments", 12)), part.get("radius", 0) * H
        if part["shape"] == "sphere":
            bmesh.ops.create_uvsphere(pm, u_segments=seg, v_segments=max(4, seg // 2 + 1), radius=r)
        elif part["shape"] == "box":
            bmesh.ops.create_cube(pm, size=1)
            w, h, d = (v * H for v in part["size"])
            pm.transform(Matrix.Diagonal((w, d, h, 1)))
            bmesh.ops.bevel(pm, geom=list(pm.edges), offset=min(w, h, d) * 0.3, segments=2, affect="EDGES", profile=0.5)
        else:
            bmesh.ops.create_cone(pm, cap_ends=True, segments=seg, radius1=r, radius2=r, depth=part["length"] * H)
            rim = [e for e in pm.edges if any(len(f.verts) > 4 for f in e.link_faces)]
            bmesh.ops.bevel(pm, geom=rim, offset=r * 0.25, segments=1, affect="EDGES", profile=0.5)
        bmesh.ops.triangulate(pm, faces=pm.faces)
        turn = Matrix.Rotation(math.radians(part.get("tilt", 0) * side), 4, "Y")
        size = part.get("squash", [1, 1, 1])
        pm.transform(Matrix.Translation(at) @ turn @ Matrix.Diagonal((size[0], size[2], size[1], 1)))
        colour = cell(part["colour"])
        paint(pm, lambda f: colour)
        bone = part["bone"][:-1] + "R" if side < 0 and part["bone"].endswith(".L") else part["bone"]
        name = f"rigid_{bone}_{i}{'R' if side < 0 else ''}"
        o = bpy.data.objects.new(name, bpy.data.meshes.new(name))
        pm.to_mesh(o.data)
        pm.free()
        o.data.materials.append(mat)
        bpy.context.scene.collection.objects.link(o)

bpy.ops.object.select_all(action="SELECT")
bpy.ops.export_scene.gltf(filepath=dst, export_format="GLB", use_selection=True)
total = sum(len(o.data.polygons) for o in bpy.context.scene.objects if o.type == "MESH")
with open(report, "w", encoding="utf-8") as f:
    json.dump({"zones": counts, "triangles": total, "colours": sorted(set(spec["colours"].values()) | {p["colour"] for p in spec.get("parts", [])})}, f, indent=1)
print("ZONES", json.dumps(counts), total)
