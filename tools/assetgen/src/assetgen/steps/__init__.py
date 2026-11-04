"""Step plug-ins, registered by ID. A recipe (data/recipes.json) is a list of these.

A step is `fn(job, settings, inputs) -> outputs`: it gets the previous step's files and returns its own.
New pipeline stages are new steps here plus recipe entries; the runner never changes (CLAUDE.md rule 9).
"""

from __future__ import annotations

from typing import Callable

STEPS: dict[str, Callable] = {}


def step(step_id: str, *, gpu: str | None = None):
    """Register a step. `gpu` names the kind of GPU work it does (image / mesh / audio), or None for CPU."""
    def deco(fn):
        fn.step_id, fn.gpu = step_id, gpu
        STEPS[step_id] = fn
        return fn
    return deco


def load_all() -> dict[str, Callable]:
    from . import audio, image, mesh  # noqa: F401  (importing registers them)
    return STEPS
