"""Procedural fixtures for the lint tests: a tiny glTF writer and a throwaway mini repo (art, content, ledger)."""

from __future__ import annotations

import io
import json
import shutil
import struct
from pathlib import Path

import numpy as np

from assetgen import config

REAL = config.REPO_DIR


def hex_linear(h: str) -> list[float]:
    h = h.lstrip("#")
    c = np.array([int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)])
    return list(np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4))


def box(x0, x1, y0, y1, z0, z1, div: int = 1):
    """An axis-aligned box as (positions, triangles); div > 1 splits the top face for a higher triangle count."""
    v = [(x, y, z) for x in (x0, x1) for y in (y0, y1) for z in (z0, z1)]
    f = [(0, 1, 3), (0, 3, 2), (4, 6, 7), (4, 7, 5), (0, 4, 5), (0, 5, 1), (2, 3, 7), (2, 7, 6), (0, 2, 6), (0, 6, 4),
         (1, 5, 7), (1, 7, 3)]
    pos = np.array(v, np.float32)
    tris = np.array(f, np.uint32)
    if div > 1:                                     # extra grid on top, a hair above the box
        xs, zs = np.linspace(x0, x1, div + 1), np.linspace(z0, z1, div + 1)
        grid = np.array([(x, y1 + 1e-4, z) for z in zs for x in xs], np.float32)
        quads = [(r * (div + 1) + c) for r in range(div) for c in range(div)]
        extra = [t for q in quads for t in ((q, q + div + 1, q + 1), (q + 1, q + div + 1, q + div + 2))]
        tris = np.concatenate([tris, np.array(extra, np.uint32) + len(pos)])
        pos = np.concatenate([pos, grid])
    return pos, tris


class Builder:
    """parts: (positions, triangles, material index[, uvs]); materials: (name, hex, emissive)."""

    def __init__(self):
        self.parts: list[tuple] = []
        self.materials: list[tuple[str, str, bool]] = []
        self.joints: list[str] = []
        self.extra_nodes: list[str] = []
        self.image: bytes | None = None
        self.image_name = "Image_0"

    def material(self, name: str, hexc: str, emissive: bool = False) -> int:
        self.materials.append((name, hexc, emissive))
        return len(self.materials) - 1

    def add(self, mesh, mat: int, uv=None):
        self.parts.append((mesh[0], mesh[1], mat, uv))
        return self

    def write(self, path: Path) -> Path:
        buf = bytearray()
        views, accs = [], []

        def push(arr: np.ndarray, comp: int, typ: str, target=None, minmax=False):
            while len(buf) % 4:
                buf.append(0)
            off = len(buf)
            buf.extend(arr.tobytes())
            views.append({"buffer": 0, "byteOffset": off, "byteLength": arr.nbytes, **({"target": target} if target else {})})
            acc = {"bufferView": len(views) - 1, "componentType": comp, "count": len(arr), "type": typ}
            if minmax:
                acc["min"], acc["max"] = arr.min(0).tolist(), arr.max(0).tolist()
            accs.append(acc)
            return len(accs) - 1

        prims = []
        for pos, tris, mat, uv in self.parts:
            attrs = {"POSITION": push(np.asarray(pos, np.float32), 5126, "VEC3", 34962, True)}
            if uv is not None:
                attrs["TEXCOORD_0"] = push(np.asarray(uv, np.float32), 5126, "VEC2", 34962)
            if self.joints:
                attrs["JOINTS_0"] = push(np.zeros((len(pos), 4), np.uint8), 5121, "VEC4", 34962)
                w = np.zeros((len(pos), 4), np.float32)
                w[:, 0] = 1
                attrs["WEIGHTS_0"] = push(w, 5126, "VEC4", 34962)
            prims.append({"attributes": attrs, "indices": push(np.asarray(tris, np.uint32).ravel(), 5125, "SCALAR", 34963),
                          "material": mat})
        mats = []
        tex = None
        if self.image is not None:
            while len(buf) % 4:
                buf.append(0)
            off = len(buf)
            buf.extend(self.image)
            views.append({"buffer": 0, "byteOffset": off, "byteLength": len(self.image)})
            tex = len(views) - 1
        for name, hexc, em in self.materials:
            m = {"name": name, "pbrMetallicRoughness": {"baseColorFactor": hex_linear(hexc) + [1.0]}}
            if em:
                m["emissiveFactor"] = hex_linear(hexc)
            if tex is not None and name == "textured":
                m["pbrMetallicRoughness"] = {"baseColorTexture": {"index": 0}}
            mats.append(m)
        nodes = [{"name": path.stem.split("_", 1)[-1], "mesh": 0}]
        if self.joints:
            jstart = len(nodes)
            nodes += [{"name": j} for j in self.joints]
            nodes[jstart]["children"] = list(range(jstart + 1, len(nodes)))
            ibm = push(np.tile(np.eye(4, dtype=np.float32).ravel(), (len(self.joints), 1)), 5126, "MAT4")
            nodes[0]["skin"] = 0
        nodes += [{"name": n} for n in self.extra_nodes]
        gj = {"asset": {"version": "2.0"}, "scene": 0, "scenes": [{"nodes": [0] + ([1] if self.joints else [])
                                                                     + list(range(len(nodes) - len(self.extra_nodes), len(nodes)))}],
              "nodes": nodes, "meshes": [{"primitives": prims}], "materials": mats,
              "accessors": accs, "bufferViews": views, "buffers": [{"byteLength": len(buf)}]}
        if self.joints:
            gj["skins"] = [{"joints": list(range(1, 1 + len(self.joints))), "inverseBindMatrices": ibm}]
        if tex is not None:
            gj["images"] = [{"name": self.image_name, "mimeType": "image/png", "bufferView": tex}]
            gj["textures"] = [{"source": 0}]
        js = json.dumps(gj).encode()
        js += b" " * (-len(js) % 4)
        while len(buf) % 4:
            buf.append(0)
        out = struct.pack("<4sII", b"glTF", 2, 12 + 8 + len(js) + 8 + len(buf))
        out += struct.pack("<II", len(js), 0x4E4F534A) + js + struct.pack("<II", len(buf), 0x004E4942) + bytes(buf)
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(out)
        return path


