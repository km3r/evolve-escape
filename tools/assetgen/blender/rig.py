"""Blender headless: rig a static character GLB on the shared biped and key the shared clip set (Q-120 (b), M6 B0).

blender --background --factory-startup --python rig.py -- in.glb out.glb <report.json> [rig.json]

- Skeleton: the shared biped (bone names below are a contract with the client: game/client/src/Presentation.cs and
  the Godot AnimationPlayer clip names). Joint heights come from the mesh bounds times the fractions in rig.json
  (defaults below; a brief can override them per character as "rig": {...}).
- Weights: AI meshes are rarely watertight, so Blender's heat weighting fails on them. Heat weights are computed on a
  voxel-remeshed (watertight) proxy and transferred to the real mesh (nearest face, interpolated), then normalized.
- A mesh from sculpt.py brings its own joints and weights ("no_fit", "depth", "weights" in rig.json): both steps above are skipped.
- Clips (all loop at 30 fps unless noted): idle (48 f), run (20 f), dash (8 f, once), hit (8 f, once), down (20 f,
  once, ends lying down), revive (16 f, once, down -> up). Run is authored at a fixed pace; the client scales its speed.
- Extra parts: meshes called "rigid_<bone>_<n>" (zones.py makes them) are bound whole to that bone.
- Output: a skinned GLB with every clip as its own animation, +Z forward, feet at the origin (same frame as decimate.py).
"""

import json
import math
import sys

import bpy
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
src, dst, report = argv[0], argv[1], argv[2]
cfg = {
    "hip": 0.42, "knee": 0.2, "ankle": 0.04, "chest": 0.62, "neck": 0.7, "shoulder": 0.66,
    "leg_x": 0.12, "shoulder_x": 0.2, "elbow_x": 0.32, "elbow": 0.52, "hand_x": 0.4, "hand": 0.4,
    "voxel": 0.03,  # proxy voxel size as a fraction of the height; tried at /2, x1, x2
}
if len(argv) > 3 and argv[3] != "-":
    cfg.update(json.load(open(argv[3])))

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
# Extra parts from zones.py ("rigid_<bone>_<n>") stay out of the fit and the weights, then ride on their one bone.
extras = [o for o in bpy.context.scene.objects if o.type == "MESH" and o.name.startswith("rigid_")]
body = next(o for o in bpy.context.scene.objects if o.type == "MESH" and o not in extras)
bpy.context.view_layer.objects.active = body
body.select_set(True)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
vs = [v.co for v in body.data.vertices]
xmin, xmax = min(v.x for v in vs), max(v.x for v in vs)
W, H = xmax - xmin, max(v.z for v in vs)
cy = cfg.get("depth", sum(v.y for v in vs) / len(vs))  # depth centre (Blender y; the model faces -y)

