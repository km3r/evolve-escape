"""`assetgen lint`: the asset gate from docs/art/style-guide.md section 18 (N1 Issue 16).

Each lint is a plug-in registered by ID (`@lint("triangles", ...)` in checks.py); thresholds come from their data
homes (classes.json, palettes/master.json, lint.json, the content pack's palette.json and elements.json). A failure
ships only with a row in data/lint-waivers.json. CPU only: no Blender, no GPU, nothing leased from gpushare.
"""

from __future__ import annotations

import fnmatch
import json
import re
from dataclasses import dataclass, field
from functools import cached_property
from pathlib import Path
from typing import Callable, Iterable

import numpy as np

from .. import config as config_mod
from . import glb

LEVELS = ("pass", "warn", "fail")
# lint-waivers.json approvedBy prefixes: rows waiting for the user's review, and rows the user rejected at review
# (`assetgen review record`). A rejected row no longer waives anything: the asset fails until it, or the data, is fixed.
PENDING_WAIVER = "pending"
REJECTED_WAIVER = "rejected"


@dataclass
class Finding:
    lint: str
    level: str                 # pass | warn | fail | n/a
    message: str = ""
    waiver: dict | None = None

    @property
    def status(self) -> str:
        return "waived" if self.level == "fail" and self.waiver else self.level


@dataclass
class LintDef:
    id: str
    number: str
    code: str                                  # short column header
    applies: Callable[["Asset", "Context"], bool]
    run: Callable[["Asset", "Context"], list[Finding]]


LINTS: dict[str, LintDef] = {}


def lint(id: str, number: str, code: str, applies: Callable[["Asset", "Context"], bool]):
    def wrap(fn):
        LINTS[id] = LintDef(id, number, code, applies, fn)
        return fn
    return wrap


def _load_json(path: Path) -> dict:
    with open(path, encoding="utf-8") as f:
        return json.load(f)


def _strip(d):
    return config_mod._strip_docs(d)


# ---------------------------------------------------------------- assets

@dataclass(eq=False)
class Asset:
    path: Path
    ctx: "Context"
    kind: str                                   # model | icon | sidecar | file | palette | review
    cls: str | None = None
    parent: str | None = None                   # sidecar: the .glb stem it belongs to
    cache: dict = field(default_factory=dict)

    @property
    def stem(self) -> str:
        return self.path.stem

    @property
    def rel(self) -> str:
        try:
            return self.path.resolve().relative_to(self.ctx.repo.resolve()).as_posix()
        except ValueError:
            return self.path.as_posix()

    @property
    def res_path(self) -> str | None:
        root = (self.ctx.repo / self.ctx.lint["artRoot"]).resolve()
        try:
            return "res://art/" + self.path.resolve().relative_to(root).as_posix()
        except ValueError:
            return None

    @property
    def folder(self) -> str | None:
        r = self.res_path
        return r.split("/")[3] if r and r.count("/") >= 4 else None

    @cached_property
    def model(self) -> glb.Model:
        return glb.load(self.path)

    @property
    def class_def(self) -> dict:
        return self.ctx.classes.get(self.cls or "", {})

    @cached_property
    def presentation(self) -> list[dict]:
        return self.ctx.presentation.get(self.res_path or "", [])

    @property
    def pres(self) -> dict:
        return self.presentation[0] if self.presentation else {}

    @cached_property
    def content(self) -> dict | None:
        pid = self.pres.get("_id")
        return self.ctx.content_by_id.get(pid) if pid else None

    @property
    def sim_radius(self) -> float | None:
        c = self.content
        r = (c or {}).get("stats", {}).get("radius")
        return float(r) if r else None

    @property
    def display_scale(self) -> float:
        s = float(self.pres.get("scale", 1.0))
        if self.sim_radius and str(self.pres.get("_id", "")).startswith("enemy/"):
            s *= self.sim_radius / 0.4                    # WorldView: enemy meshes are built for radius 0.4
        return s

    @cached_property
    def display_tris(self) -> np.ndarray:
        t = self.model.tris * self.display_scale
        yaw = np.radians(float(self.pres.get("yawDegrees", 0.0)))
        c, s = np.cos(yaw), np.sin(yaw)
        return t @ np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]]).T

    @property
    def is_obstacle(self) -> bool:
        return (self.res_path or "") in self.ctx.obstacles


