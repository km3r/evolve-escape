"""Blender headless: a high-detail "hero" version of a shipped rigged GLB, for close cameras (the main menu scene).

blender --background --factory-startup --python hero.py -- spec.json [preview.png]

The in-game models are built for a camera 30 m away: 300-4,000 triangles, with torn seams and blurry region edges up
close. This keeps the approved design and rebuilds only the surface:
- Shape: a distance grid of the source, closed morphologically (cracks and holes up to 2 x "close" voxels), meshed and
  Taubin smoothed (no shrinking), so facets disappear. "round" eases a lumpy head toward an ellipsoid.
- Colour: every flat colour of the source becomes a smooth field over the new surface; the strongest field wins, so
  region borders are clean curves. Stored as vertex colours (no texture). "paint" adds analytic regions, "drop" removes
  a source colour inside a shape (painted eyes, replaced by real ones under "parts").
- Rig: skin weights are interpolated from the source; skeleton, bind poses and clips are copied byte for byte, so the
  client's gait, aim and creature code drive a hero model exactly like the game model.

Spec (art-src/hero/<name>.json): source, out, detail (voxels along the height), close (voxels; core = radii in voxels,
for models with an opening too wide to close), smooth and colourSmooth (passes), round,
paint / drop / parts (all in the source model's own frame: +Z forward, feet at y 0). Deterministic: no random input.
"""

import hashlib
import json
import struct
import sys
import tempfile
from pathlib import Path

import bpy
import numpy as np
import openvdb
from mathutils import Vector
from mathutils.bvhtree import BVHTree

argv = sys.argv[sys.argv.index("--") + 1:]
ROOT = Path(__file__).resolve().parents[3]
spec = json.loads(Path(argv[0]).read_text(encoding="utf-8"))
SRC, OUT = ROOT / spec["source"], ROOT / spec["out"]
CT = {5121: np.uint8, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}
NC = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}

blob = SRC.read_bytes()
jn = struct.unpack("<I", blob[12:16])[0]
G = json.loads(blob[20:20 + jn])
BIN = blob[28 + jn:]


def view_bytes(i):
    v = G["bufferViews"][i]
    o = v.get("byteOffset", 0)
    return BIN[o:o + v["byteLength"]]


def acc(i):
    a = G["accessors"][i]
    n, t = NC[a["type"]], CT[a["componentType"]]
    v = G["bufferViews"][a["bufferView"]]
    raw = view_bytes(a["bufferView"])[a.get("byteOffset", 0):]
    stride = v.get("byteStride") or n * np.dtype(t).itemsize
    rows = np.frombuffer(raw, np.uint8, count=stride * (a["count"] - 1) + n * np.dtype(t).itemsize)
    idx = np.arange(a["count"])[:, None] * stride + np.arange(n * np.dtype(t).itemsize)
    return np.frombuffer(rows[idx].tobytes(), t).reshape(a["count"], n)


def srgb(hexs):
    return np.array([int(hexs.lstrip("#")[i:i + 2], 16) / 255 for i in (0, 2, 4)])


def lin(c):
    c = np.asarray(c, float)
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def unlin(c):
    c = np.asarray(c, float)
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * np.maximum(c, 1e-9) ** (1 / 2.4) - 0.055)


_img = {}


def image(i):
    if i not in _img:
        im = G["images"][i]
        p = Path(bpy.app.tempdir) / f"hero_{i}.png"
        p.write_bytes(view_bytes(im["bufferView"]))
        b = bpy.data.images.load(str(p))
        b.colorspace_settings.name = "Non-Color"
        a = np.array(b.pixels[:], np.float32).reshape(b.size[1], b.size[0], -1)[::-1, :, :3]
        _img[i] = a
    return _img[i]