# --- fit the joints to the mesh (toy proportions vary a lot: Baseline v4's head is 45% of its height) ------------------
def fit():
    """Neck = the narrowest horizontal slice between 45% and 85% of the height; crotch = the highest slice where the
    centre line is empty (the gap between the legs); hands = the lowest vertices far from the centre line. Each falls
    back to the cfg fraction when the mesh doesn't show it."""
    import numpy as np
    P = np.array([(v.x, v.z) for v in vs])
    bins = 60
    width = np.full(bins, np.nan)
    for i in range(bins):
        sl = P[(P[:, 1] >= i * H / bins) & (P[:, 1] < (i + 1) * H / bins)]
        if len(sl):
            width[i] = sl[:, 0].max() - sl[:, 0].min()
    got = {}
    lo, hi = int(0.45 * bins), int(0.85 * bins)
    # Neck = a waist in the width profile: narrower than the head above it and the shoulders below it. The plain
    # minimum picked the rounding top of a big toy head (neck 0.842 = the range edge on Cryo Failure and Triage,
    # M6 B1a), so the head bone covered only the crown.
    best = None
    for i in range(lo, hi):
        if not np.isfinite(width[i]):
            continue
        above = width[i + 1:bins]
        below = width[max(0, i - int(0.25 * bins)):i]
        if (np.isfinite(above).any() and np.nanmax(above) > 1.15 * width[i]
                and np.isfinite(below).any() and np.nanmax(below) > 1.15 * width[i]):
            if best is None or width[i] < width[best]:
                best = i
    if best is not None:
        got["neck"] = (best + 0.5) / bins
    elif np.isfinite(width[lo:hi]).any():
        got["neck"] = (lo + int(np.nanargmin(width[lo:hi])) + 0.5) / bins
    # Crotch: cast rays front to back along the centre line; the highest height with no hit is the gap between legs.
    from mathutils.bvhtree import BVHTree
    deps = bpy.context.evaluated_depsgraph_get()
    tree = BVHTree.FromObject(body, deps)
    gaps = [i for i in range(int(0.05 * bins), int(0.6 * bins))
            if tree.ray_cast(Vector((0.0, cy - 10.0, (i + 0.5) * H / bins)), Vector((0.0, 1.0, 0.0)), 20.0)[0] is None]
    if gaps:
        run_top = gaps[0]
        while run_top + 1 in gaps:  # the contiguous gap from the feet up
            run_top += 1
        got["hip"] = (run_top + 1.5) / bins
    outer = P[np.abs(P[:, 0]) > 0.3 * W]
    if len(outer):
        k = outer[outer[:, 1] < np.percentile(outer[:, 1], 5) + 0.02 * H]
        if 0.15 * H < k[:, 1].mean() < 0.7 * H:
            got["hand"] = (k[:, 1].mean() + 0.03 * H) / H
            got["hand_x"] = float(np.abs(k[:, 0]).mean()) / W
    feet = P[P[:, 1] < 0.1 * H]
    if len(feet):
        got["leg_x"] = float(np.abs(feet[:, 0]).mean()) / W
    if "neck" in got:
        n = got["neck"]
        got["shoulder"] = n - 0.05
        got["chest"] = n - 0.07
        hip = got.get("hip", f["hip"])
        got["knee"] = hip * 0.5
        if "hand" in got:
            got["elbow"] = (got["shoulder"] + got["hand"]) / 2
            got["shoulder_x"] = min(0.3, got.get("hand_x", f["hand_x"]) * 0.6)
            got["elbow_x"] = (got["shoulder_x"] + got["hand_x"]) / 2
    return {k: round(float(v), 3) for k, v in got.items()}


f = cfg
fitted = fit() if not cfg.get("no_fit") else {}
f.update({k: v for k, v in fitted.items() if k not in (json.load(open(argv[3])) if len(argv) > 3 and argv[3] != "-" else {})})

# --- skeleton -------------------------------------------------------------------------------------------------------
arm = bpy.data.armatures.new("biped")
rig = bpy.data.objects.new("biped", arm)
bpy.context.scene.collection.objects.link(rig)
bpy.context.view_layer.objects.active = rig
bpy.ops.object.mode_set(mode="EDIT")


def bone(name, head, tail, parent=None, connect=False):
    b = arm.edit_bones.new(name)
    b.head, b.tail = Vector((head[0], cy, head[1])), Vector((tail[0], cy, tail[1]))
    if parent:
        b.parent = arm.edit_bones[parent]
        b.use_connect = connect
    return b

