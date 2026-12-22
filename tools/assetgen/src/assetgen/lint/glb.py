"""A small glTF 2.0 binary (.glb) reader for the lint: no Blender, no GPU, just numpy and Pillow.

Reads what the lints need: world-space triangles in the rest pose (node transforms and skins applied), per-triangle
material, UVs, materials (base colour, emissive, textures) and embedded images, node and joint names.
"""

from __future__ import annotations

import io
import json
import struct
from dataclasses import dataclass, field
from pathlib import Path

import numpy as np

_COMP = {5120: np.int8, 5121: np.uint8, 5122: np.int16, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}
_NORM = {5120: 127.0, 5121: 255.0, 5122: 32767.0, 5123: 65535.0}
_TYPE = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT2": 4, "MAT3": 9, "MAT4": 16}


class GlbError(ValueError):
    pass


@dataclass
class Material:
    name: str
    base: tuple[float, float, float, float]        # linear RGBA factor
    emissive: tuple[float, float, float]           # linear RGB factor
    base_texture: int | None                       # image index
    emissive_texture: int | None

    @property
    def is_emissive(self) -> bool:
        return max(self.emissive) > 0.0 or self.emissive_texture is not None


@dataclass
class Model:
    path: Path
    json: dict
    tris: np.ndarray                     # (T, 3, 3) world positions, rest pose
    tri_material: np.ndarray             # (T,) material index (-1 = default material)
    tri_uv: np.ndarray | None            # (T, 3, 2) TEXCOORD_0 where present, NaN elsewhere
    tri_vertex: np.ndarray               # (T, 3) global vertex ids (UV islands share them)
    materials: list[Material]
    node_names: list[str]
    joint_names: list[str]
    mesh_node_names: list[str]
    images: list[dict] = field(default_factory=list)
    tri_normal: np.ndarray | None = None # (T, 3, 3) world shading normals (rest pose), the face normal where absent
    _bin: bytes = b""

    @property
    def triangle_count(self) -> int:
        return len(self.tris)

    def image(self, index: int):
        """The embedded image as a Pillow image (RGBA)."""
        from PIL import Image
        img = self.images[index]
        if "bufferView" in img:
            data = _view_bytes(self.json, self._bin, img["bufferView"])
        elif "uri" in img:
            data = (self.path.parent / img["uri"]).read_bytes()
        else:
            raise GlbError(f"image {index} has no data")
        return Image.open(io.BytesIO(data)).convert("RGBA")

    def image_size(self, index: int) -> tuple[int, int]:
        return self.image(index).size

    def bounds(self) -> tuple[np.ndarray, np.ndarray]:
        pts = self.tris.reshape(-1, 3)
        return pts.min(0), pts.max(0)


def _view_bytes(gj: dict, binary: bytes, view_index: int) -> bytes:
    v = gj["bufferViews"][view_index]
    if v.get("buffer", 0) != 0:
        raise GlbError("only the GLB's own binary buffer is supported")
    start = v.get("byteOffset", 0)
    return binary[start:start + v["byteLength"]]


def _accessor(gj: dict, binary: bytes, index: int) -> np.ndarray:
    a = gj["accessors"][index]
    if "sparse" in a:
        raise GlbError("sparse accessors are not supported")
    dtype = np.dtype(_COMP[a["componentType"]])
    n = _TYPE[a["type"]]
    count = a["count"]
    if "bufferView" not in a:
        return np.zeros((count, n), np.float32)
    v = gj["bufferViews"][a["bufferView"]]
    base = v.get("byteOffset", 0) + a.get("byteOffset", 0)
    stride = v.get("byteStride") or dtype.itemsize * n
    if stride == dtype.itemsize * n:
        out = np.frombuffer(binary, dtype, count * n, base).reshape(count, n)
    else:
        rows = [np.frombuffer(binary, dtype, n, base + i * stride) for i in range(count)]
        out = np.stack(rows) if rows else np.zeros((0, n), dtype)
    if a.get("normalized") and a["componentType"] in _NORM:
        out = out.astype(np.float32) / _NORM[a["componentType"]]
    return out


