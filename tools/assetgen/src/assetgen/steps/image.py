"""Image steps: generate (FLUX 3 Klein via ComfyUI), load, cutout, tileable, palette, resize."""

from __future__ import annotations

import shutil
import textwrap
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

from .. import workflow
from . import step
from .comfyrun import run_workflow


def _size(v) -> tuple[int, int]:
    w, h = (v, v) if isinstance(v, int) else v
    return int(w), int(h)


def _snap16(n: int) -> int:
    return max(16, int(round(n / 16)) * 16)


@step("image.generate", gpu="image")
def generate(job, s: dict, inputs: list[Path]) -> list[Path]:
    prompt = job.prompt(s["prompt"])
    negative = job.brief.get("negative", "")
    w, h = (_snap16(x) for x in _size(s.get("size", 1024)))
    refs = [job.resolve(p) for p in job.brief.get("references", [])]
    f = job.cfg["flux3"]
    tpl = workflow.load("flux3_ref" if refs else "flux3_t2i")
    job.note_models(tpl.meta.get("models", []))
    outs = []
    for seed in job.seeds():
        params = {"prompt": prompt, "negative": negative, "width": w, "height": h, "batch": 1, "seed": seed,
                  "steps": f["steps"], "cfg": f["cfg"], "sampler": f["sampler"], "scheduler": f["scheduler"],
                  "unet": f["unet"], "text_encoder": f["text_encoder"], "vae": f["vae"],
                  "megapixels": round(w * h / 1024 ** 2, 2), "prefix": job.comfy_prefix(f"img_s{seed}")}
        graph = tpl.fill(params)
        for i, ref in enumerate(refs):
            graph[f"ref{i}"] = {"class_type": "LoadImage", "inputs": {"image": job.stage_input(ref)}}
            graph["refs"]["inputs"][f"images.image{i}"] = [f"ref{i}", 0]
        dest = job.step_dir / f"{job.name}_s{seed}.png"
        job.record(step="image.generate", seed=seed, prompt=prompt, negative=negative, size=[w, h],
                   workflow=tpl.name, workflow_sha256=tpl.sha256, references=[str(r) for r in refs], file=dest.name)
        if job.dry_run:
            _placeholder(dest, w, h, prompt)
        else:
            files = run_workflow(job, "image", graph, params["prefix"], (".png",))
            shutil.copy2(files[0], dest)
        outs.append(dest)
    return outs


def _placeholder(dest: Path, w: int, h: int, text: str) -> None:
    """Dry runs: a flat grey card with a dark blob, so the CPU steps after it have something to chew on."""
    img = Image.new("RGB", (w, h), (200, 200, 200))
    d = ImageDraw.Draw(img)
    d.ellipse([w * 0.25, h * 0.2, w * 0.75, h * 0.85], fill=(70, 90, 120))
    d.multiline_text((8, 8), "\n".join(textwrap.wrap("DRY RUN: " + text, 60)[:6]), fill=(20, 20, 20))
    img.save(dest)


@step("image.load")
def load(job, s: dict, inputs: list[Path]) -> list[Path]:
    src = job.resolve(s["path"])
    dest = job.step_dir / f"{job.name}{src.suffix.lower()}"
    shutil.copy2(src, dest)
    job.record(step="image.load", source=str(src), file=dest.name)
    return [dest]


_rembg_session = None


def _cutout_rgba(img: Image.Image, model: str) -> Image.Image:
    global _rembg_session
    from rembg import new_session, remove
    if _rembg_session is None:
        _rembg_session = new_session(model, providers=["CPUExecutionProvider"])
    return remove(img, session=_rembg_session)


def _key_cutout(img: Image.Image, tol: int = 40) -> Image.Image:
    """Fallback cutout: key out the corner colour (our prompts ask for a flat light-grey background)."""
    a = np.asarray(img.convert("RGB")).astype(np.int16)
    corners = np.array([a[0, 0], a[0, -1], a[-1, 0], a[-1, -1]]).mean(axis=0)
    alpha = (np.abs(a - corners).max(axis=2) > tol).astype(np.uint8) * 255
    out = img.convert("RGBA")
    out.putalpha(Image.fromarray(alpha))
    return out