bone("root", (0, 0), (0, 0.1 * H))
bone("hips", (0, f["hip"] * H), (0, (f["hip"] + 0.08) * H), "root")
bone("spine", (0, (f["hip"] + 0.08) * H), (0, f["chest"] * H), "hips", True)
bone("chest", (0, f["chest"] * H), (0, f["neck"] * H), "spine", True)
bone("head", (0, f["neck"] * H), (0, H), "chest", True)
for s, x in (("L", 1), ("R", -1)):
    bone(f"thigh.{s}", (x * f["leg_x"] * W, f["hip"] * H), (x * f["leg_x"] * W, f["knee"] * H), "hips")
    bone(f"shin.{s}", (x * f["leg_x"] * W, f["knee"] * H), (x * f["leg_x"] * W, f["ankle"] * H), f"thigh.{s}", True)
    bone(f"upperarm.{s}", (x * f["shoulder_x"] * W, f["shoulder"] * H), (x * f["elbow_x"] * W, f["elbow"] * H), "chest")
    bone(f"forearm.{s}", (x * f["elbow_x"] * W, f["elbow"] * H), (x * f["hand_x"] * W, f["hand"] * H), f"upperarm.{s}", True)
bpy.ops.object.mode_set(mode="OBJECT")

# --- weights: heat on a watertight proxy, then transferred ----------------------------------------------------------
def make_proxy(voxel):
    """A watertight voxel copy of the body, reduced to its largest shell (loose bits such as eyes have no bone inside,
    and one bone without a heat solution makes Blender drop every weight)."""
    px = body.copy()
    px.data = body.data.copy()
    bpy.context.scene.collection.objects.link(px)
    for m in list(px.modifiers):
        px.modifiers.remove(m)
    # The export splits vertices along every colour border (per-face swatch UVs), so weld the proxy shut first.
    bpy.ops.object.select_all(action="DESELECT")
    bpy.context.view_layer.objects.active = px
    px.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.remove_doubles(threshold=0.001)
    bpy.ops.mesh.fill_holes(sides=0)  # decimation leaves holes; voxel remesh needs a closed surface
    bpy.ops.object.mode_set(mode="OBJECT")
    rm = px.modifiers.new("remesh", "REMESH")
    rm.mode = "VOXEL"
    rm.voxel_size = max(0.005, voxel * H)
    bpy.ops.object.select_all(action="DESELECT")
    bpy.context.view_layer.objects.active = px
    px.select_set(True)
    bpy.ops.object.modifier_apply(modifier=rm.name)
    import bmesh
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


if f.get("weights"):  # sculpt.py made this mesh and knows which bone every point belongs to: no heat, no guessing
    import numpy as np
    from mathutils.kdtree import KDTree
    known = np.load(f["weights"])
    tree = KDTree(len(known["V"]))
    for i, p in enumerate(known["V"].tolist()):
        tree.insert(p, i)
    tree.balance()
    for b in arm.bones:
        body.vertex_groups.new(name=b.name)
    for v in body.data.vertices:
        for name, w in zip(known["names"].tolist(), known["W"][tree.find(v.co)[1]].tolist()):
            if w > 1e-3:
                body.vertex_groups[name].add([v.index], w, "REPLACE")
    skin, proxy_n, weighted, head_hw = "sculpt", 0, len(body.data.vertices), 0.0
    bpy.ops.object.select_all(action="DESELECT")
    bpy.context.view_layer.objects.active = body
    body.select_set(True)
    bpy.ops.object.vertex_group_limit_total(limit=4)
    bpy.ops.object.vertex_group_normalize_all(lock_active=False)