# ---------------------------------------------------------------- context

class Context:
    def __init__(self, repo: Path | None = None, data_dir: Path | None = None):
        self.repo = Path(repo or config_mod.REPO_DIR)
        self.data_dir = Path(data_dir or config_mod.DATA_DIR)
        self.lint = _strip(_load_json(self.data_dir / "lint.json"))
        self.classes = _strip(_load_json(self.data_dir / "classes.json"))
        self.master = _strip(_load_json(self.data_dir / "palettes" / "master.json"))
        self.waivers = _strip(_load_json(self.data_dir / "lint-waivers.json")).get("waivers", [])
        roots = [self.repo / r for r in self.lint["contentRoots"]]
        self.content_palette = next((_load_json(p) for r in roots
                                     if (p := r / "presentation" / "palette.json").exists()), {})
        self.elements = [e for r in roots if (p := r / "registries" / "elements.json").exists()
                         for e in _load_json(p).get("elements", [])]
        self.presentation: dict[str, list[dict]] = {}
        self.kit_pieces: list[tuple[str, str]] = []
        self.content_by_id: dict[str, dict] = {}
        for r in roots:
            self._index_content(r)
        # The kit roles the client places as solid obstacles, and any piece an arena names as an obstacle's look. The rest of a
        # kit is dressing (rails, props outside the walls, machinery parts), which has no value band.
        looks = {o.get("look") for d in self.content_by_id.values() for o in d.get("obstacles") or [] if isinstance(o, dict)}
        solid = {"wall", "cover", "pillar", "breakable", "breakable-b", "stack", "crate", "door"} | looks
        self.obstacles: set[str] = {path for role, path in self.kit_pieces if role in solid}
        self.ledger = ""
        lp = self.repo / self.lint["provenance"]["ledger"]
        if lp.exists():
            self.ledger = lp.read_text(encoding="utf-8")
        self.peers: list[Asset] = []           # every shipped asset plus the targets (silhouette, dHash)
        self.used_waivers: set[int] = set()

    # -- data

    def _index_content(self, root: Path) -> None:
        for p in sorted(root.rglob("*.json")):
            try:
                d = _load_json(p)
            except (OSError, ValueError):
                continue
            is_pres = "presentation" in p.relative_to(root).parts
            if not is_pres:
                if isinstance(d, dict) and isinstance(d.get("id"), str):
                    self.content_by_id[d["id"]] = d
                continue
            top_id = d.get("id") if isinstance(d, dict) else None
            top_scale = d.get("scale") if isinstance(d, dict) else None

            def walk(o, inherit):
                if isinstance(o, dict):
                    m = o.get("model")
                    if isinstance(m, str) and m.startswith("res://art/"):
                        e = dict(o)
                        e["_id"], e["_file"] = top_id, p.as_posix()
                        e.setdefault("scale", inherit if inherit is not None else 1.0)
                        if o is not d:          # nested states (vent stages) share the entry's accents and rig map
                            for k in ("accents", "accentColor"):
                                if k in d and k not in e:
                                    e[k] = d[k]
                        self.presentation.setdefault(m, []).append(e)
                    pieces = o.get("pieces")
                    if isinstance(pieces, dict):
                        self.kit_pieces.extend((k, v) for k, v in pieces.items() if isinstance(v, str))
                    for v in o.values():
                        walk(v, inherit)
                elif isinstance(o, list):
                    for v in o:
                        walk(v, inherit)

            walk(d, top_scale)

    @cached_property
    def swatches(self) -> list[dict]:
        return self.master.get("swatches", [])

    def swatch(self, sid: str) -> dict | None:
        return next((s for s in self.swatches if s["id"] == sid), None)

    @cached_property
    def prefix_classes(self) -> dict[str, list[str]]:
        out: dict[str, list[str]] = {}
        for k, c in self.classes.items():
            out.setdefault(c["prefix"], []).append(k)
        return out

    @cached_property
    def art_src_classes(self) -> dict[str, set[str]]:
        """asset name -> classes whose art-src folder (or *-kit.json) names it."""
        out: dict[str, set[str]] = {}
        root = self.repo / "art-src"
        if not root.exists():
            return out
        for cdir in root.iterdir():
            if not cdir.is_dir() or cdir.name not in self.classes:
                continue
            for item in cdir.iterdir():
                if item.is_dir():
                    out.setdefault(item.name, set()).add(cdir.name)
                elif item.name.endswith("-kit.json"):
                    try:
                        keys = [k for k in _load_json(item) if not k.startswith("_")]
                    except (OSError, ValueError):
                        keys = []
                    for k in keys:
                        out.setdefault(k, set()).add(cdir.name)
        return out

    def class_of(self, path: Path) -> str | None:
        stem = path.stem
        if stem in self.lint.get("classOverrides", {}):
            return self.lint["classOverrides"][stem]
        m = NAME_RE.match(path.name)
        if not m:
            return None
        cands = self.prefix_classes.get(m["prefix"], [])
        if len(cands) == 1:
            return cands[0]
        from_src = self.art_src_classes.get(m["name"], set()) & set(cands)
        return sorted(from_src)[0] if len(from_src) == 1 else None

    # -- assets

    def make_asset(self, path: Path) -> Asset:
        path = Path(path)
        suffix = path.suffix.lower()
        if suffix == ".json":
            return Asset(path, self, "palette")
        if suffix in (".jpg", ".jpeg") and self.lint["fileSize"]["reviewRoot"] in path.as_posix():
            return Asset(path, self, "review")
        if suffix == ".glb":
            return Asset(path, self, "model", cls=self.class_of(path))
        if suffix == ".png":
            for sib in path.parent.glob("*.glb"):
                if path.stem.startswith(sib.stem + "_"):
                    return Asset(path, self, "sidecar", parent=sib.stem)
            if path.name.startswith(self.classes.get("icon", {}).get("prefix", "ico") + "_"):
                return Asset(path, self, "icon", cls="icon")
        return Asset(path, self, "file", cls=self.class_of(path))

    def shipped_files(self) -> list[Path]:
        root = self.repo / self.lint["artRoot"]
        return sorted(p for p in root.rglob("*") if p.is_file() and p.suffix not in (".import", ".uid"))

    def resolve(self, targets: Iterable[str]) -> list[Asset]:
        targets = list(targets) or ["all"]
        files: list[Path] = []
        extra: list[Asset] = []
        for t in targets:
            p = Path(t)
            if t == "all":
                files += self.shipped_files()
                extra.append(Asset(self.data_dir / "palettes" / "master.json", self, "palette"))
            elif t == "palette":
                extra.append(Asset(self.data_dir / "palettes" / "master.json", self, "palette"))
            elif t == "reviews":
                files += sorted((self.repo / self.lint["fileSize"]["reviewRoot"]).rglob("*.jp*g"))
            elif t in self.classes:
                files += [f for f in self.shipped_files() if self.make_asset(f).cls == t]
            elif p.is_dir():
                files += sorted(f for f in p.rglob("*") if f.is_file() and f.suffix not in (".import", ".uid"))
            elif p.is_file():
                files.append(p)
            else:
                raise SystemExit(f"assetgen lint: {t!r} is not a file, folder, class ({', '.join(self.classes)}), "
                                 "'all', 'palette' or 'reviews'")
        seen, out = set(), []
        for f in files:
            key = f.resolve()
            if key not in seen:
                seen.add(key)
                out.append(self.make_asset(f))
        targets_out = out + extra
        shipped = [self.make_asset(f) for f in self.shipped_files() if f.resolve() not in seen]
        self.peers = [a for a in out if a.kind in ("model", "icon")] + [a for a in shipped if a.kind in ("model", "icon")]
        return targets_out

    # -- waivers

    def waiver_for(self, asset: Asset, lint_id: str) -> dict | None:
        for i, w in enumerate(self.waivers):
            if w.get("lint") not in (lint_id, "*"):
                continue
            if str(w.get("approvedBy", "")).lower().startswith(REJECTED_WAIVER):
                continue
            pat = w.get("asset", "")
            if fnmatch.fnmatch(asset.stem, pat) or fnmatch.fnmatch(asset.path.name, pat) or fnmatch.fnmatch(asset.rel, pat):
                self.used_waivers.add(i)
                return w
        return None

    def level(self, lint_id: str) -> str:
        return self.lint["levels"].get(lint_id, "fail")


