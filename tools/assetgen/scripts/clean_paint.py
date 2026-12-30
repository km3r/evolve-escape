"""Smooth the colour borders of a palette-snapped character texture inside its GLB.

The snap step (blender/palette.py) gives every texel one swatch, so on generated models the borders between two colours are
ragged and full of specks. Invisible from the game camera, but the BUILD screen and character select show the model large
(user 2026-12-30: "too pixelated and jagged"). Each texel takes a vote of the colours around it ON THE MODEL (not in the
texture, so nothing breaks at a UV seam) and gets the winner. No new colours, no geometry change. Specks
smaller than the blur go; eyes and stripes stay (Cryo Failure's small eyes need --radius 0.007).

    python tools/assetgen/scripts/clean_paint.py game/client/art/characters/chr_bulwark.glb [...] [--radius 0.012] [--size 1024]

Needs numpy, scipy, pillow. Re-import the client afterwards. Running it twice smooths twice: start from the committed file.
"""
import argparse, io, json, struct
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage

TYPES = {5120: "i1", 5121: "u1", 5122: "<i2", 5123: "<u2", 5125: "<u4", 5126: "<f4"}
WIDTH = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}


def read_glb(path):
    b = Path(path).read_bytes()
    n = struct.unpack("<I", b[12:16])[0]
    doc = json.loads(b[20:20 + n])
    return doc, b[20 + n + 8:]


def write_glb(path, doc, views):
    """Every buffer view again, in order (one may have changed size)."""
    out = bytearray()
    for v, data in zip(doc["bufferViews"], views):
        out += b"\0" * (-len(out) % 4)
        v["byteOffset"], v["byteLength"] = len(out), len(data)
        out += data
    out += b"\0" * (-len(out) % 4)
    doc["buffers"][0]["byteLength"] = len(out)
    head = json.dumps(doc, separators=(",", ":")).encode()
    head += b" " * (-len(head) % 4)
    total = 12 + 8 + len(head) + 8 + len(out)
    Path(path).write_bytes(struct.pack("<4sII", b"glTF", 2, total) + struct.pack("<I4s", len(head), b"JSON") + head + struct.pack("<I4s", len(out), b"BIN\0") + bytes(out))


def views_of(doc, blob):
    return [blob[v.get("byteOffset", 0):v.get("byteOffset", 0) + v["byteLength"]] for v in doc["bufferViews"]]


def accessor(doc, views, i):
    a = doc["accessors"][i]
    k, v = WIDTH[a["type"]], doc["bufferViews"][a["bufferView"]]
    dt = np.dtype(TYPES[a["componentType"]])
    raw, start, stride = views[a["bufferView"]], a.get("byteOffset", 0), v.get("byteStride", k * dt.itemsize)
    rows = np.lib.stride_tricks.as_strided(np.frombuffer(raw, "u1", offset=start), (a["count"], k * dt.itemsize), (stride, 1))
    return np.frombuffer(rows.tobytes(), dt).reshape(a["count"], k)


def texel_positions(pos, uv, tris, size):
    """Each texel's place on the model (NaN: no triangle there)."""
    at = np.full((size, size, 3), np.nan, np.float32)
    px = uv * size - 0.5
    for t in tris:
        p, w = px[t], pos[t]
        lo, hi = np.maximum(np.floor(p.min(0)).astype(int), 0), np.minimum(np.ceil(p.max(0)).astype(int) + 1, size)
        d = (p[1, 1] - p[2, 1]) * (p[0, 0] - p[2, 0]) + (p[2, 0] - p[1, 0]) * (p[0, 1] - p[2, 1])
        if abs(d) < 1e-9 or (hi <= lo).any():
            continue
        x, y = np.meshgrid(np.arange(lo[0], hi[0]), np.arange(lo[1], hi[1]))
        a = ((p[1, 1] - p[2, 1]) * (x - p[2, 0]) + (p[2, 0] - p[1, 0]) * (y - p[2, 1])) / d
        b = ((p[2, 1] - p[0, 1]) * (x - p[2, 0]) + (p[0, 0] - p[2, 0]) * (y - p[2, 1])) / d
        c = 1 - a - b
        inside = np.minimum(np.minimum(a, b), c) > -0.02
        at[y[inside], x[inside]] = np.stack([a, b, c], -1)[inside] @ w
    return at


def clean(path, radius, size):
    doc, blob = read_glb(path)
    views = views_of(doc, blob)
    prim = doc["meshes"][0]["primitives"][0]
    tex = doc["materials"][prim.get("material", 0)]["pbrMetallicRoughness"]["baseColorTexture"]["index"]
    img = doc["images"][doc["textures"][tex]["source"]]
    old = Image.open(io.BytesIO(views[img["bufferView"]]))
    rgb = np.asarray(old.convert("RGB"))
    colours, label = np.unique(rgb.reshape(-1, 3), axis=0, return_inverse=True)
    if len(colours) > 32:
        raise SystemExit(f"{path}: {len(colours)} colours; not a palette-snapped texture")
    label = label.reshape(rgb.shape[:2])
    pos = accessor(doc, views, prim["attributes"]["POSITION"]).astype(np.float32)
    uv = accessor(doc, views, prim["attributes"]["TEXCOORD_0"]).astype(np.float32)
    tris = accessor(doc, views, prim["indices"]).reshape(-1, 3).astype(int)
    at = texel_positions(pos, uv, tris, size)
    on = ~np.isnan(at[..., 0])
    # Votes in a grid of cells over the model, blurred; a texel reads the shares where it sits.
    src = np.minimum((np.indices((size, size)) + 0.5) * rgb.shape[0] / size, rgb.shape[0] - 1).astype(int)
    lab = label[src[0], src[1]]
    cell, low = radius / 2, pos.min(0) - 4 * radius
    dims = np.ceil((pos.max(0) + 4 * radius - low) / cell).astype(int) + 1
    where = (at[on] - low) / cell
    share = np.zeros((len(colours), on.sum()), np.float32)
    for k in range(len(colours)):
        grid = np.zeros(dims, np.float32)
        mine = np.round(where[lab[on] == k]).astype(int)
        np.add.at(grid, tuple(mine.T), 1)
        share[k] = ndimage.map_coordinates(ndimage.gaussian_filter(grid, radius / cell / 1.5), where.T, order=1)
    # One swatch a texel, no blends: the palette lint counts those, and the texture filter softens the last step anyway.
    first = share.argmax(0)
    out = np.zeros((size, size, 3), np.uint8)
    out[on] = colours[first]
    near = ndimage.distance_transform_edt(~on, return_distances=False, return_indices=True)
    out = out[near[0], near[1]]  # past an island's edge: its nearest texel, for mipmaps
    buf = io.BytesIO()
    Image.fromarray(out).save(buf, "PNG", optimize=True)
    views[img["bufferView"]], img["mimeType"] = buf.getvalue(), "image/png"
    write_glb(path, doc, views)
    moved = np.mean(first != lab[on])
    print(f"{Path(path).name}: {len(colours)} colours, {rgb.shape[0]} -> {size} px, {moved:.1%} of the paint changed colour, {len(buf.getvalue()) // 1024} KB")


if __name__ == "__main__":
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("glb", nargs="+")
    ap.add_argument("--radius", type=float, default=0.012, help="how far a texel looks, in model units (a character is ~0.85 tall)")
    ap.add_argument("--size", type=int, default=1024)
    args = ap.parse_args()
    for g in args.glb:
        clean(g, args.radius, args.size)