else:
    proxy, skin, weighted = None, "envelope-proxy", 0
    for voxel in (f["voxel"] / 2, f["voxel"], 2 * f["voxel"]):
        if proxy is not None:
            bpy.data.objects.remove(proxy, do_unlink=True)
        proxy = make_proxy(voxel)
        rig.select_set(True)
        bpy.context.view_layer.objects.active = rig
        bpy.ops.object.parent_set(type="ARMATURE_AUTO")
        weighted = sum(1 for v in proxy.data.vertices if len(v.groups))
        if weighted > 0.9 * len(proxy.data.vertices):
            skin = f"heat-proxy (voxel {voxel:g} H)"
            break
    if not skin.startswith("heat"):
        for g in list(proxy.vertex_groups):
            proxy.vertex_groups.remove(g)
        bpy.ops.object.parent_set(type="ARMATURE_ENVELOPE")

    for b in arm.bones:
        body.vertex_groups.new(name=b.name)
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
    # Rigid head: toy heads sit on the shoulders, so heat weighting lets the arm bones drag the head's lower edge (M6 B0,
    # Baseline v4). Above the neck only the head bone counts, blended over +-3% of the height.
    head_vg = body.vertex_groups["head"]
    n0, n1 = (f["neck"] - 0.03) * H, (f["neck"] + 0.03) * H
    # Only the head itself: within the crown's width (measured from the top 8% of the height, +20%). A sunk head sits
    # between shoulder plates at the same height (Bulwark), and a height-only rule glued the plates to the head.
    crown = [abs(v.co.x) for v in body.data.vertices if v.co.z > 0.92 * H]
    head_hw = f.get("head_halfwidth", (max(crown) * 1.2 / W) if crown else 1.0) * W
    for v in body.data.vertices:
        if v.co.z <= n0 or abs(v.co.x) > head_hw:
            continue
        t = min(1.0, (v.co.z - n0) / (n1 - n0))
        for g in v.groups:
            g.weight *= 1.0 - t
        head_vg.add([v.index], t, "ADD")
    bpy.ops.object.vertex_group_normalize_all(lock_active=False)
    # Rigid parts (M6 B0 r3, user: "some of those are just glitchy"): transferred heat weights bleed between touching parts
    # (arm into torso, shoulders into head), which tears the mesh in big poses. Heat only decides which part a vertex
    # belongs to: each vertex goes fully to its strongest bone, then a short smoothing blends the joints only. Vinyl-toy
    # articulation, predictable on every character.
    if f.get("rigid", True):
        groups = {g.index: g for g in body.vertex_groups}
        for v in body.data.vertices:
            if not v.groups:
                continue
            best = max(v.groups, key=lambda g: g.weight).group
            for g in list(v.groups):
                if g.group != best:
                    groups[g.group].remove([v.index])
            groups[best].add([v.index], 1.0, "REPLACE")
        # Joint blend: smooth every group's weights over the mesh edges (the operator's poll fails headless).
        import numpy as np
        nv, ng = len(body.data.vertices), len(body.vertex_groups)
        Wt = np.zeros((nv, ng))
        for v in body.data.vertices:
            for g in v.groups:
                Wt[v.index, g.group] = g.weight
        ed = np.array([e.vertices[:] for e in body.data.edges])
        deg = np.bincount(ed.ravel(), minlength=nv).astype(float)[:, None]
        for _ in range(int(f.get("joint_smooth", 3))):
            acc = np.zeros_like(Wt)
            np.add.at(acc, ed[:, 0], Wt[ed[:, 1]])
            np.add.at(acc, ed[:, 1], Wt[ed[:, 0]])
            Wt = np.where(deg > 0, 0.5 * Wt + 0.5 * acc / np.maximum(deg, 1), Wt)
        Wt /= np.maximum(Wt.sum(1, keepdims=True), 1e-9)
        for gi, g in groups.items():
            col = Wt[:, gi]
            idx = np.nonzero(col > 1e-3)[0]
            g.remove(list(range(nv)))
            for i in idx:
                g.add([int(i)], float(col[i]), "REPLACE")
    bpy.ops.object.vertex_group_limit_total(limit=4)
    proxy_n = len(proxy.data.vertices)
    bpy.data.objects.remove(proxy, do_unlink=True)
if extras:
    bpy.ops.object.select_all(action="DESELECT")
    for o in extras:
        o.vertex_groups.new(name=o.name.split("_")[1]).add(list(range(len(o.data.vertices))), 1.0, "REPLACE")
        o.select_set(True)
    body.select_set(True)
    bpy.context.view_layer.objects.active = body
    bpy.ops.object.join()
