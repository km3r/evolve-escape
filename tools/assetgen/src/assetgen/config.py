"""Settings and data registries (config.json, data/*.json), with config.local.json merged on top."""

from __future__ import annotations

import json
from dataclasses import dataclass
from pathlib import Path
from typing import Any

TOOL_DIR = Path(__file__).resolve().parents[2]          # tools/assetgen
REPO_DIR = TOOL_DIR.parents[1]                          # repo root
DATA_DIR = TOOL_DIR / "data"
WORKFLOW_DIR = TOOL_DIR / "workflows"


def _load(path: Path) -> dict:
    with open(path, encoding="utf-8") as f:
        return json.load(f)


def _strip_docs(d: Any) -> Any:
    """Drop "_doc"-style keys (comments in our JSON)."""
    if isinstance(d, dict):
        return {k: _strip_docs(v) for k, v in d.items() if not k.startswith("_")}
    if isinstance(d, list):
        return [_strip_docs(v) for v in d]
    return d


def _merge(base: dict, over: dict) -> dict:
    out = dict(base)
    for k, v in over.items():
        out[k] = _merge(out[k], v) if isinstance(v, dict) and isinstance(out.get(k), dict) else v
    return out


@dataclass
class Config:
    raw: dict
    classes: dict
    prompts: dict
    recipes: dict

    def __getitem__(self, key: str) -> Any:
        return self.raw[key]

    def path(self, *keys: str) -> Path:
        v: Any = self.raw
        for k in keys:
            v = v[k]
        return Path(self.expand(v))

    def expand(self, s: str) -> str:
        return (s.replace("{runtime}", self.raw["runtime"]).replace("{home}", str(Path.home()))
                 .replace("{repo}", str(REPO_DIR)).replace("\\", "/"))

    @property
    def art_src(self) -> Path:
        return REPO_DIR / "art-src"


def load(config_path: Path | None = None) -> Config:
    raw = _load(config_path or TOOL_DIR / "config.json")
    local = TOOL_DIR / "config.local.json"
    if config_path is None and local.exists():
        raw = _merge(raw, _load(local))
    raw = _strip_docs(raw)
    raw["runtime"] = raw["runtime"].replace("{home}", str(Path.home())).replace("\\", "/")
    return Config(raw=raw, classes=_strip_docs(_load(DATA_DIR / "classes.json")),
                  prompts=_strip_docs(_load(DATA_DIR / "prompts.json")),
                  recipes=_strip_docs(_load(DATA_DIR / "recipes.json")))