NAME_RE = re.compile(r"^(?P<prefix>[a-z]+)_(?P<name>[a-z0-9]+(?:-[a-z0-9]+)*)(?:_(?P<variant>[a-z0-9]+(?:-[a-z0-9]+)*))?"
                     r"\.(?P<ext>[a-z0-9]+)$")


# ---------------------------------------------------------------- running and reporting

@dataclass
class AssetResult:
    asset: Asset
    findings: list[Finding]

    @property
    def failed(self) -> bool:
        return any(f.status == "fail" for f in self.findings)


def run_asset(asset: Asset, ctx: Context, only: set[str] | None = None) -> AssetResult:
    findings: list[Finding] = []
    for lid, ld in LINTS.items():
        if only and lid not in only:
            continue
        try:
            if not ld.applies(asset, ctx):
                continue
            got = ld.run(asset, ctx)
        except glb.GlbError as e:
            got = [Finding(lid, "fail", f"unreadable: {e}")]
        except Exception as e:  # a crashing lint is a failure, not a pass
            got = [Finding(lid, "fail", f"lint crashed: {type(e).__name__}: {e}")]
        for f in got:
            if f.level == "fail":
                f.waiver = ctx.waiver_for(asset, f.lint)
        findings += got
    return AssetResult(asset, findings)