# --- region colours (M6 B0 r6, user: "Both") -------------------------------------------------------------------------
# Front-view concepts never show the top of the head, the shoulders or the back, which is what the 60-degree game
# camera sees most, so Pixal3D guesses their colour (Baseline's crown came out grey). A brief can name each body
# part's colour: "regions": {"head": {"to": "skin-light", "keep_darker_than": 40}}. Every texel of that part lighter
# than the L* threshold becomes the swatch (dark marks such as the ID stripe and the eyes stay).
REGION_OF = {"head": "head", "chest": "torso", "spine": "torso", "hips": "torso", "root": "torso"}
for side in ("L", "R"):
    REGION_OF.update({f"upperarm.{side}": "arms", f"forearm.{side}": "arms", f"thigh.{side}": "legs", f"shin.{side}": "legs"})
region_report = {}
if f.get("regions") and f.get("palette"):
    import numpy as np
    pal = json.load(open(f["palette"]))
    sw_rgb = {sw["id"]: [int(sw["hex"][i:i + 2], 16) / 255 for i in (1, 3, 5)] for sw in pal["swatches"]}
    mat = body.data.materials[0]
    bsdf = next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    img = bsdf.inputs["Base Color"].links[0].from_node.image
    IW, IH = img.size
    px = np.array(img.pixels[:], dtype=np.float32).reshape(IH, IW, 4)
    rgb = np.clip(px[..., :3], 0, 1)
    lin = np.where(rgb <= 0.04045, rgb / 12.92, ((rgb + 0.055) / 1.055) ** 2.4)
    Y = lin @ np.array([0.2126, 0.7152, 0.0722])
    Lstar = np.where(Y > 0.008856, 116 * np.cbrt(Y) - 16, 903.3 * Y)
    names = {g.index: g.name for g in body.vertex_groups}
    vert_region = []
    for v in body.data.vertices:
        best = max(v.groups, key=lambda g: g.weight).group if v.groups else None
        vert_region.append(REGION_OF.get(names.get(best), "torso"))
    uvl = body.data.uv_layers.active.data
    zs_all = [v.co.z for v in body.data.vertices]
    z_lo, z_span = min(zs_all), max(zs_all) - min(zs_all)
    yy, xx = np.mgrid[0:IH, 0:IW]
    poly_region = []
    for poly in body.data.polygons:
        votes = [vert_region[i] for i in poly.vertices]
        poly_region.append(max(set(votes), key=votes.count))
    # A rule: {"to": swatch, "region": body part (default: the rule's key), "keep_darker_than": L* (default 40, or none
    # when "from" is given), "from": [swatch ids] (only texels already that colour), "above"/"below": height fractions}.
    # e.g. Triage's cap: {"head-cap": {"region": "head", "from": ["charcoal"], "above": 0.85, "to": "wine"}}.
    for key, rule in f["regions"].items():
        region = rule.get("region", key)
        above, below = float(rule.get("above", 0.0)), float(rule.get("below", 1.01))
        mask = np.zeros((IH, IW), bool)
        for poly, reg in zip(body.data.polygons, poly_region):
            h = (poly.center.z - z_lo) / z_span
            if reg != region or not above <= h <= below:
                continue
            uv = np.array([uvl[li].uv[:] for li in poly.loop_indices]) * [IW, IH]
            for k in range(1, len(uv) - 1):  # fan triangles; rasterize each (+ a small pad)
                a, b, c = uv[0], uv[k], uv[k + 1]
                x0, x1 = int(max(0, min(a[0], b[0], c[0]) - 1)), int(min(IW - 1, max(a[0], b[0], c[0]) + 1))
                y0, y1 = int(max(0, min(a[1], b[1], c[1]) - 1)), int(min(IH - 1, max(a[1], b[1], c[1]) + 1))
                if x1 < x0 or y1 < y0:
                    continue
                X, Yp = xx[y0:y1 + 1, x0:x1 + 1] + 0.5, yy[y0:y1 + 1, x0:x1 + 1] + 0.5
                d = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
                if abs(d) < 1e-9:
                    continue
                l1 = ((b[1] - c[1]) * (X - c[0]) + (c[0] - b[0]) * (Yp - c[1])) / d
                l2 = ((c[1] - a[1]) * (X - c[0]) + (a[0] - c[0]) * (Yp - c[1])) / d
                mask[y0:y1 + 1, x0:x1 + 1] |= (l1 >= -0.05) & (l2 >= -0.05) & (1 - l1 - l2 >= -0.05)
        if rule.get("from"):
            src = np.zeros((IH, IW), bool)
            for sid in rule["from"]:
                src |= (np.abs(rgb - np.array(sw_rgb[sid])) < 0.02).all(-1)
            mask &= src
        if "keep_darker_than" in rule or not rule.get("from"):
            mask &= Lstar > float(rule.get("keep_darker_than", 40))
        px[mask, :3] = sw_rgb[rule["to"]]
        region_report[key] = {"to": rule["to"], "texels": int(mask.sum())}
    img.pixels[:] = px.reshape(-1)
    img.pack()

