"""Briefs -> recipes -> steps, with a provenance record for every run.

A brief is `art-src/<class>/<name>/brief.json` (docs/art/pipeline.md section 4's proposed layout). Each run
writes `art-src/<class>/<name>/gen/<run-id>/` with one folder per step, `final/` (the last step's files) and
`provenance.json` (everything licenses.md needs: tools, model licenses, prompts, seeds, workflow hashes).
"""

from __future__ import annotations

import json
import logging
import re
import shutil
import time
from datetime import datetime
from pathlib import Path
from typing import Any

from . import steps as steps_pkg
from .config import REPO_DIR, Config

log = logging.getLogger("assetgen")
_REF = re.compile(r"^\{(brief|class)\.(\w+)\}$")


class BriefError(ValueError):
    pass


def load_brief(cfg: Config, ref: str | Path) -> tuple[dict, Path]:
    """`ref` is a brief.json path, its folder, or "<class>/<name>" under art-src."""
    p = Path(ref)
    if not p.exists():
        p = cfg.art_src / ref
    if p.is_dir():
        p = p / "brief.json"
    if not p.exists():
        raise BriefError(f"no brief at {ref} (looked for {p})")
    brief = json.loads(p.read_text(encoding="utf-8"))
    brief.setdefault("name", p.parent.name)
    brief.setdefault("class", p.parent.parent.name)
    check_brief(cfg, brief)
    return brief, p


def check_brief(cfg: Config, brief: dict) -> None:
    for key in ("name", "class", "recipe", "subject"):
        if not brief.get(key):
            raise BriefError(f"brief needs '{key}'")
    if not re.fullmatch(r"[a-z0-9]+(-[a-z0-9]+)*", brief["name"]):
        raise BriefError(f"name {brief['name']!r} must be kebab-case")
    if brief["class"] not in cfg.classes:
        raise BriefError(f"unknown class {brief['class']!r}; known: {sorted(cfg.classes)}")
    if brief["recipe"] not in cfg.recipes:
        raise BriefError(f"unknown recipe {brief['recipe']!r}; known: {sorted(cfg.recipes)}")
    text = " ".join(str(brief.get(k, "")) for k in ("subject", "motif", "negative")).lower()
    banned = [t for t in cfg.raw.get("banned_terms", []) if t.lower() in text]
    if banned:
        raise BriefError(f"brief uses banned terms {banned} (no artists, studios or other games' IP)")


class Job:
    """State shared by the steps of one run."""

    def __init__(self, cfg: Config, brief: dict, brief_path: Path, *, rt=None, tier: str | None = None,
                 dry_run: bool = False, run_id: str | None = None):
        self.cfg, self.brief, self.brief_path, self.rt, self.dry_run = cfg, brief, brief_path, rt, dry_run
        self.tier = tier
        self.name = brief["name"]
        self.cls = cfg.classes[brief["class"]]
        self.run_id = run_id or datetime.now().strftime("%Y%m%d-%H%M%S")
        self.run_dir = brief_path.parent / "gen" / self.run_id
        self.step_dir = self.run_dir
        self.base_seed = int(brief.get("seed", 1000))
        self.records: list[dict] = []
        self.models: set[str] = set()
        self.warnings: list[str] = []

    # --- helpers for steps ------------------------------------------------------------------

    def seeds(self) -> list[int]:
        return [self.base_seed + i for i in range(int(self.brief.get("variants", 1)))]

    def prompt(self, template_id: str) -> str:
        fields = {"motif": "", "look": self.cfg.prompts.get("default_look", ""), "lighting": self.cfg.prompts.get("default_lighting", ""), **self.cls, **self.brief}
        try:
            text = self.cfg.prompts[template_id].format_map(fields)
        except KeyError as e:
            raise BriefError(f"prompt template {template_id!r} needs brief field {e}") from None
        return re.sub(r"\s+,", ",", re.sub(r",\s*,", ",", text)).strip()

    def resolve(self, p: str | Path) -> Path:
        q = Path(p)
        for base in (Path.cwd(), self.brief_path.parent, REPO_DIR):
            if (base / q).exists():
                return (base / q).resolve()
        if q.exists():
            return q.resolve()
        raise FileNotFoundError(f"{p} not found (relative to the brief, the repo or the current folder)")

    def comfy_prefix(self, tag: str) -> str:
        return f"assetgen/{self.run_id}/{self.name}_{tag}"

    def stage_input(self, path: Path) -> str:
        """Copy a file into ComfyUI's input folder; return the name LoadImage wants."""
        name = f"{self.run_id}_{self.name}_{path.name}"
        if not self.dry_run:
            d = self.cfg.path("comfyui", "input_dir")
            d.mkdir(parents=True, exist_ok=True)
            shutil.copy2(path, d / name)
        return name

    def note_models(self, ids) -> None:
        self.models.update(ids)

    def record(self, **kw: Any) -> None:
        self.records.append(kw)

    def warn(self, msg: str) -> None:
        log.warning(msg)
        self.warnings.append(msg)