def _trim_square(img: Image.Image, margin: float) -> Image.Image:
    bbox = img.getchannel("A").point(lambda v: 255 if v > 8 else 0).getbbox()
    if bbox:
        img = img.crop(bbox)
    side = int(max(img.size) * (1 + 2 * margin))
    canvas = Image.new("RGBA", (side, side), (0, 0, 0, 0))
    canvas.paste(img, ((side - img.width) // 2, (side - img.height) // 2))
    return canvas


@step("image.cutout")
def cutout(job, s: dict, inputs: list[Path]) -> list[Path]:
    """Background removal on the CPU (BiRefNet via rembg, MIT). No GPU lease needed."""
    model = s.get("model", "birefnet-general-lite")
    method = "key" if job.dry_run or s.get("method") == "key" else model
    job.note_models(["birefnet"] if method != "key" else [])
    outs = []
    for p in inputs:
        img = Image.open(p)
        rgba = _key_cutout(img) if method == "key" else _cutout_rgba(img, model)
        dest = job.step_dir / f"{p.stem}_cut.png"
        _trim_square(rgba, s.get("margin", 0.06)).save(dest)
        outs.append(dest)
    job.record(step="image.cutout", method=method, files=[o.name for o in outs])
    return outs


def make_tileable(a: np.ndarray, blend: float) -> np.ndarray:
    """Seamless wrap: cross-fade the image with a copy rolled by half its size. Near the borders the rolled
    copy shows (its edges are the original's interior, so they wrap cleanly); in the middle the original shows
    (hiding the rolled copy's seam). `blend` is the fade band as a fraction of the size."""
    h, w = a.shape[:2]
    rolled = np.roll(a, (h // 2, w // 2), axis=(0, 1))

    def ramp(n: int) -> np.ndarray:
        d = np.minimum(np.arange(n), np.arange(n)[::-1]) / max(1.0, blend * n)
        d = np.clip(d, 0, 1)
        return d * d * (3 - 2 * d)                       # smoothstep
    wgt = np.outer(ramp(h), ramp(w))[..., None]
    return (a * wgt + rolled * (1 - wgt)).astype(a.dtype)


@step("image.tileable")
def tileable(job, s: dict, inputs: list[Path]) -> list[Path]:
    outs = []
    for p in inputs:
        a = np.asarray(Image.open(p).convert("RGB")).astype(np.float32)
        dest = job.step_dir / f"{p.stem}_tile.png"
        Image.fromarray(np.clip(make_tileable(a, s.get("blend", 0.18)), 0, 255).astype(np.uint8)).save(dest)
        outs.append(dest)
    job.record(step="image.tileable", blend=s.get("blend", 0.18))
    return outs


@step("image.palette")
def palette(job, s: dict, inputs: list[Path]) -> list[Path]:
    """Snap colours to the master palette (docs/art/pipeline.md section 3). Skipped when no palette is set."""
    if not s.get("palette"):
        return inputs
    pal_img = Image.open(job.resolve(s["palette"])).convert("RGB")
    colors = np.unique(np.asarray(pal_img).reshape(-1, 3), axis=0)[:256]
    pal = Image.new("P", (1, 1))
    flat = colors.flatten().tolist()
    pal.putpalette(flat + flat[:3] * (256 - len(colors)))
    outs = []
    for p in inputs:
        dest = job.step_dir / f"{p.stem}_pal.png"
        Image.open(p).convert("RGB").quantize(palette=pal, dither=Image.Dither.NONE).convert("RGB").save(dest)
        outs.append(dest)
    job.record(step="image.palette", palette=s["palette"], colors=len(colors))
    return outs


@step("image.resize")
def resize(job, s: dict, inputs: list[Path]) -> list[Path]:
    """Last 2D step: also applies the final naming, <prefix>_<name>[_v<n>]_<size>.png."""
    outs = []
    for i, p in enumerate(inputs):
        img = Image.open(p)
        variant = f"_v{i + 1}" if len(inputs) > 1 else ""
        for size in s.get("sizes", [512]):
            w, h = _size(size)
            if s.get("fit", "contain") == "cover":
                scale = max(w / img.width, h / img.height)
                r = img.resize((round(img.width * scale), round(img.height * scale)), Image.LANCZOS)
                l, t = (r.width - w) // 2, (r.height - h) // 2
                r = r.crop((l, t, l + w, t + h))
            else:
                r = img.copy()
                r.thumbnail((w, h), Image.LANCZOS)
                canvas = Image.new("RGBA", (w, h), (0, 0, 0, 0))
                canvas.paste(r, ((w - r.width) // 2, (h - r.height) // 2))
                r = canvas
            dims = str(w) if w == h else f"{w}x{h}"
            dest = job.step_dir / f"{job.cls['prefix']}_{job.name}{variant}_{dims}.png"
            r.save(dest)
            outs.append(dest)
    job.record(step="image.resize", sizes=s.get("sizes"), fit=s.get("fit", "contain"))
    return outs