def _quat_matrix(q) -> np.ndarray:
    x, y, z, w = q
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                     [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                     [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


def _local(node: dict) -> np.ndarray:
    if "matrix" in node:
        return np.array(node["matrix"], np.float64).reshape(4, 4).T     # glTF is column-major
    m = np.eye(4)
    m[:3, :3] = _quat_matrix(node.get("rotation", [0, 0, 0, 1])) * np.array(node.get("scale", [1, 1, 1]))
    m[:3, 3] = node.get("translation", [0, 0, 0])
    return m


def parse(path: Path | str) -> tuple[dict, bytes]:
    data = Path(path).read_bytes()
    if data[:4] == b"version " or data[:7] == b"version":
        raise GlbError("this is a Git LFS pointer, not the file (run git lfs pull)")
    if data[:4] != b"glTF":
        raise GlbError("not a binary glTF file")
    _, version, total = struct.unpack_from("<4sII", data, 0)
    if version != 2:
        raise GlbError(f"glTF version {version}")
    off, gj, binary = 12, None, b""
    while off < min(total, len(data)):
        length, kind = struct.unpack_from("<II", data, off)
        chunk = data[off + 8: off + 8 + length]
        if kind == 0x4E4F534A:
            gj = json.loads(chunk.decode("utf-8"))
        elif kind == 0x004E4942:
            binary = chunk
        off += 8 + length
    if gj is None:
        raise GlbError("no JSON chunk")
    return gj, binary


def load(path: Path | str) -> Model:
    path = Path(path)
    gj, binary = parse(path)
    nodes = gj.get("nodes", [])
    parent = {c: i for i, n in enumerate(nodes) for c in n.get("children", [])}
    world: dict[int, np.ndarray] = {}

    def world_of(i: int) -> np.ndarray:
        if i not in world:
            world[i] = (world_of(parent[i]) if i in parent else np.eye(4)) @ _local(nodes[i])
        return world[i]

    scene = gj.get("scenes", [{}])[gj.get("scene", 0)] if gj.get("scenes") else {"nodes": [i for i in range(len(nodes)) if i not in parent]}
    reachable: list[int] = []
    stack = list(scene.get("nodes", []))
    while stack:
        i = stack.pop()
        reachable.append(i)
        stack.extend(nodes[i].get("children", []))

    tris, mats, uvs, vids, normals = [], [], [], [], []
    vbase = 0
    for ni in sorted(reachable):
        node = nodes[ni]
        if "mesh" not in node:
            continue
        skin = gj["skins"][node["skin"]] if "skin" in node else None
        joint_mats = None
        if skin is not None:
            ibm = (_accessor(gj, binary, skin["inverseBindMatrices"]).astype(np.float64).reshape(-1, 4, 4).transpose(0, 2, 1)
                   if "inverseBindMatrices" in skin else np.tile(np.eye(4), (len(skin["joints"]), 1, 1)))
            joint_mats = np.stack([world_of(j) @ ibm[k] for k, j in enumerate(skin["joints"])])
        for prim in gj["meshes"][node["mesh"]]["primitives"]:
            mode = prim.get("mode", 4)
            if mode not in (4, 5, 6):
                continue                      # points and lines have no surface
            attrs = prim["attributes"]
            pos = _accessor(gj, binary, attrs["POSITION"]).astype(np.float64)
            hom = np.concatenate([pos, np.ones((len(pos), 1))], 1)
            if joint_mats is not None and "JOINTS_0" in attrs and "WEIGHTS_0" in attrs:
                joints = _accessor(gj, binary, attrs["JOINTS_0"]).astype(np.int64)
                weights = _accessor(gj, binary, attrs["WEIGHTS_0"]).astype(np.float64)
                wsum = weights.sum(1, keepdims=True)
                weights = np.where(wsum > 0, weights / np.where(wsum > 0, wsum, 1), weights)
                blend = np.einsum("vk,vkij->vij", weights, joint_mats[joints])
                out = np.einsum("vij,vj->vi", blend, hom)[:, :3]
                turn = blend[:, :3, :3]
            else:
                out = (hom @ world_of(ni).T)[:, :3]
                turn = np.broadcast_to(world_of(ni)[:3, :3], (len(pos), 3, 3))
            idx = (_accessor(gj, binary, prim["indices"]).astype(np.int64).ravel() if "indices" in prim
                   else np.arange(len(pos)))
            if mode == 4:
                faces = idx[: len(idx) // 3 * 3].reshape(-1, 3)
            elif mode == 5:
                faces = np.array([(idx[i], idx[i + 1], idx[i + 2]) if i % 2 == 0 else (idx[i + 1], idx[i], idx[i + 2])
                                  for i in range(len(idx) - 2)], np.int64).reshape(-1, 3)
            else:
                faces = np.array([(idx[0], idx[i], idx[i + 1]) for i in range(1, len(idx) - 1)], np.int64).reshape(-1, 3)
            tris.append(out[faces])
            if "NORMAL" in attrs:
                nrm = np.einsum("vij,vj->vi", turn, _accessor(gj, binary, attrs["NORMAL"]).astype(np.float64))[faces]
            else:
                f = out[faces]
                nrm = np.repeat(np.cross(f[:, 1] - f[:, 0], f[:, 2] - f[:, 0])[:, None], 3, 1)
            normals.append(nrm / np.maximum(np.linalg.norm(nrm, axis=-1, keepdims=True), 1e-12))
            mats.append(np.full(len(faces), prim.get("material", -1), np.int64))
            if "TEXCOORD_0" in attrs:
                uvs.append(_accessor(gj, binary, attrs["TEXCOORD_0"]).astype(np.float64)[faces])
            else:
                uvs.append(np.full((len(faces), 3, 2), np.nan))
            vids.append(faces + vbase)
            vbase += len(pos)

    materials = []
    textures = gj.get("textures", [])

    def tex_image(ref):
        if not ref:
            return None
        t = textures[ref["index"]]
        return t.get("source")

    for i, m in enumerate(gj.get("materials", [])):
        pbr = m.get("pbrMetallicRoughness", {})
        materials.append(Material(
            name=m.get("name", f"material_{i}"),
            base=tuple(pbr.get("baseColorFactor", [1, 1, 1, 1])),
            emissive=tuple(m.get("emissiveFactor", [0, 0, 0])),
            base_texture=tex_image(pbr.get("baseColorTexture")),
            emissive_texture=tex_image(m.get("emissiveTexture"))))

    joint_ids = {j for s in gj.get("skins", []) for j in s["joints"]}
    empty3 = np.zeros((0, 3, 3))
    return Model(
        path=path, json=gj,
        tris=np.concatenate(tris) if tris else empty3,
        tri_material=np.concatenate(mats) if mats else np.zeros(0, np.int64),
        tri_uv=np.concatenate(uvs) if uvs else None,
        tri_vertex=np.concatenate(vids) if vids else np.zeros((0, 3), np.int64),
        materials=materials,
        node_names=[n.get("name", f"node_{i}") for i, n in enumerate(nodes)],
        joint_names=[nodes[j].get("name", f"node_{j}") for j in sorted(joint_ids)],
        mesh_node_names=[nodes[i].get("name", f"node_{i}") for i in sorted(reachable) if "mesh" in nodes[i]],
        images=gj.get("images", []), tri_normal=np.concatenate(normals) if normals else empty3, _bin=binary)
