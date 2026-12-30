"""Blender headless: model a jointed creature from a JSON spec, as a game model and a "hero" model on one skeleton.

blender --background --factory-startup --python sculpt.py -- spec.json [preview.png]

For enemies whose generated mesh can't be rigged well (limbs fused to the body, feet off the floor). No AI, no random
input: the model is described as smooth solids, so every limb is its own clean shape that belongs to known bones.
- A shell is one closed surface of one colour, a smooth union (or cut) of its parts. Shells overlap instead of being
  joined, so region borders are crisp and an arm never sticks to the chest.
- Each part names its bone. Skin weights come from the distance to each bone's parts, blended over "skin" metres at the
  joints. Normals come from the solid itself, not from the triangles, so the low model shades like the detailed one.
- The client poses the bones (WorldView.Creatures.cs; presentation "creature", with "limbs" for planted feet and hands).

Spec (art-src/<class>/<name>/sculpt.json), in the model's frame (x = its left, y up, z forward, feet at y 0). With
"mirror" a part, bone or paint is repeated at -x, and "_L" in its bone name becomes "_R".
  out, hero: the two GLBs          tris, heroTris: triangle budgets, shared out by each shell's "share"
  bones:  [{name, at, to, parent, mirror}]; the first is the root. "to" sets the bone's direction only.
  shells: [{name, color, glow, share, voxel, skin, parts, paint}]
  parts:  {shape, bone, blend, op: add | cut | clip, mirror, fine (hero model only)} with
          capsule {from, to, r, r2} · ellipsoid {center, size, rotate} · box {center, size (half), round, rotate, taper}
          rod {from, to, r, round} (flat ends) · cover {of: shell, grow, within: [parts]} (a plate that hugs a shell)
  paint:  [{color, soft, ...a shape}]: a colour inside a shape, on that shell

A player character (Q-220) sets "joints" instead of "bones", "out", "hero" and "heroTris": the shared biped's joints in the
model's frame (metres): hip, knee, ankle, chest, neck, shoulder, elbow, hand (heights) and leg_x, shoulder_x, elbow_x,
hand_x, depth. Parts then name its bones (hips, spine, chest, head, thigh_L, shin_L, upperarm_L, forearm_L). It writes
one static GLB in one pal_master material plus <out>.joints.npz and <out>.joints.json, from which rig.py takes the exact
weights and joints. Use shells, not paint, for its colours: a border is then a clean edge. "split": a swatch for a
shell's x > 0 half, cut exactly along x = 0 (Twin).
    ... --python sculpt.py -- spec.json out.glb

Bone names follow style-guide section 14 (creature). With jointed limbs the first digit is the limb and the last the
joint: leg_L00-03 = left front thigh, shin, foot, toe; leg_L10-13 = left hind; one pair of legs is leg_L0-3.
The game model is flat palette colours (one pal_* material per swatch, by triangle), as the lint asks. The hero model
keeps soft colour borders as vertex colours.
"""

import json
import struct
import sys
from pathlib import Path

import bpy
import numpy as np
import openvdb

argv = sys.argv[sys.argv.index("--") + 1:]
ROOT = Path(__file__).resolve().parents[3]
spec = json.loads(Path(argv[0]).read_text(encoding="utf-8"))
SWATCH = {s["id"]: s["hex"] for s in json.loads((ROOT / "tools/assetgen/data/palettes/master.json").read_text(encoding="utf-8"))["swatches"]}
IDS = list(SWATCH)


def lin(name):
    h = SWATCH.get(name, name).lstrip("#")
    c = np.array([int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)])
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def flip(v):
    return [-v[0], v[1], v[2]]


def mirrored(items):
    """Each item, plus its twin at -x when it asks for one."""
    out = []
    for it in items:
        out.append(it)
        if it.get("mirror"):
            t = dict(it)
            for k in ("from", "to", "center", "at"):
                if k in t:
                    t[k] = flip(t[k])
            if "rotate" in t:
                t["rotate"] = [t["rotate"][0], -t["rotate"][1], -t["rotate"][2]]
            for k in ("bone", "name", "parent"):
                if k in t:
                    t[k] = t[k].replace("_L", "_R")
            if "within" in t:
                t["within"] = mirrored([dict(w, mirror=True) for w in t["within"]])[1::2]
            out.append(t)
    return out