# --- read the source ---------------------------------------------------------------------------------------------------
joints = len(G["skins"][0]["joints"]) if G.get("skins") else 0
P, T, W, UV, TM = [], [], [], [], []
glow = []  # emissive surfaces (hostile eyes) are carried over as their own surface
base = 0
for prim in G["meshes"][0]["primitives"]:
    at = prim["attributes"]
    p = acc(at["POSITION"]).astype(float)
    t = acc(prim["indices"]).reshape(-1, 3).astype(int)
    w = np.zeros((len(p), max(joints, 1)))
    if joints:
        J, WW = acc(at["JOINTS_0"]).astype(int), acc(at["WEIGHTS_0"]).astype(float)
        for k in range(4):
            np.add.at(w, (np.arange(len(p)), J[:, k]), WW[:, k])
    mat = G["materials"][prim["material"]]
    if any(mat.get("emissiveFactor", [0])) and not spec.get("dropGlow"):
        glow.append((p, t, w, mat))
    uv = acc(at["TEXCOORD_0"]).astype(float) if "TEXCOORD_0" in at else np.zeros((len(p), 2))
    P.append(p); W.append(w); UV.append(uv); T.append(t + base)
    TM += [prim["material"]] * len(t)
    base += len(p)
P, W, UV, T, TM = np.vstack(P), np.vstack(W), np.vstack(UV), np.vstack(T), np.array(TM)
H = P[:, 1].max() - P[:, 1].min()


def sample(tri, bary):
    """The source's flat colour (sRGB) at points on its triangles."""
    out = np.zeros((len(tri), 3))
    for m in np.unique(TM[tri]):
        sel = TM[tri] == m
        pbr = G["materials"][m]["pbrMetallicRoughness"]
        c = np.tile(unlin(pbr.get("baseColorFactor", [1, 1, 1, 1])[:3]), (sel.sum(), 1))
        if "baseColorTexture" in pbr:
            im = image(G["textures"][pbr["baseColorTexture"]["index"]]["source"])
            uv = (UV[T[tri[sel]]] * bary[sel][:, :, None]).sum(1) % 1.0
            h, wd = im.shape[:2]
            c = im[np.clip((uv[:, 1] * h).astype(int), 0, h - 1), np.clip((uv[:, 0] * wd).astype(int), 0, wd - 1)]
        out[sel] = c
    return out


# --- remesh ------------------------------------------------------------------------------------------------------------
bpy.ops.wm.read_factory_settings(use_empty=True)
vox = H / spec.get("detail", 180)
bvh = BVHTree.FromPolygons([Vector(p) for p in P], T.tolist())


def distances(tree, reach, at):
    """Distance to a surface at grid cells, capped at reach."""
    return np.array([(tree.find_nearest(Vector(p), reach)[3] or reach) for p in at], np.float32)


def mesh_at(field, lo, iso, background):
    grid = openvdb.FloatGrid(background)
    grid.copyFromArray(field)
    v, q = grid.convertToQuads(iso)
    return np.asarray(v, float) * vox + lo, np.asarray(q, int)


def pieces(count, e):
    """Connected-component label per vertex."""
    lab = np.arange(count)
    while True:
        nl = lab.copy()
        np.minimum.at(nl, e[:, 0], lab[e[:, 1]])
        np.minimum.at(nl, e[:, 1], lab[e[:, 0]])
        nl = nl[nl]
        if (nl == lab).all():
            return lab
        lab = nl


def edges(q):
    return np.unique(np.sort(np.concatenate([q[:, [0, 1]], q[:, [1, 2]], q[:, [2, 3]], q[:, [3, 0]]]), 1), axis=0)


def grown(m):
    g = m.copy()
    for ax in range(3):
        a, b = [slice(None)] * 3, [slice(None)] * 3
        a[ax], b[ax] = slice(1, None), slice(None, -1)
        g[tuple(a)] |= m[tuple(b)]
        g[tuple(b)] |= m[tuple(a)]
    return g


def outside(far):
    """The cells of far reachable from the grid's border."""
    out = np.zeros_like(far)
    for ax in range(3):
        for side in (0, -1):
            out[tuple(side if k == ax else slice(None) for k in range(3))] = True
    out &= far
    while True:
        g = grown(out) & far
        if (g == out).all():
            return out
        out = g


