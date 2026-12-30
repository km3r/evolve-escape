"""Mesh steps: Pixal3D image -> textured GLB (GPU, via ComfyUI), Blender decimate to the class budget (CPU)."""

from __future__ import annotations

import json
import shutil
import subprocess
from pathlib import Path

from .. import workflow
from ..config import TOOL_DIR
from . import step
from .comfyrun import run_workflow

NODE_MIN_FACES = 5000          # Pixal3DExportGLB's decimation_target minimum (and step)


@step("mesh.pixal3d", gpu="mesh")
def pixal3d(job, s: dict, inputs: list[Path]) -> list[Path]:
    p3 = job.cfg["pixal3d"]
    tpl = workflow.load("pixal3d")
    job.note_models(tpl.meta.get("models", []))
    budget = int(job.cls.get("triangles", NODE_MIN_FACES))
    target = max(NODE_MIN_FACES, -(-budget // NODE_MIN_FACES) * NODE_MIN_FACES)
    tex = max(512, int(s.get("texture_size", job.cls.get("texture", 1024))) // 512 * 512)
    outs = []
    for i, img in enumerate(inputs):
        seed = job.base_seed + i
        params = {"image": job.stage_input(img), "seed": seed, "pipeline_type": p3["pipeline_type"],
                  "vram_mode": p3["vram_mode"], "steps": p3["steps"], "guidance": p3["guidance"],
                  "decimation_target": target, "texture_size": tex, "prefix": job.comfy_prefix(f"{img.stem}_mesh")}
        dest = job.step_dir / f"{img.stem}.glb"
        job.record(step="mesh.pixal3d", seed=seed, source=img.name, decimation_target=target, texture_size=tex,
                   workflow=tpl.name, workflow_sha256=tpl.sha256, file=dest.name)
        if job.dry_run:
            _placeholder_glb(dest)
        else:
            files = run_workflow(job, "mesh", tpl.fill(params), params["prefix"], (".glb",))
            shutil.copy2(files[-1], dest)
        outs.append(dest)
    return outs


def _placeholder_glb(dest: Path) -> None:
    """Dry runs: a valid one-triangle glTF binary so the decimate step can be exercised."""
    import struct
    pos = struct.pack("<9f", 0, 0, 0, 1, 0, 0, 0, 1, 0)
    gltf = {"asset": {"version": "2.0"}, "scenes": [{"nodes": [0]}], "scene": 0, "nodes": [{"mesh": 0}],
            "meshes": [{"primitives": [{"attributes": {"POSITION": 0}}]}],
            "accessors": [{"bufferView": 0, "componentType": 5126, "count": 3, "type": "VEC3",
                           "min": [0, 0, 0], "max": [1, 1, 0]}],
            "bufferViews": [{"buffer": 0, "byteLength": len(pos)}], "buffers": [{"byteLength": len(pos)}]}
    js = json.dumps(gltf).encode()
    js += b" " * (-len(js) % 4)
    body = struct.pack("<II", len(js), 0x4E4F534A) + js + struct.pack("<II", len(pos), 0x004E4942) + pos
    dest.write_bytes(struct.pack("<III", 0x46546C67, 2, 12 + len(body)) + body)


@step("mesh.load")
def load(job, s: dict, inputs: list[Path]) -> list[Path]:
    """CPU: start from an existing mesh (a GLB under the repo, e.g. an earlier run's decimated mesh), so later CPU steps
    (palette, rig) can be re-run without the GPU (M6 B3: colour fixes on accepted meshes)."""
    src = job.resolve(s["path"])
    dest = job.step_dir / src.name
    shutil.copy2(src, dest)
    job.record(step="mesh.load", source=str(src), file=dest.name)
    return [dest]


@step("mesh.decimate")
def decimate(job, s: dict, inputs: list[Path]) -> list[Path]:
    """Blender headless: optional relax, collapse-decimate to the class triangle budget, keep the generated texture,
    flat or smooth shading (settings `shading`, `relax`, `post_relax`, `normal_smooth`, `remesh`: voxel rebuild first,
    as a fraction of the model's size), export GLB.
    The final files get the pipeline.md naming: <prefix>_<name>[_<variant>].glb."""
    blender = Path(job.cfg["blender"])
    target = int(s.get("triangles", job.cls.get("triangles", 5000)))
    if job.brief.get("glow_raise"):
        target = int(target * 0.8)  # the palette step's raised glow band (cut + extruded walls) needs ~20% of the budget
    shading = str(s.get("shading", "flat"))
    relax = int(s.get("relax", 0))
    post_relax = int(s.get("post_relax", 0))
    normal_smooth = int(s.get("normal_smooth", 0))
    if shading not in ("flat", "smooth", "soft"):
        raise ValueError(f"mesh.decimate: shading must be flat, smooth or soft, not {shading!r}")
    script = TOOL_DIR / "blender" / "decimate.py"
    outs = []
    for i, src in enumerate(inputs):
        suffix = f"_v{i + 1}" if len(inputs) > 1 else ""
        dest = job.step_dir / f"{job.cls['prefix']}_{job.name}{suffix}.glb"
        report = job.step_dir / f"{dest.stem}.report.json"
        if not blender.exists():
            raise FileNotFoundError(f"Blender not found at {blender} (set 'blender' in config.local.json)")
        cmd = [str(blender), "--background", "--factory-startup", "--python", str(script), "--",
               str(src), str(dest), str(target), str(report), shading, str(relax), str(post_relax), str(normal_smooth),
               "1" if s.get("srgb_fix") else "0", str(float(s.get("remesh", 0))),
               str(int(job.brief.get("skin", 0))),  # a brief's "skin" (voxels): hollow shells become one solid body
               str(int(s.get("unblock", 20))), str(float(s.get("planar", 0)))]
        res = subprocess.run(cmd, capture_output=True, text=True, timeout=900)
        if res.returncode != 0 or not dest.exists():
            raise RuntimeError(f"Blender decimate failed ({res.returncode}):\n{res.stdout[-3000:]}\n{res.stderr[-3000:]}")
        info = json.loads(report.read_text()) if report.exists() else {}
        job.record(step="mesh.decimate", source=src.name, file=dest.name, target_triangles=target, **info)
        outs.append(dest)
    return outs


@step("mesh.palette")
def palette(job, s: dict, inputs: list[Path]) -> list[Path]:
    """Blender headless: snap the generated texture to the master palette (Q-073; docs/art/m6-art-plan.md section 3a).
    Settings: `mode` "texture" (option B: texels snapped, UVs kept) or "flat" (option C: <= `max_colours` flat colour
    blocks per shape, small islands merged, swatch UVs into pal_master), `palette` (a data/palettes/*.json name),
    `min_island` (fraction of faces), `concept` (texture mode: the concept image whose flat colours define the materials,
which strips the light and shadow baked into the generated texture). Hostile red and pickup gold only apply to the
classes their swatch allows."""
    blender = Path(job.cfg["blender"])
    mode = str(s.get("mode", "flat"))
    pal = TOOL_DIR / "data" / "palettes" / f"{s.get('palette', 'master')}.json"
    script = TOOL_DIR / "blender" / "palette.py"
    outs = []
    for src in inputs:
        dest = job.step_dir / src.name
        report = job.step_dir / f"{src.stem}.palette.json"
        concept = s.get("concept") or "-"
        if concept != "-":
            concept = str(job.resolve(concept))
        cmd = [str(blender), "--background", "--factory-startup", "--python", str(script), "--", str(src), str(dest),
               str(pal), job.brief["class"], mode, str(report), str(s.get("min_island", 0.02)),
               str(job.brief.get("materials", s.get("max_colours", 5))),  # a brief's "materials" wins (Bulwark: 5)
               concept, ",".join(job.brief.get("swatches", [])) or "-",  # a brief's "swatches" limit the colours
               str(float(job.brief.get("glow_raise", 0)))]  # and "glow_raise" lifts glowing parts off the surface
        res = subprocess.run(cmd, capture_output=True, text=True, timeout=900)
        if res.returncode != 0 or not dest.exists():
            raise RuntimeError(f"Blender palette failed ({res.returncode}):\n{res.stdout[-3000:]}\n{res.stderr[-3000:]}")
        info = json.loads(report.read_text()) if report.exists() else {}
        job.record(step="mesh.palette", source=src.name, file=dest.name, palette=pal.name, **info)
        outs.append(dest)
    return outs


@step("mesh.zones")
def zones(job, s: dict, inputs: list[Path]) -> list[Path]:
    """Blender headless: straight flat colour zones instead of the generated texture (N1 Issue 18). The brief's "zones"
    names the planes that cut the mesh, each zone's swatch and extra rigid parts (blender/zones.py)."""
    if not job.brief.get("zones"):
        raise ValueError(f"{job.name}: the mesh.zones step needs a \"zones\" entry in the brief")
    blender = Path(job.cfg["blender"])
    pal = TOOL_DIR / "data" / "palettes" / f"{s.get('palette', 'master')}.json"
    script = TOOL_DIR / "blender" / "zones.py"
    spec = job.step_dir / "zones.json"
    spec.write_text(json.dumps(job.brief["zones"]), encoding="utf-8")
    outs = []
    for src in inputs:
        dest = job.step_dir / src.name
        report = job.step_dir / f"{src.stem}.zones.json"
        cmd = [str(blender), "--background", "--factory-startup", "--python-exit-code", "1", "--python", str(script), "--",
               str(src), str(dest), str(pal), str(spec), str(report)]
        res = subprocess.run(cmd, capture_output=True, text=True, timeout=900)
        if res.returncode != 0 or not dest.exists():
            raise RuntimeError(f"Blender zones failed ({res.returncode}):\n{res.stdout[-3000:]}\n{res.stderr[-3000:]}")
        job.record(step="mesh.zones", source=src.name, file=dest.name, palette=pal.name, **json.loads(report.read_text()))
        outs.append(dest)
    return outs


@step("mesh.sculpt")
def sculpt(job, s: dict, inputs: list[Path]) -> list[Path]:
    """Blender headless: model a player character from clean solids (blender/sculpt.py; the brief's "sculpt" is its spec,
    a path under the repo). CPU only, no AI in the mesh; the concept picture is only the design."""
    spec = TOOL_DIR.parents[1] / job.brief["sculpt"]
    dest = job.step_dir / f"{job.cls['prefix']}_{job.name}.glb"
    cmd = [str(Path(job.cfg["blender"])), "--background", "--factory-startup", "--python-exit-code", "1", "--python",
           str(TOOL_DIR / "blender" / "sculpt.py"), "--", str(spec), str(dest)]
    res = subprocess.run(cmd, capture_output=True, text=True, timeout=900)
    if not dest.exists():
        raise RuntimeError(f"Blender sculpt failed ({res.returncode}):\n{res.stdout[-3000:]}\n{res.stderr[-3000:]}")
    job.record(step="mesh.sculpt", source=str(job.brief["sculpt"]), file=dest.name,
               report=next((l for l in res.stdout.splitlines() if l.startswith("SCULPT")), ""))
    return [dest]


@step("mesh.rig")
def rig(job, s: dict, inputs: list[Path]) -> list[Path]:
    """Blender headless: rig a character on the shared biped and key the shared clip set (Q-120 (b); blender/rig.py).
    Joints are fitted to the mesh; a brief can override them with "rig": {...} (fractions of the height)."""
    blender = Path(job.cfg["blender"])
    script = TOOL_DIR / "blender" / "rig.py"
    outs = []
    for src in inputs:
        dest = job.step_dir / src.name
        report = job.step_dir / f"{src.stem}.rig.json"
        extra = dict(job.brief.get("rig") or {})
        known = src.with_suffix(".joints.json")  # mesh.sculpt: exact joints and weights
        if known.exists():
            extra = {**json.loads(known.read_text(encoding="utf-8")), **extra}
        if job.brief.get("regions"):  # per-body-part colours (blender/rig.py "region colours")
            extra["regions"] = job.brief["regions"]
            extra["palette"] = str(TOOL_DIR / "data" / "palettes" / f"{s.get('palette', 'master')}.json")
        overrides = "-"
        if extra:
            overrides = str(job.step_dir / "rig.overrides.json")
            Path(overrides).write_text(json.dumps(extra))
        cmd = [str(blender), "--background", "--factory-startup", "--python", str(script), "--", str(src), str(dest),
               str(report), overrides]
        res = subprocess.run(cmd, capture_output=True, text=True, timeout=900)
        if res.returncode != 0 or not dest.exists():
            raise RuntimeError(f"Blender rig failed ({res.returncode}): " + res.stdout[-3000:] + res.stderr[-3000:])
        info = json.loads(report.read_text()) if report.exists() else {}
        job.record(step="mesh.rig", source=src.name, file=dest.name, **info)
        outs.append(dest)
    return outs
