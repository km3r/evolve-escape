"""Blender headless: skin a static enemy GLB on its own small skeleton (M6 enemy movement). No clips: the client poses the
bones procedurally (game/client/src/WorldView.Creatures.cs, values in presentation/enemies/*.json "creature").

blender --background --factory-startup --python rig_enemy.py -- in.glb out.glb spec.json [report.json]

spec.json (coordinates in the GLB's own frame and units: x = the model's left, y = up, z = forward, feet at y 0):
  "yaw":     degrees turned about up before rigging, so the model faces +z exactly (then the presentation yaw is 0)
  "weights": "islands" (primitive kits: each connected part goes whole to one bone) or "heat" (sculpted meshes: heat
             weights on a watertight voxel proxy, transferred, then made rigid with a short joint blend, as rig.py)
  "bones":   [{"name", "head": [x, y, z], "tail": [x, y, z], "parent"}]; the first bone is the root (no parent);
             bones without a parent hang from the root
  "rules":   [{"bone", "min": [x, y, z], "max": [x, y, z]}]: a vertex (heat) or part centroid (islands) inside the box
             goes to that bone; first match wins, checked before the weights. Islands not caught by a rule go to the
             nearest bone (distance from the part's centre to the bone segment)
  "smooth":  joint blend passes for heat weights (default 2)
Re-running on an already rigged GLB drops the old armature (the mesh keeps its rest shape), but "yaw" would turn it
again: rig from the unrigged model (the commit before the rig) when the spec has a yaw.
"""

import json
import math
import sys

import bpy
from mathutils import Matrix, Vector

argv = sys.argv[sys.argv.index("--") + 1:]
src, dst, spec_path = argv[0], argv[1], argv[2]
report_path = argv[3] if len(argv) > 3 else None
spec = json.load(open(spec_path, encoding="utf-8"))

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
for o in meshes:  # drop an old rig: keep the mesh in its rest shape
    for m in list(o.modifiers):
        if m.type == "ARMATURE":
            o.modifiers.remove(m)
    o.vertex_groups.clear()
    mw = o.matrix_world.copy()
    o.parent = None
    o.matrix_world = mw
for o in [o for o in bpy.context.scene.objects if o.type in ("ARMATURE", "EMPTY")]:
    bpy.data.objects.remove(o, do_unlink=True)
bpy.ops.object.select_all(action="DESELECT")
for o in meshes:
    o.select_set(True)
bpy.context.view_layer.objects.active = meshes[0]
if len(meshes) > 1:
    bpy.ops.object.join()
body = bpy.context.view_layer.objects.active
body.name = "body_mesh"
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
if spec.get("yaw"):
    body.data.transform(Matrix.Rotation(math.radians(spec["yaw"]), 4, "Z"))
    body.data.update()


def B(p):
    """GLB frame (x left, y up, z forward) -> Blender (x, -z, y)."""
    return Vector((p[0], -p[2], p[1]))


def G(v):
    return (v.x, v.z, -v.y)


# --- skeleton ---------------------------------------------------------------------------------------------------------
arm = bpy.data.armatures.new("creature")
rig = bpy.data.objects.new("creature", arm)
bpy.context.scene.collection.objects.link(rig)
bpy.context.view_layer.objects.active = rig
bpy.ops.object.mode_set(mode="EDIT")
bones = spec["bones"]
root = bones[0]["name"]
for b in bones:
    eb = arm.edit_bones.new(b["name"])
    eb.head, eb.tail = B(b["head"]), B(b["tail"])
for b in bones[1:]:
    arm.edit_bones[b["name"]].parent = arm.edit_bones[b.get("parent", root)]
bpy.ops.object.mode_set(mode="OBJECT")

segs = {b["name"]: (B(b["head"]), B(b["tail"])) for b in bones}


def seg_dist(p, a, b):
    ab = b - a
    t = max(0.0, min(1.0, (p - a).dot(ab) / max(ab.length_squared, 1e-12)))
    return (a + ab * t - p).length


def rule_for(p):
    g = G(p)
    for r in spec.get("rules", []):
        if all(r["min"][i] <= g[i] <= r["max"][i] for i in range(3)):
            return r["bone"]
    return None


for b in bones:
    body.vertex_groups.new(name=b["name"])
vg = {g.name: g for g in body.vertex_groups}
vs = body.data.vertices
mode = spec.get("weights", "islands")
report = {"weights": mode, "bones": [b["name"] for b in bones]}

if mode == "islands":
    # Parts: vertices joined by edges, or sharing a position (the export splits vertices along colour borders).
    par = list(range(len(vs)))

    def find(a):
        while par[a] != a:
            par[a] = par[par[a]]
            a = par[a]
        return a

    key = {}
    for v in vs:
        k = (round(v.co.x, 4), round(v.co.y, 4), round(v.co.z, 4))
        if k in key:
            par[find(v.index)] = find(key[k])
        else:
            key[k] = v.index
    for e in body.data.edges:
        a, b = e.vertices
        par[find(a)] = find(b)
    parts = {}
    for v in vs:
        parts.setdefault(find(v.index), []).append(v.index)
    counts = {}
    for idx in parts.values():
        lo = Vector((min(vs[i].co.x for i in idx), min(vs[i].co.y for i in idx), min(vs[i].co.z for i in idx)))
        hi = Vector((max(vs[i].co.x for i in idx), max(vs[i].co.y for i in idx), max(vs[i].co.z for i in idx)))
        c = (lo + hi) / 2
        name = rule_for(c) or min(segs, key=lambda n: seg_dist(c, *segs[n]))
        vg[name].add(idx, 1.0, "REPLACE")
        counts[name] = counts.get(name, 0) + 1
    report["parts"] = counts