def solid():
    """Morphological closing: go out by r, keep the outermost shell, come back in by r. Holes up to 2r close and inner
    walls (generated models are often double-walled) vanish; convex surfaces stay exactly where they were."""
    r = spec.get("close", 2.5) * vox
    reach = max([r + 2 * vox] + [k * vox for k in spec.get("core", [])])
    lo = P.min(0) - reach - 2 * vox
    dims = np.ceil((P.max(0) + reach + 2 * vox - lo) / vox).astype(int) + 1
    near = np.zeros(dims, bool)
    for t3 in P[T]:
        i0, i1 = np.floor((t3.min(0) - reach - lo) / vox).astype(int), np.ceil((t3.max(0) + reach - lo) / vox).astype(int) + 1
        near[i0[0]:i1[0], i0[1]:i1[1], i0[2]:i1[2]] = True
    ix = np.argwhere(near)
    at = lo + ix * vox
    d = np.full(dims, reach, np.float32)
    d[tuple(ix.T)] = distances(bvh, reach, at)
    if "core" in spec:
        # An opening too wide to close (the Brute's belly): regions this far from any surface are surely outside or
        # surely inside; both grow through the free cells and meet across the opening.
        # Several radii: a wide one for the leaky body, a small one for thin limbs (closed, so nothing leaks there).
        o, c = np.zeros(dims, bool), np.zeros(dims, bool)
        for radius in sorted(spec["core"], reverse=True):
            far = d >= radius * vox - 1e-6
            reached = outside(far)
            c |= far & ~reached
            o |= reached & ~c if radius == max(spec["core"]) else False
        for free in (d > 0.7 * vox, np.ones_like(far)):
            while True:
                o2 = o | (grown(o) & free & ~c)
                c2 = c | (grown(c) & free & ~o2)
                if (o2 == o).all() and (c2 == c).all():
                    break
                o, c = o2, c2
        v, q = mesh_at(np.where(c, -1, 1) * np.minimum(d, 2 * vox).astype(np.float32), lo, 0.0, 2 * vox)
        return v, np.concatenate([q[:, [0, 1, 2]], q[:, [0, 2, 3]]]), edges(q)
    sv, sq = mesh_at(d, lo, r, reach)
    lab = pieces(len(sv), edges(sq))
    q = sq[lab[sq[:, 0]] == lab[sv[:, 1].argmax()]]  # the shell that holds the highest point is the outer one
    shell = BVHTree.FromPolygons([Vector(p) for p in sv], q.tolist())
    # Outside, the distance to the source is exact; within, the shell decides (r minus the distance to it).
    phi = np.full(dims, 2 * vox, np.float32)
    phi[tuple(ix.T)] = np.clip(r - distances(shell, reach, at), -2 * vox, 2 * vox)
    # Far cells: outside if reachable from the border, else solid (so hollow models get no inner wall).
    far = d > r
    out = outside(far)
    phi[far] = -2 * vox
    phi[out] = 2 * vox
    v, q = mesh_at(phi, lo, 0.0, 2 * vox)
    return v, np.concatenate([q[:, [0, 1, 2]], q[:, [0, 2, 3]]]), edges(q)


# The solid depends only on the source, detail and close: cached in the temp folder, so tuning the rest of a spec is quick.
cache = Path(tempfile.gettempdir()) / f"evolve-hero-{hashlib.sha256(blob + repr((spec.get('detail', 180), spec.get('close', 2.5), spec.get('core'), 'closing-2')).encode()).hexdigest()[:16]}.npz"
if cache.exists():
    with np.load(cache) as z:
        V, F, E = z["V"], z["F"], z["E"]
else:
    V, F, E = solid()
    np.savez(cache, V=V, F=F, E=E)

# Keep the body: drop specks and any enclosed pocket.
lab = pieces(len(V), E)
top = lab[V[:, 1].argmax()]
ids, cnt = np.unique(lab, return_counts=True)
def volume(i):
    """Signed volume of a piece: an inner wall is wound inside out, so its sign differs from the body's."""
    f = F[lab[F[:, 0]] == i]
    return np.einsum("ij,ij->i", V[f[:, 0]], np.cross(V[f[:, 1]], V[f[:, 2]])).sum()