body.parent = rig
mod = body.modifiers.new("biped", "ARMATURE")
mod.object = rig

# --- clips ----------------------------------------------------------------------------------------------------------
scene = bpy.context.scene
scene.render.fps = 30
bpy.context.view_layer.objects.active = rig
bpy.ops.object.mode_set(mode="POSE")
pb = rig.pose.bones
for p in pb:
    p.rotation_mode = "XYZ"
rig.animation_data_create()
R = math.radians


ground_fix = {}  # clip -> the deepest the mesh went under the floor before the lift (m)


def clip(name, frames, pose_fn, loop=True):
    act = bpy.data.actions.new(name)
    rig.animation_data.action = act
    for fr in range(frames + (1 if loop else 0)):
        t = fr / frames
        for p in pb:
            p.rotation_euler = (0, 0, 0)
            p.location = (0, 0, 0)
        pose_fn(t)
        # Ground contact (M6 B0 r5 root cause: "down" rotated the body about the feet, so its back sank 0.12 m under
        # the floor and the floor sliced the lying mesh and its outline). No frame may put the deformed mesh below
        # the floor: lift the root by however far it went under. Root location is in its rest frame: y = world up.
        bpy.context.view_layer.update()
        ev = body.evaluated_get(bpy.context.evaluated_depsgraph_get())
        low = min((body.matrix_world @ v.co).z for v in ev.data.vertices)
        if low < 0.0:
            pb["root"].location.y -= low
            ground_fix[name] = max(ground_fix.get(name, 0.0), round(-low, 4))
        for p in pb:
            p.keyframe_insert("rotation_euler", frame=fr + 1)
            p.keyframe_insert("location", frame=fr + 1)
    track = rig.animation_data.nla_tracks.new()
    track.name = name
    track.strips.new(name, 1, act)
    rig.animation_data.action = None
    return act


def legs(swing, knee=25, lift=0.0):
    pb["thigh.L"].rotation_euler.x = R(swing)
    pb["thigh.R"].rotation_euler.x = R(-swing)
    pb["shin.L"].rotation_euler.x = R(-knee * max(0.0, -math.copysign(1, swing)) * abs(swing) / 30)
    pb["shin.R"].rotation_euler.x = R(-knee * max(0.0, math.copysign(1, swing)) * abs(swing) / 30)


def arms(swing, out=0):
    pb["upperarm.L"].rotation_euler = (R(-swing), 0, R(-out))
    pb["upperarm.R"].rotation_euler = (R(swing), 0, R(out))
    pb["forearm.L"].rotation_euler.x = R(-20)
    pb["forearm.R"].rotation_euler.x = R(-20)