def png_bytes(img) -> bytes:
    b = io.BytesIO()
    img.save(b, "PNG")
    return b.getvalue()


class MiniRepo:
    """A throwaway repo: game/client/art, a content pack (real palette and elements), a ledger, art-src classes."""

    def __init__(self, root: Path):
        self.root = root
        self.art = root / "game/client/art"
        self.content = root / "game/content/base"
        (self.content / "presentation").mkdir(parents=True)
        (self.content / "registries").mkdir(parents=True)
        shutil.copy(REAL / "game/content/base/presentation/palette.json", self.content / "presentation/palette.json")
        shutil.copy(REAL / "game/content/base/registries/elements.json", self.content / "registries/elements.json")
        self.ledger_rows: list[str] = []

    def glb(self, folder: str, name: str, builder: Builder, ledger: bool = True) -> Path:
        p = builder.write(self.art / folder / name)
        if ledger:
            self.ledger_rows.append(f"| fixture (`res://art/{folder}/{name}`) | test | - | own work | 2026-12-11 | - |")
        self._write_ledger()
        return p

    def file(self, folder: str, name: str, data: bytes, ledger: bool = True) -> Path:
        p = self.art / folder / name
        p.parent.mkdir(parents=True, exist_ok=True)
        p.write_bytes(data)
        if ledger:
            self.ledger_rows.append(f"| fixture (`res://art/{folder}/{name}`) | test | - | own work | 2026-12-11 | - |")
        self._write_ledger()
        return p

    def enemy(self, eid: str, model_res: str, radius: float, scale: float = 1.0, **pres):
        d = {"id": f"enemy/{eid}", "model": model_res, "scale": scale, **pres}
        (self.content / "presentation/enemies").mkdir(exist_ok=True)
        (self.content / "presentation/enemies" / f"{eid}.json").write_text(json.dumps(d), encoding="utf-8")
        (self.content / "enemies").mkdir(exist_ok=True)
        (self.content / "enemies" / f"{eid}.json").write_text(json.dumps({"id": f"enemy/{eid}", "stats": {"radius": radius}}),
                                                                encoding="utf-8")

    def _write_ledger(self):
        p = self.root / "docs/art/licenses.md"
        p.parent.mkdir(parents=True, exist_ok=True)
        p.write_text("# ledger\n\n| Asset | Source | Prompt | License | Date | Notes |\n|---|---|---|---|---|---|\n"
                     + "\n".join(self.ledger_rows) + "\n", encoding="utf-8")