sign = np.sign(volume(top))
good = np.isin(lab, [i for i, c in zip(ids, cnt) if c >= spec.get("minPiece", 0.01) * len(V) and np.sign(volume(i)) == sign])
new = np.cumsum(good) - 1
F = new[F[good[F].all(1)]]
E = new[E[good[E].all(1)]]
V = V[good]
n = len(V)
deg = np.maximum(np.bincount(E.ravel(), minlength=n), 1)[:, None]


def blur(X):
    s = np.zeros_like(X)
    for c in range(X.shape[1]):
        s[:, c] = np.bincount(E[:, 0], X[E[:, 1], c], n) + np.bincount(E[:, 1], X[E[:, 0], c], n)
    return s / deg


for r in spec.get("round", []):  # a lumpy big shape (a toy head) eased toward the ellipsoid it was meant to be
    q = (V - np.array(r["center"])) / np.array(r["size"])
    l = np.linalg.norm(q, axis=1)[:, None]
    k = r.get("amount", 0.7) * np.clip((V[:, 1:2] - r["above"]) / r.get("fade", 0.08), 0, 1)
    V += k * (q / np.maximum(l, 1e-6) - q) * np.array(r["size"])
for _ in range(spec.get("smooth", 200)):  # Taubin: smooth, then push back out, so thin limbs don't shrink
    V += 0.5 * (blur(V) - V)
    V -= 0.51 * (blur(V) - V)
V[:, 1] = np.maximum(V[:, 1], P[:, 1].min())  # feet stay flat on the floor

# --- skin weights and colours from the nearest source point ----------------------------------------------------------------
tri, hit = np.zeros(n, int), np.zeros((n, 3))
for i, v in enumerate(V):
    loc, _, k, _ = bvh.find_nearest(Vector(v))
    tri[i], hit[i] = k, loc
a, b, c = P[T[tri, 0]], P[T[tri, 1]], P[T[tri, 2]]
v0, v1, v2 = b - a, c - a, hit - a
d00, d01, d11, d20, d21 = (v0 * v0).sum(1), (v0 * v1).sum(1), (v1 * v1).sum(1), (v2 * v0).sum(1), (v2 * v1).sum(1)
den = np.where(np.abs(d00 * d11 - d01 * d01) < 1e-18, 1, d00 * d11 - d01 * d01)
bv, bw = (d11 * d20 - d01 * d21) / den, (d00 * d21 - d01 * d20) / den
bary = np.clip(np.stack([1 - bv - bw, bv, bw], 1), 0, 1)
bary /= bary.sum(1, keepdims=True)
SW = (W[T[tri]] * bary[:, :, None]).sum(1)
for _ in range(spec.get("weightSmooth", 6)):
    SW = 0.5 * SW + 0.5 * blur(SW)


def shape(s, X):
    """Signed: < 0 inside. ellipsoid {center, size (radii)}, box {center, size (half)}, capsule {from, to, radius}; all optionally mirrored in x."""
    Y = X.copy()
    if s.get("mirror"):
        Y[:, 0] = np.abs(Y[:, 0])
    if s.get("shape") == "capsule":
        a_, d_ = np.array(s["from"]), np.array(s["to"]) - np.array(s["from"])
        k_ = np.clip(((Y - a_) @ d_) / (d_ @ d_), 0, 1)[:, None]
        return np.linalg.norm(Y - a_ - k_ * d_, axis=1) - s["radius"]
    q = (Y - np.array(s["center"])) / np.array(s["size"])
    r = np.linalg.norm(q, axis=1) if s.get("shape", "ellipsoid") == "ellipsoid" else np.abs(q).max(1)
    return (r - 1) * min(s["size"])


rgb = np.minimum(np.round(sample(tri, bary) * 255 / 4) * 4, 255) / 255
pal, inv = np.unique(rgb, axis=0, return_inverse=True)
inv = inv.ravel()
share = np.bincount(inv, minlength=len(pal)) / n
keep = np.where(share >= spec.get("minColor", 0.004))[0]
M = np.zeros((n, len(keep)))
for k, i in enumerate(keep):
    M[inv == i, k] = 1
