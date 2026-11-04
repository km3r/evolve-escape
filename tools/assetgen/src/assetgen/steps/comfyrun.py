"""Run one ComfyUI workflow as one unit of governed GPU work and collect its output files."""

from __future__ import annotations

import time
from pathlib import Path

from ..comfy import Comfy


def run_workflow(job, kind: str, graph: dict, prefix: str, suffixes: tuple[str, ...]) -> list[Path]:
    cfg = job.cfg
    out_root = cfg.path("comfyui", "output_dir")
    comfy = Comfy(f"http://127.0.0.1:{cfg['comfyui']['port']}")

    def unit() -> list[Path]:
        started = time.time()
        pid = comfy.queue(graph)
        comfy.wait(pid, interrupted=lambda: job.rt.preempted)
        # Output nodes write under the prefix we chose (unique per job), so look there instead of parsing each
        # node's own UI payload.
        base = out_root / prefix
        files = sorted((p for p in base.parent.glob(base.name + "*")
                        if p.suffix.lower() in suffixes and p.stat().st_mtime >= started - 1),
                       key=lambda p: p.stat().st_mtime)
        if not files:
            raise RuntimeError(f"ComfyUI finished but wrote no {suffixes} under {base}*")
        return files

    return job.rt.run(kind, "comfyui", unit, tier=job.tier)