J = spec.get("joints")
if J:  # the shared biped (blender/rig.py makes the bones; here they only collect weights)
    spec["bones"] = [{"name": n} for n in ("hips", "spine", "chest", "head")] + [{"name": n, "mirror": True} for n in ("thigh_L", "shin_L", "upperarm_L", "forearm_L")]
BONES = mirrored(spec["bones"])
NAMES = [b["name"] for b in BONES]
SHELLS = {s["name"]: dict(s, parts=mirrored(s["parts"]), paint=mirrored(s.get("paint", []))) for s in spec["shells"]}


# --- solids: signed distance (< 0 inside), about right near the surface --------------------------------------------------
def turn(deg):
    x, y, z = np.radians(deg)
    rx = np.array([[1, 0, 0], [0, np.cos(x), -np.sin(x)], [0, np.sin(x), np.cos(x)]])
    ry = np.array([[np.cos(y), 0, np.sin(y)], [0, 1, 0], [-np.sin(y), 0, np.cos(y)]])
    rz = np.array([[np.cos(z), -np.sin(z), 0], [np.sin(z), np.cos(z), 0], [0, 0, 1]])
    return ry @ rx @ rz


def solid(p, X):
    s = p["shape"]
    if s in ("capsule", "rod"):
        a, b = np.array(p["from"], float), np.array(p["to"], float)
        ab = b - a
        t = (X - a) @ ab / (ab @ ab)
        if s == "capsule":
            t = np.clip(t, 0, 1)
            return np.linalg.norm(X - a - t[:, None] * ab, axis=1) - (p["r"] + (p.get("r2", p["r"]) - p["r"]) * t)
        ln, rd = np.linalg.norm(ab), p.get("round", 0.004)
        q = np.stack([np.linalg.norm(X - a - t[:, None] * ab, axis=1) - (p["r"] + (p.get("r2", p["r"]) - p["r"]) * np.clip(t, 0, 1)), np.abs(t - 0.5) * ln - ln / 2], 1) + rd
        return np.linalg.norm(np.maximum(q, 0), axis=1) + np.minimum(q.max(1), 0) - rd
    if s == "cover":
        region = np.min([solid(w, X) for w in p["within"]], 0)
        return smax(shell_field(p["of"], X) - p["grow"], region, p.get("edge", 0.008))
    Y = (X - np.array(p["center"])) @ turn(p.get("rotate", [0, 0, 0]))
    size = np.array(p["size"], float)
    if s == "ellipsoid":
        k0, k1 = np.linalg.norm(Y / size, axis=1), np.linalg.norm(Y / size ** 2, axis=1)
        return np.where(k0 < 1e-6, -size.min(), k0 * (k0 - 1) / np.maximum(k1, 1e-9))
    if s == "box":
        if "taper" in p:  # [x, y] scale of the +z end
            t = np.clip(Y[:, 2] / size[2] * 0.5 + 0.5, 0, 1)
            Y = Y / np.stack([1 + (p["taper"][0] - 1) * t, 1 + (p["taper"][1] - 1) * t, np.ones_like(t)], 1)
        rd = p.get("round", 0.01)
        q = np.abs(Y) - size + rd
        return np.linalg.norm(np.maximum(q, 0), axis=1) + np.minimum(q.max(1), 0) - rd
    raise SystemExit(f"unknown shape {s}")


def smin(a, b, k):
    if k <= 0:
        return np.minimum(a, b)
    h = np.maximum(k - np.abs(a - b), 0) / k
    return np.minimum(a, b) - h * h * k / 4


def smax(a, b, k):
    return -smin(-a, -b, k)


FINE = True  # with the small details (the hero model), or without (the game model)


def shell_field(name, X):
    d = np.full(len(X), 10.0)
    for p in SHELLS[name]["parts"]:
        if p.get("fine") and not FINE:
            continue
        s, k = solid(p, X), p.get("blend", 0.0)
        op = p.get("op", "add")
        d = smin(d, s, k) if op == "add" else smax(d, -s, k) if op == "cut" else smax(d, s, k)
    return d


def gradient(name, X, e=0.0015):
    g = np.stack([shell_field(name, X + e * np.eye(3)[i]) - shell_field(name, X - e * np.eye(3)[i]) for i in range(3)], 1)
    return g / (2 * e)


def onto(name, X, steps):
    """Pull points onto the exact surface."""
    for _ in range(steps):
        g = gradient(name, X)
        d = shell_field(name, X)[:, None]
        X = X - np.clip(d / np.maximum((g * g).sum(1, keepdims=True), 0.2), -0.01, 0.01) * g
    return X