def _settings(job: Job, raw: dict) -> dict:
    def sub(v: Any) -> Any:
        if isinstance(v, str):
            m = _REF.match(v)
            if m:
                src = job.brief if m.group(1) == "brief" else job.cls
                return src.get(m.group(2))
        return v
    return {k: sub(v) for k, v in raw.items() if k != "use"}


def run(cfg: Config, brief: dict, brief_path: Path, **kw) -> Job:
    registry = steps_pkg.load_all()
    job = Job(cfg, brief, brief_path, **kw)
    recipe = cfg.recipes[brief["recipe"]]
    needs_gpu = any(registry[s["use"]].gpu for s in recipe["steps"])
    if needs_gpu and job.rt is None and not job.dry_run:
        raise RuntimeError("this recipe needs the GPU; run it with a GpuRuntime (the CLI does this)")
    job.run_dir.mkdir(parents=True, exist_ok=True)
    started = time.time()
    files: list[Path] = []
    status = "ok"
    try:
        for i, raw in enumerate(recipe["steps"], 1):
            sid = raw["use"]
            if sid not in registry:
                raise RuntimeError(f"recipe {brief['recipe']!r} uses unknown step {sid!r}")
            job.step_dir = job.run_dir / f"{i:02d}_{sid}"
            job.step_dir.mkdir(exist_ok=True)
            t0 = time.time()
            log.info("[%s] step %d/%d %s", job.name, i, len(recipe["steps"]), sid)
            files = registry[sid](job, _settings(job, raw), files)
            log.info("[%s] %s -> %d file(s) in %.1f s", job.name, sid, len(files), time.time() - t0)
        final = job.run_dir / "final"
        final.mkdir(exist_ok=True)
        for f in files:
            shutil.copy2(f, final / f.name)
    except BaseException as e:
        status = f"failed: {type(e).__name__}: {e}"
        raise
    finally:
        _write_provenance(job, brief, started, status, files)
    return job


def pipeline_version() -> dict:
    """The code that made an asset (M6: accepted assets must stay reproducible while the pipeline keeps changing):
    the git commit, whether tools/assetgen had uncommitted edits, and a hash of the Blender scripts, step code and
    data actually used, so a run made with uncommitted edits can still be matched to its code later."""
    import hashlib
    import subprocess
    from .config import TOOL_DIR
    h = hashlib.sha256()
    for sub in ("blender", "src/assetgen", "data"):
        for f in sorted((TOOL_DIR / sub).rglob("*")):
            if f.is_file() and f.suffix in (".py", ".json"):
                h.update(f.relative_to(TOOL_DIR).as_posix().encode())
                h.update(f.read_bytes())
    out = {"code_sha256": h.hexdigest()[:16]}
    try:
        git = ["git", "-C", str(TOOL_DIR)]
        out["git_commit"] = subprocess.run(git + ["rev-parse", "HEAD"], capture_output=True, text=True, timeout=10).stdout.strip()
        dirty = subprocess.run(git + ["status", "--porcelain", "--", "."], capture_output=True, text=True, timeout=10).stdout
        out["uncommitted_edits"] = bool(dirty.strip())
    except (OSError, subprocess.SubprocessError):
        out["git_commit"] = None
    return out


def _write_provenance(job: Job, brief: dict, started: float, status: str, files: list[Path]) -> None:
    cfg = job.cfg
    models = {m: cfg["models"][m] for m in sorted(job.models) if m in cfg["models"]}
    prov = {
        "asset": f"{job.cls['prefix']}_{job.name}", "brief": brief, "recipe": brief["recipe"],
        "recipe_steps": cfg.recipes[brief["recipe"]]["steps"], "run_id": job.run_id, "status": status,
        "dry_run": job.dry_run, "started": datetime.fromtimestamp(started).isoformat(timespec="seconds"),
        "seconds": round(time.time() - started, 1),
        "governor": {"tenant": cfg["governor"]["tenant"], "tier": job.tier or cfg["governor"]["default_tier"]},
        "tool": "tools/assetgen", "pipeline": pipeline_version(), "models": models, "steps": job.records, "warnings": job.warnings,
        "final": [f.name for f in files] if status == "ok" else [],
    }
    (job.run_dir / "provenance.json").write_text(json.dumps(prov, indent=2), encoding="utf-8")


def ledger_row(prov: dict) -> str:
    """A row for docs/art/licenses.md's asset ledger."""
    tools = "; ".join(f"{m['name']}" for m in prov["models"].values()) or "assetgen (CPU steps only)"
    lic = "; ".join(sorted({m["license"] for m in prov["models"].values()})) or "n/a"
    prompts = [r["prompt"] for r in prov["steps"] if "prompt" in r]
    seeds = sorted({r["seed"] for r in prov["steps"] if "seed" in r})
    date = prov["started"][:10]
    notes = f"run {prov['run_id']}; seeds {seeds}; raw: gen/{prov['run_id']}/; cleanup: TBD"
    prompt = (prompts[0][:140] + "...") if prompts and len(prompts[0]) > 140 else (prompts[0] if prompts else "-")
    return f"| {prov['asset']} | {tools} | {prompt} | {lic} | {date} | {notes} |"