def idle(t):
    s = math.sin(t * 2 * math.pi)
    pb["chest"].rotation_euler.x = R(3 * s)
    pb["head"].rotation_euler = (R(-2 * s), 0, R(2 * math.sin(t * math.pi * 2 + 1)))
    pb["hips"].location.y = 0.01 * H * s  # bone y = up along the bone
    arms(4 * s, 6)


def run(t):
    """Tuned 2026-11-14 twice: r3 "tune clips first" (more stride and bounce), then r4 "too exaggerated" (about 60% of r3)."""
    s = math.sin(t * 2 * math.pi)
    legs(30 * s, 35)
    arms(28 * s, 6)
    pb["hips"].location.y = 0.035 * H * abs(math.cos(t * 2 * math.pi))  # two bounces per stride
    pb["hips"].rotation_euler.y = R(-5 * s)  # hips turn with the legs
    pb["spine"].rotation_euler = (R(8), R(6 * s), 0)  # lean in, shoulders counter-turn
    pb["head"].rotation_euler = (R(-4), R(-4 * s), 0)  # head stays level-ish


def dash(t):
    """A lunge: crouch into it (first 30%), stretch out flat (to 70%), recover."""
    k = math.sin(min(1.0, t / 0.7) * math.pi / 2) if t < 0.7 else 1 - (t - 0.7) / 0.3
    pb["root"].rotation_euler.x = R(-12 * k)  # whole body tips forward along the dash
    pb["spine"].rotation_euler.x = R(12 * k)
    pb["head"].rotation_euler.x = R(-12 * k)
    pb["thigh.L"].rotation_euler.x = R(25 * k)
    pb["thigh.R"].rotation_euler.x = R(-25 * k)
    pb["shin.R"].rotation_euler.x = R(-30 * k)
    arms(-40 * k, 10 * k)


def hit(t):
    """A sharp snap back (2 frames), then settle."""
    k = min(1.0, t * 4) if t < 0.25 else 1 - (t - 0.25) / 0.75
    pb["root"].rotation_euler.x = R(5 * k)
    pb["spine"].rotation_euler.x = R(-14 * k)
    pb["head"].rotation_euler.x = R(-10 * k)
    pb["hips"].location.y = -0.03 * H * k
    arms(-15 * k, 30 * k)


def down(t):
    """A clean fall straight onto the back, a small bounce, arms out. r4: no knee buckle (bent knees on a lying body
    read as a stretched tent from 60 degrees above, user: "glitchy")."""
    k = min(1.0, t / 0.75)
    e = 1 - (1 - k) ** 3
    bounce = math.sin((t - 0.75) / 0.25 * math.pi) * 5 if t > 0.75 else 0
    pb["root"].rotation_euler.x = R(-86 * e + bounce)
    arms(-10 - 15 * e, 15 + 35 * e)
    pb["head"].rotation_euler.x = R(-8 * e)


def revive(t):
    down(1 - t)


clips = [("idle", 48, idle, True), ("run", 18, run, True), ("dash", 10, dash, False), ("hit", 10, hit, False),
         ("down", 24, down, False), ("revive", 20, revive, False)]
for name, frames, fn, loop in clips:
    clip(name, frames, fn, loop)
bpy.ops.object.mode_set(mode="OBJECT")
for p in pb:
    p.rotation_euler = (0, 0, 0)
    p.location = (0, 0, 0)

bpy.ops.object.select_all(action="SELECT")
bpy.ops.export_scene.gltf(filepath=dst, export_format="GLB", use_selection=True, export_animations=True,
                          export_animation_mode="NLA_TRACKS", export_skins=True)
with open(report, "w") as fh:
    json.dump({"head_halfwidth_m": round(head_hw, 4), "regions": region_report, "ground_fix_m": ground_fix, "fitted": fitted, "skin": skin, "proxy_vertices": proxy_n, "bones": len(arm.bones), "clips": [c[0] for c in clips], "height_m": round(H, 4),
               "weighted_proxy_vertices": weighted}, fh)
print("RIG", skin, len(arm.bones))