# --- surfaces ----------------------------------------------------------------------------------------------------------
def dense(name):
    """The shell's surface at its voxel size, evaluated only near it."""
    vox = SHELLS[name].get("voxel", 0.006)
    axis = np.arange(-0.75, 1.05, 0.03)
    C = np.stack(np.meshgrid(axis, axis, axis, indexing="ij"), -1).reshape(-1, 3)
    near = C[shell_field(name, C) < 0.06]
    lo, hi = near.min(0) - 0.04, near.max(0) + 0.04
    dims = np.ceil((hi - lo) / vox).astype(int) + 1
    field = np.empty(int(np.prod(dims)), np.float32)
    idx = np.arange(len(field))
    for part in np.array_split(idx, max(1, len(idx) // 400000)):
        field[part] = shell_field(name, lo + np.stack(np.unravel_index(part, dims), 1) * vox)
    grid = openvdb.FloatGrid(3 * vox)
    grid.copyFromArray(np.clip(field.reshape(dims), -3 * vox, 3 * vox))
    v, q = grid.convertToQuads(0.0)
    v = np.asarray(v, float) * vox + lo
    q = np.asarray(q, int)
    return onto(name, v, 2), np.concatenate([q[:, [0, 1, 2]], q[:, [0, 2, 3]]])


def reduced(name, V, F, target):
    """Collapse to a triangle count."""
    if len(F) <= target:
        return V, F
    me = bpy.data.meshes.new("d")
    me.from_pydata(V.tolist(), [], F.tolist())
    ob = bpy.data.objects.new("d", me)
    bpy.context.scene.collection.objects.link(ob)
    bpy.context.view_layer.objects.active = ob
    m = ob.modifiers.new("d", "DECIMATE")
    m.ratio = target / len(F)
    ev = ob.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
    ev.calc_loop_triangles()
    v = np.array([p.co[:] for p in ev.vertices])
    f = np.array([t.vertices[:] for t in ev.loop_triangles])
    bpy.data.objects.remove(ob, do_unlink=True)
    return v, f


def finish(name, V, F):
    sh = SHELLS[name]
    N = gradient(name, V)
    N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9)
    if np.einsum("ij,ij->i", np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]), N[F].sum(1)).sum() < 0:
        F = F[:, ::-1]
    C = np.tile(lin(sh["color"]), (len(V), 1))
    K = np.zeros((len(V), len(IDS)))  # how much of each swatch
    K[:, IDS.index(sh["color"])] = 1
    for p in sh["paint"]:
        k = np.clip(0.5 - solid(p, V) / p.get("soft", 0.012), 0, 1)[:, None]
        C = C * (1 - k) + lin(p["color"]) * k
        K *= 1 - k
        K[:, IDS.index(p["color"])] += k[:, 0]
    # Weights: how close each bone's parts are, softened over "skin" metres.
    D = np.full((len(V), len(NAMES)), 9.0)
    for p in sh["parts"]:
        if p.get("op", "add") == "add" and "bone" in p and (FINE or not p.get("fine")):
            j = NAMES.index(p["bone"])
            D[:, j] = np.minimum(D[:, j], np.min([solid(w, V) for w in p["within"]], 0) if p["shape"] == "cover" else solid(p, V))
    W = np.exp(-(D - D.min(1, keepdims=True)) / sh.get("skin", 0.012))
    W[W < 0.03] = 0
    return dict(V=V, N=N, C=C, K=K, W=W / W.sum(1, keepdims=True), F=F, glow=sh.get("glow", False))


def flat(items):
    """The game model: one surface per swatch, each triangle in the colour that covers most of it."""
    out = []
    for s in (join(g) for g in ([i for i in items if not i["glow"]], [i for i in items if i["glow"]]) if g):
        pick = s["K"][s["F"]].sum(1).argmax(1)
        for j in np.unique(pick):
            used, F = np.unique(s["F"][pick == j], return_inverse=True)
            out.append({**{k: s[k][used] for k in "VNW"}, "C": np.tile(lin(IDS[j]), (len(used), 1)), "F": F.reshape(-1, 3), "glow": s["glow"], "swatch": IDS[j]})
    return out


def join(items):
    off = np.cumsum([0] + [len(i["V"]) for i in items])
    return {**{k: np.vstack([i[k] for i in items]) for k in "VNCKW"}, "F": np.vstack([i["F"] + o for i, o in zip(items, off)]), "glow": items[0]["glow"]}