SYMBOL = {"pass": ".", "warn": "w", "fail": "F", "waived": "v"}


def _cell(findings: list[Finding]) -> str:
    if not findings:
        return " "
    order = ["fail", "waived", "warn", "pass"]
    return SYMBOL[min((f.status for f in findings), key=order.index)]


def report(results: list[AssetResult], ctx: Context, verbose: bool = False) -> str:
    ids = [lid for lid in LINTS if any(f.lint == lid or f.lint.startswith(lid + "-") for r in results for f in r.findings)]
    lines = []
    width = max([len(r.asset.stem) for r in results] + [5])
    head = f"{'asset':{width}}  {'class':11} " + " ".join(f"{LINTS[i].code:>3}" for i in ids) + "  result"
    lines.append(head)
    lines.append("-" * len(head))
    for r in results:
        cells = []
        for i in ids:
            fs = [f for f in r.findings if f.lint == i or f.lint.startswith(i + "-")]
            cells.append(f"{_cell(fs):>3}")
        verdict = "FAIL" if r.failed else ("waived" if any(f.status == "waived" for f in r.findings)
                                           else ("warn" if any(f.status == "warn" for f in r.findings) else "ok"))
        lines.append(f"{r.asset.stem:{width}}  {(r.asset.cls or r.asset.kind):11} " + " ".join(cells) + f"  {verdict}")
    lines.append("")
    lines.append("key: . pass  w warn  F fail  v waived (lint-waivers.json)  blank = n/a.  columns: "
                 + ", ".join(f"{LINTS[i].code}=#{LINTS[i].number} {i}" for i in ids))
    details = [(r, f) for r in results for f in r.findings
               if f.status in ("fail", "warn") or (verbose and f.status == "waived")]
    if details:
        lines.append("")
        for r, f in details:
            tag = {"fail": "FAIL", "warn": "warn", "waived": "waived"}[f.status]
            why = f"  [waiver: {f.waiver.get('reason')}]" if f.waiver else ""
            lines.append(f"{tag:6} {r.asset.stem} {f.lint}: {f.message}{why}")
    n_fail = sum(r.failed for r in results)
    n_waived = sum(1 for r in results if not r.failed and any(f.status == "waived" for f in r.findings))
    n_ok = len(results) - n_fail - n_waived
    lines.append("")
    lines.append(f"{len(results)} assets: {n_ok} pass, {n_waived} pass with waivers, {n_fail} fail")
    return "\n".join(lines)


def unused_waivers(ctx: Context) -> list[dict]:
    return [w for i, w in enumerate(ctx.waivers) if i not in ctx.used_waivers]


def run(targets: Iterable[str], ctx: Context | None = None, only: set[str] | None = None) -> tuple[list[AssetResult], Context]:
    from . import checks  # noqa: F401  (registers the lints)
    ctx = ctx or Context()
    assets = ctx.resolve(targets)
    return [run_asset(a, ctx, only) for a in assets], ctx
