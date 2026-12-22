"""Blender headless: build implant kit pieces from a few primitive shapes (M6 B1b, user: "drastically simplify them so
it is less noisy"). AI meshes of small hard-surface pieces are thin shells that shatter when decimated; a piece made of
2-3 smooth primitives in flat palette colours reads cleanly at 48 px. The AI concept stays the design reference.

blender --background --factory-startup --python kit.py -- <spec.json> <out_dir> <palette.json>

spec.json: {"<piece name>": {"parts": [{"shape": ..., "colour": swatch id, ...}, ...]}, ...}
shapes (sizes in metres; the client resizes the piece to the character, so only proportions matter):
  dome     radius, squash (height / radius), cut (0 = hemisphere), at [x, y, z]
  box      size [x, y, z], bevel, bevel_segments (default 3; 1 = one flat chamfer), at
  ring     radius, thickness, height, at, squash (height of a dome band, if "dome_band": true)
  capsule  radius, length, axis "x"|"y"|"z", at
  cylinder radius, length, axis, bevel, at
  cone     radius, radius2, length, axis, at  (axis "x": radius at the +x end, radius2 at the -x end = the muzzle)
  ring/cylinder/cone take "axis"; every shape takes "rotate" [x, y, z] degrees
  shell    radius, thickness, az [from, to] degrees (around z, 0 = +x), polar [from, to] degrees (from the top): a thick
           slice of a dome, e.g. an iris petal (M6 B3 Lockdown Core)
  lathe    profile [[r, z], ...] turned around z: a dish, a bottle, a tapered column. A profile that starts and ends at
           r 0 is a solid; "closed": true joins its last point to its first instead (a hoop, open in the middle).
           segments (default 16), axis, at
  plate    points [[x, y], ...] (an outline seen from above, either way round, may be concave), thickness, at, and
           bevel or edge (the width of a blade-like slope to one sharp rim, cheaper): wings, fins, saw blades. Or "teeth": {"count", "root", "tip", "rise" (0-1, where the tip sits)} for a blade
  "pivot" [x, y, z]: "rotate" turns the part about this point of its own frame instead of its origin (a petal's hinge);
  "offset" [x, y, z]: moves the part within its own frame before "rotate" (a lamp on a petal turns with the petal);
  "spin" degrees: a last turn about the z axis through the origin, before "at" (place copies around a centre)
  "flat_faces": true keeps large faces evenly lit instead of blending them into their bevels; a piece's "defaults"
  apply to all its parts
  dome/ring/capsule/cylinder/cone/shell take "segments": fewer sides = flat faceted walls (M6 B3, user: "flatten some of the walls so
  the curve doesn't use the whole budget"); default scales with the size
Groups (M6 B3 Lockdown Core): parts with "group": "<name>" are joined per group into separate named objects (the rest
into "body"), so the client can move them; the piece's "groups": {"<name>": {"origin": [x, y, z], "spin": deg}} puts
that object's origin at the hinge and turns its local +x to face `spin` degrees (local +y is then the hinge axis).
Output: <out_dir>/<prefix>_<name>.glb (prefix: the spec's "_prefix", default "imp"), origin at the bottom centre.
"""

import json
import math
import os
import sys

import bpy

argv = sys.argv[sys.argv.index("--") + 1:]
spec, out_dir, pal_path = json.load(open(argv[0])), argv[1], argv[2]
pal = {s["id"]: s for s in json.load(open(pal_path))["swatches"]}


def srgb_lin(c):
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def material(sid):
    name = f"pal_{sid}"
    if name in bpy.data.materials:
        return bpy.data.materials[name]
    h = pal[sid]["hex"].lstrip("#")
    rgb = [srgb_lin(int(h[i:i + 2], 16) / 255) for i in (0, 2, 4)]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*rgb, 1)
    b.inputs["Roughness"].default_value = 1.0
    if pal[sid].get("emissive"):
        b.inputs["Emission Color"].default_value = (*rgb, 1)
        b.inputs["Emission Strength"].default_value = 1.0
    return m