for d in spec.get("drop", []):  # a source colour that doesn't belong inside this shape
    k = np.argmin(np.abs(pal[keep] - srgb(d["color"])).sum(1))
    M[shape(d, V) < 0, k] = 0
for _ in range(400):  # unlabelled vertices take their neighbours' colour
    empty = M.sum(1) < 1e-6
    if not empty.any():
        break
    M[empty] = blur(M)[empty]
for _ in range(spec.get("colourSmooth", 40)):
    M = 0.4 * M + 0.6 * blur(M)
order = np.sort(M, 1)
hard = np.clip((M - order[:, -1:]) / spec.get("edge", 0.12) + 1, 0, 1)  # the winner, with a narrow blend at borders
hard /= hard.sum(1, keepdims=True)
remap = {k.lower(): v for k, v in spec.get("recolor", {}).items()}
cols = np.array([srgb(remap.get("#%02x%02x%02x" % tuple(int(round(x * 255)) for x in pal[i]), "#%02x%02x%02x" % tuple(int(round(x * 255)) for x in pal[i]))) for i in keep])
print("HERO colours", ["#%02x%02x%02x %.3f" % (*[int(round(x * 255)) for x in pal[i]], share[i]) for i in keep])
C = hard @ lin(cols)
for p in spec.get("paint", []):  # analytic regions: clean stripes, soles, visors
    s = shape(p, V)
    k = np.clip(0.5 - s / vox, 0, 1)[:, None]
    if "over" in p:  # only on top of this source colour
        k = k * hard[:, [np.argmin(np.abs(pal[keep] - srgb(p["over"])).sum(1))]]
    C = C * (1 - k) + lin(srgb(p["color"])) * k


def normals(X, tris):
    fn = np.cross(X[tris[:, 1]] - X[tris[:, 0]], X[tris[:, 2]] - X[tris[:, 0]])
    N = np.stack([sum(np.bincount(tris[:, k], fn[:, c], len(X)) for k in range(3)) for c in range(3)], 1)
    return N / np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-12)


# Outward winding (signed volume), whatever the source was.
if np.einsum("ij,ij->i", V[F[:, 0]], np.cross(V[F[:, 1]], V[F[:, 2]])).sum() < 0:
    F = F[:, ::-1]
surfaces = [dict(V=V, N=normals(V, F), C=C, W=SW, F=F, glow=None)]

# --- extra parts: smooth ellipsoids and rounded boxes riding on one bone (eyes, visors) ------------------------------------
names = [G["nodes"][i]["name"] for i in G["skins"][0]["joints"]] if joints else []
parts = {}
for pt in spec.get("parts", []):
    for sx in ((1, -1) if pt.get("mirror") else (1,)):
        nu, nv = 40, 24
        u, w_ = np.meshgrid(np.arange(nu) / nu * 2 * np.pi, np.arange(nv + 1) / nv * np.pi - np.pi / 2)
        e = pt.get("round", 1.0)  # superellipsoid: 1 = ellipsoid, towards 0 = box

        def f(x):
            return np.sign(x) * np.abs(x) ** e
        X = np.stack([f(np.cos(w_)) * f(np.cos(u)), f(np.sin(w_)), f(np.cos(w_)) * f(np.sin(u))], -1).reshape(-1, 3)
        q = np.arange(nu * nv).reshape(nv, nu)
        r = np.roll(q, -1, 1)
        tr = np.concatenate([np.stack([q, q + nu, r], -1).reshape(-1, 3), np.stack([r, q + nu, r + nu], -1).reshape(-1, 3)])
        nrm = np.sign(X) * np.abs(X) ** (2 / max(e, 0.05) - 1)
        X = X * np.array(pt["size"])
        nrm = nrm / np.array(pt["size"])
        for ax, deg_ in enumerate(pt.get("rotate", [0, 0, 0])):
            an = np.radians(deg_)
            i, j = [(1, 2), (2, 0), (0, 1)][ax]
            R = np.eye(3)
            R[i, i] = R[j, j] = np.cos(an); R[i, j] = -np.sin(an); R[j, i] = np.sin(an)
            X, nrm = X @ R.T, nrm @ R.T
        X = X + np.array(pt["center"])
        if sx < 0:
            X, nrm, tr = X * [-1, 1, 1], nrm * [-1, 1, 1], tr[:, ::-1]
        if np.einsum("ij,ij->i", X[tr[:, 0]] - X.mean(0), np.cross(X[tr[:, 1]] - X.mean(0), X[tr[:, 2]] - X.mean(0))).sum() < 0:
            tr = tr[:, ::-1]
        WW = np.zeros((len(X), max(joints, 1)))
        WW[:, names.index(pt["bone"]) if joints else 0] = 1
        nrm = nrm / np.maximum(np.linalg.norm(nrm, axis=1, keepdims=True), 1e-12)
        parts.setdefault(pt["color"] if pt.get("glow") else None, []).append((X, nrm, np.tile(lin(srgb(pt["color"])), (len(X), 1)), WW, tr))
