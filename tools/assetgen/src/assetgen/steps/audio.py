"""Audio steps: generate with MOSS-SoundEffect (GPU, via our model server), then finish on the CPU."""

from __future__ import annotations

import json
import shutil
import subprocess
import urllib.error
import urllib.request
import wave
from pathlib import Path

import numpy as np

from . import step


def _post(url: str, body: dict, timeout: float) -> dict:
    req = urllib.request.Request(url, data=json.dumps(body).encode(), method="POST",
                                 headers={"Content-Type": "application/json"})
    try:
        with urllib.request.urlopen(req, timeout=timeout) as r:
            return json.loads(r.read())
    except urllib.error.HTTPError as e:
        raise RuntimeError(f"MOSS server {e.code}: {e.read().decode(errors='replace')[:1000]}") from None


@step("audio.generate", gpu="audio")
def generate(job, s: dict, inputs: list[Path]) -> list[Path]:
    prompt = job.prompt(s["prompt"])
    seconds = float(s.get("seconds") or 2.0)
    steps = int(job.brief.get("steps", 50))
    cfg_scale = float(job.brief.get("cfg", 4.0))
    job.note_models(["moss-sfx"])
    url = f"http://127.0.0.1:{job.cfg['moss']['port']}/generate"
    outs = []
    for seed in job.seeds():
        dest = job.step_dir / f"{job.name}_s{seed}.wav"
        job.record(step="audio.generate", seed=seed, prompt=prompt, seconds=seconds, steps=steps, cfg=cfg_scale,
                   file=dest.name)
        if job.dry_run:
            _placeholder_wav(dest, seconds, seed)
        else:
            body = {"prompt": prompt, "seconds": seconds, "steps": steps, "cfg": cfg_scale, "seed": seed,
                    "out": str(dest), "canvas_seconds": job.brief.get("canvas_seconds")}
            job.rt.run("audio", "moss", lambda b=body: _post(url, b, timeout=900), tier=job.tier)
        outs.append(dest)
    return outs


def _placeholder_wav(dest: Path, seconds: float, seed: int) -> None:
    sr = 48000
    t = np.arange(int(sr * seconds)) / sr
    rng = np.random.default_rng(seed)
    x = (np.sin(2 * np.pi * 440 * t) * 0.3 + rng.normal(0, 0.05, t.size)) * np.exp(-4 * t)
    x = np.concatenate([np.zeros(sr // 10), x, np.zeros(sr // 10)])
    write_wav(dest, x[:, None], sr)


def read_wav(path: Path) -> tuple[np.ndarray, int]:
    with wave.open(str(path), "rb") as w:
        sr, ch, width = w.getframerate(), w.getnchannels(), w.getsampwidth()
        raw = w.readframes(w.getnframes())
    if width != 2:
        raise ValueError(f"{path}: expected 16-bit PCM, got {8 * width}-bit")
    return np.frombuffer(raw, dtype="<i2").reshape(-1, ch).astype(np.float32) / 32768.0, sr


def write_wav(path: Path, x: np.ndarray, sr: int) -> None:
    pcm = (np.clip(x, -1, 1) * 32767).astype("<i2")
    with wave.open(str(path), "wb") as w:
        w.setnchannels(pcm.shape[1])
        w.setsampwidth(2)
        w.setframerate(sr)
        w.writeframes(pcm.tobytes())


def finish(x: np.ndarray, sr: int, *, peak_db: float, fade_ms: float, gate_db: float = -50.0,
           pad_ms: float = 10.0) -> np.ndarray:
    """Trim silence at both ends, peak-normalise, short fade-in (anti-click) and fade-out."""
    level = np.abs(x).max(axis=1)
    loud = np.nonzero(level > 10 ** (gate_db / 20))[0]
    if loud.size:
        pad = int(sr * pad_ms / 1000)
        x = x[max(0, loud[0] - pad): loud[-1] + pad + 1]
    peak = np.abs(x).max()
    if peak > 0:
        x = x * (10 ** (peak_db / 20) / peak)
    n_in = min(len(x), int(sr * 0.002))
    n_out = min(len(x), int(sr * fade_ms / 1000))
    x = x.copy()
    if n_in:
        x[:n_in] *= np.linspace(0, 1, n_in)[:, None]
    if n_out:
        x[-n_out:] *= np.linspace(1, 0, n_out)[:, None]
    return x


@step("audio.finish")
def finish_step(job, s: dict, inputs: list[Path]) -> list[Path]:
    ffmpeg = shutil.which(job.cfg.raw.get("ffmpeg", "ffmpeg"))
    formats = s.get("formats", ["wav"])
    outs = []
    for i, src in enumerate(inputs):
        x, sr = read_wav(src)
        y = finish(x, sr, peak_db=float(s.get("peak_db", -1.0)), fade_ms=float(s.get("fade_ms", 30)))
        suffix = f"_v{i + 1}" if len(inputs) > 1 else ""
        base = job.step_dir / f"{job.cls['prefix']}_{job.name}{suffix}"
        wav = base.with_suffix(".wav")
        write_wav(wav, y, sr)
        if "wav" in formats:
            outs.append(wav)
        if "ogg" in formats:
            if ffmpeg:
                ogg = base.with_suffix(".ogg")
                subprocess.run([ffmpeg, "-y", "-loglevel", "error", "-i", str(wav), "-c:a", "libvorbis",
                                "-q:a", "5", str(ogg)], check=True)
                outs.append(ogg)
            else:
                job.warn("ffmpeg not found: skipped .ogg")
        job.record(step="audio.finish", source=src.name, seconds=round(len(y) / sr, 3), sample_rate=sr,
                   files=[o.name for o in outs if o.stem == base.name])
    return outs