def finish(obj, part):
    obj.data.materials.append(material(part["colour"]))
    for p in obj.data.polygons:
        p.use_smooth = True
    if part.get("flat_faces"):  # big faces keep their own normal, only the bevels bend: no smeared shading, no split
        bpy.ops.object.select_all(action="DESELECT")  # vertices (the outline hull would open at every corner)
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        m = obj.modifiers.new("normals", "WEIGHTED_NORMAL")
        m.weight = 100
        bpy.ops.object.modifier_apply(modifier=m.name)
    return obj


def build(part):
    shape, at = part["shape"], part.get("at", [0, 0, 0])
    if shape == "dome":
        r = part["radius"]
        seg = part.get("segments") or max(10, min(24, round(24 * r / 0.12)))  # small domes (lens nodes) need fewer
        bpy.ops.mesh.primitive_uv_sphere_add(segments=seg, ring_count=max(4, seg // 2), radius=r, location=(0, 0, 0))
        o = bpy.context.object
        cut = part.get("cut", 0.0) * r  # keep everything above z = -cut
        for v in o.data.vertices:
            v.co.z = max(v.co.z, -cut)
        o.scale.z = part.get("squash", 1.0)
    elif shape == "box":
        bpy.ops.mesh.primitive_cube_add(size=1, location=(0, 0, 0))
        o = bpy.context.object
        o.scale = part["size"]
        bpy.ops.object.transform_apply(scale=True)
        if part.get("bevel"):
            m = o.modifiers.new("bevel", "BEVEL")
            m.width = part["bevel"]
            m.segments = part.get("bevel_segments", 3)  # 1 = a single flat chamfer (cheap; M6 B4 kit pieces)
            bpy.ops.object.modifier_apply(modifier=m.name)
    elif shape == "ring":
        bpy.ops.mesh.primitive_cylinder_add(vertices=part.get("segments", 20), radius=part["radius"], depth=part["height"], location=(0, 0, 0))
        o = bpy.context.object
        m = o.modifiers.new("shell", "SOLIDIFY")
        m.thickness = part["thickness"]
        bpy.ops.object.modifier_apply(modifier=m.name)
    elif shape == "capsule":
        r, length = part["radius"], part["length"]
        seg = part.get("segments") or max(10, min(20, round(20 * r / 0.07)))
        bpy.ops.mesh.primitive_uv_sphere_add(segments=seg, ring_count=max(6, seg // 2), radius=r, location=(0, 0, 0))
        o = bpy.context.object
        for v in o.data.vertices:
            v.co.z += math.copysign(length / 2, v.co.z)
        ax = part.get("axis", "z")
        if ax == "x":
            o.rotation_euler = (0, math.radians(90), 0)
        elif ax == "y":
            o.rotation_euler = (math.radians(90), 0, 0)
    elif shape in ("cylinder", "cone"):
        r = part["radius"]
        seg = part.get("segments") or max(8, min(20, round(20 * r / 0.07)))
        if shape == "cylinder":
            bpy.ops.mesh.primitive_cylinder_add(vertices=seg, radius=r, depth=part["length"], location=(0, 0, 0))
        else:  # cone: radius at the -axis end, radius2 at the +axis end
            bpy.ops.mesh.primitive_cone_add(vertices=seg, radius1=r, radius2=part.get("radius2", 0.0), depth=part["length"], location=(0, 0, 0))
        o = bpy.context.object
        if part.get("bevel"):
            m = o.modifiers.new("bevel", "BEVEL")
            m.width = part["bevel"]
            m.segments = 2
            bpy.ops.object.modifier_apply(modifier=m.name)
    elif shape == "shell":
        import bmesh
        r, t = part["radius"], part["thickness"]
        a0, a1 = [math.radians(v) for v in part.get("az", [0, 90])]
        p0, p1 = [math.radians(v) for v in part.get("polar", [0, 90])]
        nu = part.get("segments") or 12
        nv = max(3, round(nu * (p1 - p0) / max(1e-3, a1 - a0)))
        bm = bmesh.new()

        def pt(i, j, rad):
            a, p = a0 + (a1 - a0) * i / nu, p0 + (p1 - p0) * j / nv
            return (rad * math.sin(p) * math.cos(a), rad * math.sin(p) * math.sin(a), rad * math.cos(p))
        outer = [[bm.verts.new(pt(i, j, r)) for j in range(nv + 1)] for i in range(nu + 1)]
        inner = [[bm.verts.new(pt(i, j, r - t)) for j in range(nv + 1)] for i in range(nu + 1)]
        for i in range(nu):
            for j in range(nv):
                bm.faces.new((outer[i][j], outer[i + 1][j], outer[i + 1][j + 1], outer[i][j + 1]))
                bm.faces.new((inner[i][j + 1], inner[i + 1][j + 1], inner[i + 1][j], inner[i][j]))
        for i in range(nu):  # top and bottom edges
            bm.faces.new((outer[i][0], inner[i][0], inner[i + 1][0], outer[i + 1][0]))
            bm.faces.new((outer[i + 1][nv], inner[i + 1][nv], inner[i][nv], outer[i][nv]))
        for j in range(nv):  # side edges
            bm.faces.new((outer[0][j + 1], inner[0][j + 1], inner[0][j], outer[0][j]))
            bm.faces.new((outer[nu][j], inner[nu][j], inner[nu][j + 1], outer[nu][j + 1]))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        me = bpy.data.meshes.new("shell")
        bm.to_mesh(me)
        bm.free()
        o = bpy.data.objects.new("shell", me)
        bpy.context.scene.collection.objects.link(o)
        bpy.ops.object.select_all(action="DESELECT")
        o.select_set(True)
        bpy.context.view_layer.objects.active = o
    elif shape in ("lathe", "plate"):
        import bmesh
        bm = bmesh.new()
        if shape == "lathe":
            n, prof = part.get("segments") or 16, part["profile"]
            turn = [(math.cos(2 * math.pi * i / n), math.sin(2 * math.pi * i / n)) for i in range(n)]
            rows = [[bm.verts.new((0, 0, z))] * n if r == 0 else [bm.verts.new((r * c, r * s, z)) for c, s in turn] for r, z in prof]
            for a, b in zip(rows, rows[1:] + rows[:1] if part.get("closed") else rows[1:]):
                for i in range(n):
                    face = list(dict.fromkeys((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i])))
                    if len(face) > 2:
                        bm.faces.new(face)
        else:
            pts, t = part.get("points"), part["thickness"] / 2
            if part.get("teeth"):
                k = part["teeth"]
                polar = [p for i in range(k["count"]) for p in ((k["root"], i), (k["tip"], i + k.get("rise", 0.7)))]
                pts = [(r * math.cos(2 * math.pi * i / k["count"]), r * math.sin(2 * math.pi * i / k["count"])) for r, i in polar]
            edge, count = part.get("edge", 0.0), len(pts)
            rows = [[(x, y, t) for x, y in pts], [(x, y, -t) for x, y in pts]]
            if edge:  # both faces shrink by `edge` and slope out to one sharp rim halfway down
                inner = []
                turn = math.copysign(1, sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(pts, pts[1:] + pts[:1])))
                for i, (x, y) in enumerate(pts):
                    sides = []
                    for (ax, ay), (bx, by) in ((pts[i - 1], (x, y)), ((x, y), pts[(i + 1) % count])):
                        d = math.hypot(bx - ax, by - ay)
                        sides.append((-(by - ay) / d * turn, (bx - ax) / d * turn))  # each side's inward direction
                    (px, py), (qx, qy) = sides
                    k = edge / max(0.3, 1 + px * qx + py * qy)  # both sides move in by `edge`; capped at sharp tips
                    inner.append((x + (px + qx) * k, y + (py + qy) * k))
                rows = [[(x, y, t) for x, y in inner], [(x, y, 0) for x, y in pts], [(x, y, -t) for x, y in inner]]
            rows = [[bm.verts.new(p) for p in row] for row in rows]
            bm.faces.new(rows[0])
            bm.faces.new(rows[-1][::-1])
            for a, b in zip(rows, rows[1:]):
                for i in range(count):
                    j = (i + 1) % count
                    bm.faces.new((a[j], a[i], b[i], b[j]))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        me = bpy.data.meshes.new(shape)
        bm.to_mesh(me)
        bm.free()
        o = bpy.data.objects.new(shape, me)
        bpy.context.scene.collection.objects.link(o)
        bpy.ops.object.select_all(action="DESELECT")
        o.select_set(True)
        bpy.context.view_layer.objects.active = o
        if part.get("bevel"):
            m = o.modifiers.new("bevel", "BEVEL")
            m.width, m.segments = part["bevel"], part.get("bevel_segments", 1)
            bpy.ops.object.modifier_apply(modifier=m.name)
    else:
        raise SystemExit(f"unknown shape {shape}")
    if shape in ("cylinder", "cone", "ring", "lathe") and part.get("axis"):
        o.rotation_euler = {"x": (0, math.radians(-90), 0), "y": (math.radians(90), 0, 0), "z": (0, 0, 0)}[part["axis"]]
    if part.get("offset"):
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
        ox, oy, oz = part["offset"]
        for v in o.data.vertices:
            v.co.x += ox; v.co.y += oy; v.co.z += oz
    pivot = part.get("pivot")
    if pivot:  # turn about the pivot: move it to the origin first, back after the rotation
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
        for v in o.data.vertices:
            v.co.x -= pivot[0]; v.co.y -= pivot[1]; v.co.z -= pivot[2]
    o.rotation_euler = [a + math.radians(d) for a, d in zip(o.rotation_euler, part.get("rotate", [0, 0, 0]))]
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    if pivot:
        for v in o.data.vertices:
            v.co.x += pivot[0]; v.co.y += pivot[1]; v.co.z += pivot[2]
    if part.get("spin"):
        o.rotation_euler = (0, 0, math.radians(part["spin"]))
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    o.location = at
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    return finish(o, part)


report = {}
for name, piece in spec.items():
    if name.startswith("_"):
        continue
    bpy.ops.wm.read_factory_settings(use_empty=True)
    objs = [build({**piece.get("defaults", {}), **p}) for p in piece["parts"]]
    groups = {}
    for part, o in zip(piece["parts"], objs):
        groups.setdefault(part.get("group", "body"), []).append(o)
    joined = []
    for gname, members in groups.items():
        bpy.ops.object.select_all(action="DESELECT")
        for o in members:
            o.select_set(True)
        bpy.context.view_layer.objects.active = members[0]
        if len(members) > 1:
            bpy.ops.object.join()
        o = bpy.context.object
        o.name = o.data.name = gname if len(groups) > 1 else name
        joined.append(o)
    floor = min(v.co.z for o in joined for v in o.data.vertices)  # origin at the bottom centre of the whole piece
    for o in joined:
        for v in o.data.vertices:
            v.co.z -= floor
        g = piece.get("groups", {}).get(o.name)
        if g:  # origin at the hinge, local +x facing `spin`
            ox, oy, oz = g["origin"][0], g["origin"][1], g["origin"][2] - floor
            a = -math.radians(g.get("spin", 0))
            for v in o.data.vertices:
                x, y = v.co.x - ox, v.co.y - oy
                v.co.x, v.co.y, v.co.z = x * math.cos(a) - y * math.sin(a), x * math.sin(a) + y * math.cos(a), v.co.z - oz
            o.location = (ox, oy, oz)
            o.rotation_euler = (0, 0, -a)
    # Blender -Y is the front (glTF +Z); specs are written with -Y as the front too.
    tris = sum(len(p.vertices) - 2 for o in joined for p in o.data.polygons)
    bpy.ops.object.select_all(action="DESELECT")
    for o in joined:
        o.select_set(True)
    dst = os.path.join(out_dir, f"{spec.get('_prefix', 'imp')}_{name}.glb")
    bpy.ops.export_scene.gltf(filepath=dst, export_format="GLB", use_selection=True)
    report[name] = {"triangles": tris, "parts": len(piece["parts"])}
print("KIT", json.dumps(report))