for key, items in parts.items():
    off = np.cumsum([0] + [len(i[0]) for i in items])
    s = dict(V=np.vstack([i[0] for i in items]), N=np.vstack([i[1] for i in items]), C=np.vstack([i[2] for i in items]),
             W=np.vstack([i[3] for i in items]), F=np.vstack([i[4] + o for i, o in zip(items, off)]), glow=key)
    if key is None:
        m = surfaces[0]
        s["F"] = s["F"] + len(m["V"])
        surfaces[0] = {k: (np.vstack([m[k], s[k]]) if k != "glow" else None) for k in m}
    else:
        surfaces.append(s)
# Emissive source surfaces (glowing eye bands) come back as a thin shell over the same region of the new surface.
if glow and not spec.get("dropGlow"):
    m0 = surfaces[0]
    for hexc in {"#%02x%02x%02x" % tuple(int(round(x * 255)) for x in unlin(g[3]["pbrMetallicRoughness"]["baseColorFactor"][:3])) if "baseColorFactor" in g[3]["pbrMetallicRoughness"] else "#ff2d55" for g in glow}:
        k = np.argmin(np.abs(pal[keep] - srgb(hexc)).sum(1))
        f = F[(hard[:, k][F] > 0.5).all(1)]
        used, fi = np.unique(f, return_inverse=True)
        surfaces.append(dict(V=V[used] + m0["N"][used] * vox * 0.35, N=m0["N"][used], C=np.tile(lin(srgb(hexc)), (len(used), 1)), W=SW[used], F=fi.reshape(-1, 3), glow=hexc))

# --- write: nodes, skins and clips as they were; new surfaces --------------------------------------------------------------
out, views, accs = bytearray(), [], []


def put(raw, target=None):
    while len(out) % 4:
        out.append(0)
    views.append({"buffer": 0, "byteOffset": len(out), "byteLength": len(raw), **({"target": target} if target else {})})
    out.extend(raw)
    return len(views) - 1


def add(arr, typ, comp, target=None, bounds=False, norm=False):
    arr = np.ascontiguousarray(arr, CT[comp])
    d = {"bufferView": put(arr.tobytes(), target), "componentType": comp, "count": len(arr), "type": typ}
    if bounds:
        d["min"], d["max"] = arr.min(0).tolist(), arr.max(0).tolist()
    if norm:
        d["normalized"] = True
    accs.append(d)
    return len(accs) - 1


moved = {}


def carry(i):
    if i not in moved:
        a = {k: v for k, v in G["accessors"][i].items()}
        d = acc(i)
        a.pop("byteOffset", None)
        a["bufferView"] = put(d.tobytes())
        accs.append(a)
        moved[i] = len(accs) - 1
    return moved[i]