# --- write -------------------------------------------------------------------------------------------------------------
CT = {5121: np.uint8, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}


def rest():
    """Per bone: its rest frame (y along the bone), as a 4x4 in the model's frame."""
    out = []
    for b in BONES:
        y = np.array(b["to"], float) - np.array(b["at"], float)
        y /= np.linalg.norm(y)
        z = np.array([0, 0, 1.0]) if abs(y[2]) < 0.9 else np.array([0, -np.sign(y[2]), 0.0])
        x = np.cross(y, z)
        x /= np.linalg.norm(x)
        m = np.eye(4)
        m[:3, 0], m[:3, 1], m[:3, 2], m[:3, 3] = x, y, np.cross(x, y), b["at"]
        out.append(m)
    return out


def quat(m):
    w = np.sqrt(max(0, 1 + m[0, 0] + m[1, 1] + m[2, 2])) / 2
    x = np.sqrt(max(0, 1 + m[0, 0] - m[1, 1] - m[2, 2])) / 2
    y = np.sqrt(max(0, 1 - m[0, 0] + m[1, 1] - m[2, 2])) / 2
    z = np.sqrt(max(0, 1 - m[0, 0] - m[1, 1] + m[2, 2])) / 2
    q = np.array([np.copysign(x, m[2, 1] - m[1, 2]), np.copysign(y, m[0, 2] - m[2, 0]), np.copysign(z, m[1, 0] - m[0, 1]), w])
    return (q / np.linalg.norm(q)).tolist()


def write(path, surfaces):
    out, views, accs = bytearray(), [], []

    def add(arr, typ, comp, target=None, bounds=False, norm=False):
        arr = np.ascontiguousarray(arr, CT[comp])
        while len(out) % 4:
            out.append(0)
        views.append({"buffer": 0, "byteOffset": len(out), "byteLength": arr.nbytes, **({"target": target} if target else {})})
        out.extend(arr.tobytes())
        d = {"bufferView": len(views) - 1, "componentType": comp, "count": len(arr), "type": typ}
        if bounds:
            d["min"], d["max"] = arr.min(0).tolist(), arr.max(0).tolist()
        if norm:
            d["normalized"] = True
        accs.append(d)
        return len(accs) - 1

    prims, mats = [], []
    for s in surfaces:
        top = np.argsort(-s["W"], 1, kind="stable")[:, :4]
        ww = np.take_along_axis(s["W"], top, 1)
        ww /= ww.sum(1, keepdims=True)
        top[ww == 0] = 0
        att = {"POSITION": add(s["V"], "VEC3", 5126, 34962, True), "NORMAL": add(s["N"], "VEC3", 5126, 34962),
               "JOINTS_0": add(top, "VEC4", 5121, 34962), "WEIGHTS_0": add(ww, "VEC4", 5126, 34962)}
        m = {"name": "sculpt_glow" if s["glow"] else "sculpt", "pbrMetallicRoughness": {"metallicFactor": 0, "roughnessFactor": 1}}
        if "swatch" in s:
            m["name"] = "pal_" + s["swatch"]
            m["pbrMetallicRoughness"]["baseColorFactor"] = [*lin(s["swatch"]).tolist(), 1]
        else:
            col = np.clip(np.round(np.hstack([s["C"], np.ones((len(s["V"]), 1))]) * 65535), 0, 65535)
            att["COLOR_0"] = add(col, "VEC4", 5123, 34962, norm=True)
        if s["glow"]:
            m["emissiveFactor"] = s["C"][0].tolist()
        mats.append(m)
        prims.append({"attributes": att, "indices": add(s["F"].reshape(-1, 1), "SCALAR", 5125, 34963), "material": len(mats) - 1})
    R = rest()
    nodes = []
    for i, b in enumerate(BONES):
        m = R[i] if "parent" not in b else np.linalg.inv(R[NAMES.index(b["parent"])]) @ R[i]
        kids = [k for k, c in enumerate(BONES) if c.get("parent") == b["name"]]
        nodes.append({"name": b["name"], "translation": m[:3, 3].tolist(), "rotation": quat(m), **({"children": kids} if kids else {})})
    nodes += [{"name": "body_mesh", "mesh": 0, "skin": 0}, {"name": "creature", "children": [0, len(BONES)]}]
    ibm = add(np.stack([np.linalg.inv(m).T.reshape(16) for m in R]), "MAT4", 5126)
    while len(out) % 4:
        out.append(0)
    G = {"asset": {"version": "2.0", "generator": "evolve sculpt.py"}, "scene": 0, "scenes": [{"nodes": [len(nodes) - 1]}], "nodes": nodes,
         "meshes": [{"name": "body_mesh", "primitives": prims}], "materials": mats, "accessors": accs, "bufferViews": views,
         "skins": [{"name": "creature", "joints": list(range(len(BONES))), "skeleton": 0, "inverseBindMatrices": ibm}], "buffers": [{"byteLength": len(out)}]}
    js = json.dumps(G, separators=(",", ":")).encode()
    js += b" " * (-len(js) % 4)
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(struct.pack("<III", 0x46546C67, 2, 28 + len(js) + len(out)) + struct.pack("<II", len(js), 0x4E4F534A) + js + struct.pack("<II", len(out), 0x004E4942) + bytes(out))
    lo, hi = np.min([s["V"].min(0) for s in surfaces], 0), np.max([s["V"].max(0) for s in surfaces], 0)
    print(f"SCULPT {path.name}: {sum(len(s['F']) for s in surfaces)} tris, {len(BONES)} bones, {path.stat().st_size // 1024} KB, {np.round(lo, 3)} to {np.round(hi, 3)}")


