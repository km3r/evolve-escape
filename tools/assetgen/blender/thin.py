"""Blender headless: store how thin the body is at every vertex of a hero GLB, so light can shine through ears, tails and legs
but not a torso (the client's "skin" on a hero model; main menu scene only).

blender --background --factory-startup --python thin.py -- model.glb [more.glb ...]

Run it after hero.py or sculpt.py. From each vertex a cone of rays goes into the body (bind pose); the mean distance to the
other side, against the body's size, becomes TEXCOORD_0.x: 1 = thin, 0 = thick. The models have no texture, so nothing
else uses it. Glowing surfaces are left alone. Running it again replaces the values. Deterministic.
"""

import json
import struct
import sys
from pathlib import Path

import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

THIN, THICK = 0.05, 0.22  # share of the body's size (cube root of its box): fully lit through up to THIN, not at all from THICK
CONE, RAYS, SMOOTH = 0.6, 8, 6
CT = {5121: np.uint8, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}
NC = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}


def bake(path):
    blob = path.read_bytes()
    n = struct.unpack_from("<I", blob, 12)[0]
    g, data = json.loads(blob[20:20 + n]), bytearray(blob[28 + n:])

    def acc(i):
        a = g["accessors"][i]
        v = g["bufferViews"][a["bufferView"]]
        assert "byteStride" not in v, "hero models are written packed"
        at = v.get("byteOffset", 0) + a.get("byteOffset", 0)
        return np.frombuffer(bytes(data), CT[a["componentType"]], a["count"] * NC[a["type"]], at).reshape(a["count"], -1)

    prims = g["meshes"][0]["primitives"]
    V = [acc(p["attributes"]["POSITION"]) for p in prims]
    F = [acc(p["indices"]).reshape(-1, 3).astype(np.int64) for p in prims]
    solid = [i for i, p in enumerate(prims) if "emissiveFactor" not in g["materials"][p["material"]]]
    base = np.cumsum([0] + [len(V[i]) for i in solid])
    size = float(np.prod(np.ptp(np.vstack([V[i] for i in solid]), axis=0)) ** (1 / 3))
    tree = BVHTree.FromPolygons(np.vstack([V[i] for i in solid]).tolist(), np.vstack([F[i] + b for i, b in zip(solid, base)]).tolist())
    for i in solid:
        N = acc(prims[i]["attributes"]["NORMAL"])
        thin = np.empty(len(V[i]))
        for k, (p, q) in enumerate(zip(V[i].tolist(), N.tolist())):
            inward = -Vector(q).normalized()
            side = inward.orthogonal().normalized()
            other = inward.cross(side)
            start, total = Vector(p) + inward * size * 0.004, 0.0
            for r in range(RAYS + 1):
                a = r * 2 * np.pi / RAYS
                ray = inward if r == RAYS else (inward + CONE * (float(np.cos(a)) * side + float(np.sin(a)) * other)).normalized()
                hit = tree.ray_cast(start, ray, size)[3]
                total += min(hit if hit is not None else size * THIN, size * THICK)
            thin[k] = total / (RAYS + 1) / size
        t = np.clip((thin - THIN) / (THICK - THIN), 0, 1)
        t = 1 - t * t * (3 - 2 * t)
        # Smooth across the surface; vertices that share a place (seams) stay together.
        _, same = np.unique(np.round(V[i] / size, 5), axis=0, return_inverse=True)
        same = same.ravel()
        m, tri = same.max() + 1, same[F[i]]
        value = np.bincount(same, t, m) / np.bincount(same, minlength=m)
        a, b = np.concatenate([tri[:, 0], tri[:, 1], tri[:, 2]]), np.concatenate([tri[:, 1], tri[:, 2], tri[:, 0]])
        near = np.maximum(np.bincount(a, minlength=m) + np.bincount(b, minlength=m), 1)
        for _ in range(SMOOTH):
            value = 0.5 * value + 0.5 * (np.bincount(a, value[b], m) + np.bincount(b, value[a], m)) / near
        uv = np.stack([value[same], np.full(len(same), 0.5)], 1).astype(np.float32)
        att = prims[i]["attributes"]
        if "TEXCOORD_0" in att:
            v = g["bufferViews"][g["accessors"][att["TEXCOORD_0"]]["bufferView"]]
            data[v["byteOffset"]:v["byteOffset"] + v["byteLength"]] = uv.tobytes()
        else:
            while len(data) % 4:
                data.append(0)
            g["bufferViews"].append({"buffer": 0, "byteOffset": len(data), "byteLength": uv.nbytes, "target": 34962})
            data.extend(uv.tobytes())
            g["accessors"].append({"bufferView": len(g["bufferViews"]) - 1, "componentType": 5126, "count": len(uv), "type": "VEC2"})
            att["TEXCOORD_0"] = len(g["accessors"]) - 1
        print(f"THIN {path.name}: {len(uv)} vertices, mean {uv[:, 0].mean():.2f}, {(uv[:, 0] > 0.5).mean():.0%} thin")
    g["buffers"][0]["byteLength"] = len(data)
    js = json.dumps(g, separators=(",", ":")).encode()
    js += b" " * (-len(js) % 4)
    path.write_bytes(struct.pack("<III", 0x46546C67, 2, 28 + len(js) + len(data)) + struct.pack("<II", len(js), 0x4E4F534A) + js
                     + struct.pack("<II", len(data), 0x004E4942) + bytes(data))


for name in sys.argv[sys.argv.index("--") + 1:]:
    bake(Path(name))
