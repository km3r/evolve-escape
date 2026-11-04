"""ComfyUI API-format workflow templates with {{placeholders}}."""

from __future__ import annotations

import copy
import hashlib
import json
import re
from pathlib import Path
from typing import Any

from .config import WORKFLOW_DIR

_WHOLE = re.compile(r"^\{\{(\w+)\}\}$")
_PART = re.compile(r"\{\{(\w+)\}\}")


class Template:
    def __init__(self, name: str, graph: dict, meta: dict, sha256: str):
        self.name, self.graph, self.meta, self.sha256 = name, graph, meta, sha256

    def placeholders(self) -> set[str]:
        found: set[str] = set()

        def walk(v: Any) -> None:
            if isinstance(v, str):
                found.update(_PART.findall(v))
            elif isinstance(v, dict):
                for x in v.values():
                    walk(x)
            elif isinstance(v, list):
                for x in v:
                    walk(x)
        walk(self.graph)
        return found

    def fill(self, params: dict[str, Any]) -> dict:
        """A copy with every placeholder replaced. A value that is exactly "{{x}}" takes params[x] with its
        type (ints stay ints); placeholders inside longer strings are formatted as text."""
        missing = self.placeholders() - params.keys()
        if missing:
            raise KeyError(f"workflow {self.name}: missing parameters {sorted(missing)}")

        def sub(v: Any) -> Any:
            if isinstance(v, str):
                m = _WHOLE.match(v)
                if m:
                    return params[m.group(1)]
                return _PART.sub(lambda mm: str(params[mm.group(1)]), v)
            if isinstance(v, dict):
                return {k: sub(x) for k, x in v.items()}
            if isinstance(v, list):
                return [sub(x) for x in v]
            return v
        return sub(copy.deepcopy(self.graph))


def load(name: str, directory: Path = WORKFLOW_DIR) -> Template:
    path = directory / f"{name}.json"
    text = path.read_text(encoding="utf-8")
    data = json.loads(text)
    meta = data.pop("__meta__", {})
    return Template(name, data, meta, hashlib.sha256(text.encode()).hexdigest())


def validate(graph: dict, object_info: dict) -> list[str]:
    """Problems with a filled graph against ComfyUI's /object_info: unknown node classes, unknown inputs,
    links to missing nodes. Dotted inputs ("images.image0") are checked by their first part."""
    problems = []
    for nid, node in graph.items():
        cls = node.get("class_type")
        info = object_info.get(cls)
        if info is None:
            problems.append(f"{nid}: node class {cls!r} is not installed")
            continue
        spec = info.get("input", {})
        known = set(spec.get("required", {})) | set(spec.get("optional", {}))
        for key, val in node.get("inputs", {}).items():
            if key.split(".")[0] not in known:
                problems.append(f"{nid} ({cls}): unknown input {key!r}")
            if isinstance(val, list) and len(val) == 2 and isinstance(val[1], int) and val[0] not in graph:
                problems.append(f"{nid} ({cls}): input {key!r} links to missing node {val[0]!r}")
        for req in spec.get("required", {}):
            if not any(k.split(".")[0] == req for k in node.get("inputs", {})):
                problems.append(f"{nid} ({cls}): required input {req!r} not set")
    return problems