def halved(V, F):
    """The mesh with an exact edge loop along x = 0, so two colours can meet in a straight line."""
    import bmesh
    me = bpy.data.meshes.new("h")
    me.from_pydata(V.tolist(), [], F.tolist())
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.bisect_plane(bm, geom=list(bm.verts) + list(bm.edges) + list(bm.faces), plane_co=(0, 0, 0), plane_no=(1, 0, 0), dist=2e-3)
    for v in bm.verts:
        if abs(v.co.x) < 2.1e-3:
            v.co.x = 0
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bmesh.ops.dissolve_degenerate(bm, edges=bm.edges, dist=1e-5)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bm.verts.index_update()
    return np.array([v.co[:] for v in bm.verts]), np.array([[v.index for v in f.verts] for f in bm.faces])


def player(dest):
    """One mesh, one pal_master material (each triangle sits in its swatch's cell), and the sidecars rig.py reads."""
    pal = json.loads((ROOT / "tools/assetgen/data/palettes/master.json").read_text(encoding="utf-8"))
    cols, px = pal["columns"], pal["swatch_px"]
    rows = -(-len(IDS) // cols)
    share = sum(s.get("share", 1) for s in SHELLS.values())
    done = []
    for n, sh in SHELLS.items():
        V, F = reduced(n, *dense(n), int(spec["tris"] * sh.get("share", 1) / share))
        if "split" in sh:
            V, F = halved(V, F)
        s = finish(n, V, F)
        if "split" in sh:
            s["K"][:] = 0
            s["K"][s["V"][:, 0] > 1e-5, IDS.index(sh["split"])] = 1
            s["K"][s["V"][:, 0] < -1e-5, IDS.index(sh["color"])] = 1
        done.append(s)
    s = join(done)
    low = s["V"][:, 1].min()
    s["V"][:, 1] -= low  # feet on the ground
    pick = s["K"][s["F"]].sum(1).argmax(1)
    image = bpy.data.images.new("pal_master", cols * px, rows * px, alpha=False)
    grid = np.ones((rows * px, cols * px, 4), np.float32)
    for i, name in enumerate(IDS):
        r, c = divmod(i, cols)
        grid[(rows - r - 1) * px:(rows - r) * px, c * px:(c + 1) * px, :3] = [int(SWATCH[name][k:k + 2], 16) / 255 for k in (1, 3, 5)]
    image.pixels[:] = grid.ravel()
    image.pack()
    mat = bpy.data.materials.new("pal_master")
    mat.use_nodes = True
    bsdf, tex = mat.node_tree.nodes["Principled BSDF"], mat.node_tree.nodes.new("ShaderNodeTexImage")
    tex.image, tex.interpolation = image, "Closest"
    mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value, bsdf.inputs["Metallic"].default_value = 1.0, 0.0
    zup = lambda a: np.stack([a[:, 0], -a[:, 2], a[:, 1]], 1)
    me = bpy.data.meshes.new("body")
    me.from_pydata(zup(s["V"]).tolist(), [], s["F"].tolist())
    uv = me.uv_layers.new(name="UVMap")
    cells = np.stack([(pick % cols + 0.5) / cols, (rows - pick // cols - 0.5) / rows], 1)
    uv.data.foreach_set("uv", np.repeat(cells, 3, 0).astype(np.float32).ravel())
    me.materials.append(mat)
    me.shade_smooth()
    me.normals_split_custom_set_from_vertices(zup(s["N"]).tolist())
    o = bpy.data.objects.new("body", me)
    bpy.context.scene.collection.objects.link(o)
    o.select_set(True)
    bpy.ops.export_scene.gltf(filepath=str(dest), export_format="GLB", use_selection=True)
    H, W = s["V"][:, 1].max(), np.ptp(s["V"][:, 0])
    np.savez(dest.with_suffix(".joints.npz"), V=zup(s["V"]), W=s["W"], names=np.array([n.replace("_L", ".L").replace("_R", ".R") for n in NAMES]))
    rig = {k: round(float(v / W if k.endswith("_x") else (v - low) / H), 5) for k, v in J.items() if k != "depth"}
    rig.update(no_fit=True, depth=-J.get("depth", 0.0), weights=str(dest.with_suffix(".joints.npz")))
    dest.with_suffix(".joints.json").write_text(json.dumps(rig), encoding="utf-8")
    print(f"SCULPT {dest.name}: {len(s['F'])} tris, {H:.3f} m tall, {W:.3f} wide, {len(set(pick.tolist()))} colours")


bpy.ops.wm.read_factory_settings(use_empty=True)
if J:
    player(Path(argv[1]).resolve())
    sys.exit(0)
models = []
total = sum(s.get("share", 1) for s in SHELLS.values())
for key, budget in (("out", spec["tris"]), ("hero", spec["heroTris"])):
    FINE = key == "hero"
    done = [finish(n, *reduced(n, *dense(n), int(budget * SHELLS[n].get("share", 1) / total))) for n in SHELLS]
    surf = [join(g) for g in ([s for s in done if not s["glow"]], [s for s in done if s["glow"]]) if g] if FINE else flat(done)
    write(ROOT / spec[key], surf)
    models.append(surf)

# --- preview: hero on top, game model below; front, three-quarter, side, back ---------------------------------------------------
if len(argv) > 1:
    sc = bpy.context.scene
    H = max(np.ptp(s["V"], axis=0).max() for s in models[0])
    for row, surf in enumerate(models):
        for s in surf:
            pm = bpy.data.meshes.new("p")
            pm.from_pydata([(x, -z, y) for x, y, z in s["V"].tolist()], [], s["F"].tolist())
            ca = pm.color_attributes.new("Col", "FLOAT_COLOR", "POINT")
            ca.data.foreach_set("color", np.hstack([s["C"], np.ones((len(s["V"]), 1))]).astype(np.float32).ravel())
            pm.shade_smooth()
            pm.normals_split_custom_set_from_vertices([(x, -z, y) for x, y, z in s["N"].tolist()])
            for k, yaw in enumerate((0, 0.7, 1.571, 2.6)):
                o = bpy.data.objects.new("p", pm)
                o.rotation_euler = (0.3, 0, 0)
                o.rotation_mode = "XYZ"
                from mathutils import Matrix
                o.matrix_world = Matrix.Translation(((k - 1.5) * H * 1.12, 0, -row * H * 1.1)) @ Matrix.Rotation(0.28, 4, "X") @ Matrix.Rotation(yaw, 4, "Z")
                sc.collection.objects.link(o)
    cam = bpy.data.objects.new("c", bpy.data.cameras.new("c"))
    cam.data.type, cam.data.ortho_scale = "ORTHO", H * 4.6
    cam.location, cam.rotation_euler = (0, -10, -H * 0.08), (1.5708, 0, 0)
    sc.collection.objects.link(cam)
    sc.camera = cam
    sc.render.engine = "BLENDER_WORKBENCH"
    sc.display.shading.color_type, sc.display.shading.light = "VERTEX", "STUDIO"
    sc.view_settings.view_transform = "Standard"
    sc.world = bpy.data.worlds.new("w")
    sc.display.shading.background_type = "VIEWPORT"
    sc.display.shading.background_color = (0.12, 0.13, 0.15)
    sc.render.resolution_x, sc.render.resolution_y = 1800, 900
    sc.render.filepath = argv[1]
    bpy.ops.render.render(write_still=True)