else:
    # Heat on a watertight voxel proxy (largest shell), transferred to the real mesh (rig.py's method).
    import bmesh
    import numpy as np

    H = max(v.co.z for v in vs)

    def make_proxy(voxel):
        px = body.copy()
        px.data = body.data.copy()
        bpy.context.scene.collection.objects.link(px)
        px.vertex_groups.clear()
        bpy.ops.object.select_all(action="DESELECT")
        bpy.context.view_layer.objects.active = px
        px.select_set(True)
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.mesh.remove_doubles(threshold=0.001)
        bpy.ops.mesh.fill_holes(sides=0)
        bpy.ops.object.mode_set(mode="OBJECT")
        rm = px.modifiers.new("remesh", "REMESH")
        rm.mode = "VOXEL"
        rm.voxel_size = max(0.004, voxel * H)
        bpy.ops.object.modifier_apply(modifier=rm.name)
        bm = bmesh.new()
        bm.from_mesh(px.data)
        seen, shells = set(), []
        for v in bm.verts:
            if v in seen:
                continue
            shell, stack = [], [v]
            seen.add(v)
            while stack:
                x = stack.pop()
                shell.append(x)
                for e in x.link_edges:
                    o = e.other_vert(x)
                    if o not in seen:
                        seen.add(o)
                        stack.append(o)
            shells.append(shell)
        shells.sort(key=len, reverse=True)
        for shell in shells[1:]:
            bmesh.ops.delete(bm, geom=shell, context="VERTS")
        bm.to_mesh(px.data)
        bm.free()
        return px

    proxy, skin = None, "envelope-proxy"
    for voxel in (0.015, 0.03, 0.06):
        if proxy is not None:
            bpy.data.objects.remove(proxy, do_unlink=True)
        proxy = make_proxy(voxel)
        bpy.ops.object.select_all(action="DESELECT")
        proxy.select_set(True)
        rig.select_set(True)
        bpy.context.view_layer.objects.active = rig
        bpy.ops.object.parent_set(type="ARMATURE_AUTO")
        weighted = sum(1 for v in proxy.data.vertices if len(v.groups))
        if weighted > 0.9 * len(proxy.data.vertices):
            skin = f"heat-proxy (voxel {voxel:g} H)"
            break
    if not skin.startswith("heat"):
        proxy.vertex_groups.clear()
        bpy.ops.object.parent_set(type="ARMATURE_ENVELOPE")
    report["skin"] = skin
    dt = body.modifiers.new("weights", "DATA_TRANSFER")
    dt.object = proxy
    dt.use_vert_data = True
    dt.data_types_verts = {"VGROUP_WEIGHTS"}
    dt.vert_mapping = "POLYINTERP_NEAREST"
    dt.layers_vgroup_select_src = "ALL"
    dt.layers_vgroup_select_dst = "NAME"
    bpy.ops.object.select_all(action="DESELECT")
    bpy.context.view_layer.objects.active = body
    body.select_set(True)
    bpy.ops.object.modifier_apply(modifier=dt.name)
    bpy.data.objects.remove(proxy, do_unlink=True)
    # Rigid parts with a short joint blend (rig.py, M6 B0 r3): each vertex goes to its strongest bone (or its rule's).
    names = [b["name"] for b in bones]
    gi = {g.index: names.index(g.name) for g in body.vertex_groups}
    nv, ng = len(vs), len(names)
    Wt = np.zeros((nv, ng))
    ruled = 0
    for v in vs:
        r = rule_for(v.co)
        if r is not None:
            Wt[v.index, names.index(r)] = 1.0
            ruled += 1
        elif v.groups:
            best = max(v.groups, key=lambda g: g.weight).group
            Wt[v.index, gi[best]] = 1.0
        else:
            Wt[v.index, min(range(ng), key=lambda k: seg_dist(v.co, *segs[names[k]]))] = 1.0
    report["ruled_vertices"] = ruled
    ed = np.array([e.vertices[:] for e in body.data.edges])
    deg = np.bincount(ed.ravel(), minlength=nv).astype(float)[:, None]
    for _ in range(int(spec.get("smooth", 2))):
        acc = np.zeros_like(Wt)
        np.add.at(acc, ed[:, 0], Wt[ed[:, 1]])
        np.add.at(acc, ed[:, 1], Wt[ed[:, 0]])
        Wt = np.where(deg > 0, 0.5 * Wt + 0.5 * acc / np.maximum(deg, 1), Wt)
    Wt /= np.maximum(Wt.sum(1, keepdims=True), 1e-9)
    body.vertex_groups.clear()
    for n in names:
        body.vertex_groups.new(name=n)
    for k, n in enumerate(names):
        g = body.vertex_groups[n]
        for i in np.nonzero(Wt[:, k] > 1e-3)[0]:
            g.add([int(i)], float(Wt[i, k]), "REPLACE")
    bpy.ops.object.select_all(action="DESELECT")
    bpy.context.view_layer.objects.active = body
    body.select_set(True)
    bpy.ops.object.vertex_group_limit_total(limit=4)
    report["vertices_per_bone"] = {n: int((Wt[:, k] > 0.5).sum()) for k, n in enumerate(names)}

body.parent = rig
mod = body.modifiers.new("creature", "ARMATURE")
mod.object = rig
bpy.ops.object.select_all(action="DESELECT")
rig.select_set(True)
body.select_set(True)
bpy.ops.export_scene.gltf(filepath=dst, export_format="GLB", use_selection=True, export_animations=False,
                          export_skins=True, export_yup=True, export_apply=False)
print("rig_enemy", dst, json.dumps(report))
if report_path:
    json.dump(report, open(report_path, "w", encoding="utf-8"), indent=1)