prims, mats, tris = [], [], 0
for s in surfaces:
    att = {"POSITION": add(s["V"], "VEC3", 5126, 34962, True), "NORMAL": add(s["N"], "VEC3", 5126, 34962),
           "COLOR_0": add(np.clip(np.round(np.hstack([s["C"], np.ones((len(s["V"]), 1))]) * 65535), 0, 65535), "VEC4", 5123, 34962, norm=True)}
    if joints:
        top = np.argsort(-s["W"], 1)[:, :4]
        ww = np.take_along_axis(s["W"], top, 1)
        if top.shape[1] < 4:
            pad = 4 - top.shape[1]
            top, ww = np.hstack([top, np.zeros((len(top), pad), int)]), np.hstack([ww, np.zeros((len(ww), pad))])
        ww /= ww.sum(1, keepdims=True)
        top[ww == 0] = 0
        att["JOINTS_0"], att["WEIGHTS_0"] = add(top, "VEC4", 5121, 34962), add(ww, "VEC4", 5126, 34962)
    m = {"name": "hero" if s["glow"] is None else "hero_glow", "pbrMetallicRoughness": {"metallicFactor": 0, "roughnessFactor": 1}}
    if s["glow"]:
        m["emissiveFactor"] = lin(srgb(s["glow"])).tolist()
    mats.append(m)
    prims.append({"attributes": att, "indices": add(s["F"].reshape(-1, 1), "SCALAR", 5125, 34963), "material": len(mats) - 1})
    tris += len(s["F"])
G["meshes"][0]["primitives"] = prims
for sk in G.get("skins", []):
    if "inverseBindMatrices" in sk:
        sk["inverseBindMatrices"] = carry(sk["inverseBindMatrices"])
for an in G.get("animations", []):
    for sm in an["samplers"]:
        sm["input"], sm["output"] = carry(sm["input"]), carry(sm["output"])
G["materials"], G["accessors"], G["bufferViews"] = mats, accs, views
for k in ("images", "textures", "samplers", "extensionsUsed", "extensionsRequired"):
    G.pop(k, None)
while len(out) % 4:
    out.append(0)
G["buffers"] = [{"byteLength": len(out)}]
js = json.dumps(G, separators=(",", ":")).encode()
js += b" " * (-len(js) % 4)
OUT.parent.mkdir(parents=True, exist_ok=True)
OUT.write_bytes(struct.pack("<III", 0x46546C67, 2, 28 + len(js) + len(out)) + struct.pack("<II", len(js), 0x4E4F534A) + js + struct.pack("<II", len(out), 0x004E4942) + bytes(out))
print(f"HERO {OUT.name}: {tris} tris, {OUT.stat().st_size // 1024} KB")

# --- preview: front, three-quarter, back ------------------------------------------------------------------------------------
if len(argv) > 1:
    sc = bpy.context.scene
    for s in surfaces:
        pm = bpy.data.meshes.new("p")
        pm.from_pydata([(x, -z, y) for x, y, z in s["V"].tolist()], [], s["F"].tolist())
        ca = pm.color_attributes.new("Col", "FLOAT_COLOR", "POINT")
        ca.data.foreach_set("color", np.hstack([s["C"], np.ones((len(s["V"]), 1))]).astype(np.float32).ravel())
        pm.shade_smooth()
        for k, yaw in enumerate((0, 0.8, 3.14159)):
            o = bpy.data.objects.new("p", pm)
            o.rotation_euler = (0, 0, yaw)
            o.location = ((k - 1) * H * 1.15, 0, 0)
            sc.collection.objects.link(o)
    cam = bpy.data.objects.new("c", bpy.data.cameras.new("c"))
    cam.data.type, cam.data.ortho_scale = "ORTHO", H * 3.6
    cam.location, cam.rotation_euler = (0, -10, H * 0.5 + 1.8), (1.3916, 0, 0)
    sc.collection.objects.link(cam)
    sc.camera = cam
    sc.render.engine = "BLENDER_WORKBENCH"
    sc.display.shading.color_type = "VERTEX"
    sc.display.shading.light = "STUDIO"
    sc.view_settings.view_transform = "Standard"
    sc.render.resolution_x, sc.render.resolution_y = 1500, 520
    sc.render.filepath = argv[1]
    bpy.ops.render.render(write_still=True)
