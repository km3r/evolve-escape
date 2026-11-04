"""MOSS-SoundEffect v2.0 as a tiny local HTTP server, so assetgen can start and stop it under its gpushare lease.

Run with the MOSS venv's python (setup.ps1 creates it):
    python moss_server.py --port 8198 --model OpenMOSS-Team/MOSS-SoundEffect-v2.0

GET  /health    200 once the model is loaded (assetgen waits for this before sending work)
POST /generate  {"prompt", "seconds", "steps", "cfg", "seed", "out"} -> writes 16-bit PCM WAV to "out"

The model loads before the server listens, so "healthy" means "VRAM allocated and ready". The process is
killed (not asked) when the GPU is handed back; that is how the VRAM is freed.
"""

import argparse
import json
import threading
import time
import wave
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

import numpy as np
import torch

ap = argparse.ArgumentParser()
ap.add_argument("--port", type=int, default=8198)
ap.add_argument("--model", default="OpenMOSS-Team/MOSS-SoundEffect-v2.0")
args = ap.parse_args()

from moss_soundeffect_v2 import MossSoundEffectPipeline  # noqa: E402  (after argparse so --help is fast)

pipe = MossSoundEffectPipeline.from_pretrained(args.model, torch_dtype=torch.bfloat16, device="cuda")
# Upstream loads the DiT from F32 safetensors and never casts it (pipe.to only moves devices). It computes under
# bf16 autocast anyway, so storing it in bf16 halves its VRAM (5.7 -> 2.8 GB) and keeps us inside our lease
# instead of spilling into system RAM (which made each step ~40 s on the 5070 Ti).
dit = getattr(getattr(pipe, "engine", None), "dit", None)
import os  # noqa: E402

if dit is not None and os.environ.get("MOSS_DIT_DTYPE", "bf16") == "bf16":
    # Parameters only: the DiT's rotary-position buffers are complex and must not be cast.
    for p in dit.parameters():
        if p.is_floating_point():
            p.data = p.data.to(torch.bfloat16)
torch.cuda.empty_cache()
SAMPLE_RATE = int(getattr(pipe, "sample_rate", 0) or 48000)
MAX_SECONDS = int(getattr(pipe, "max_inference_seconds", 30))
print(f"loaded: {torch.cuda.memory_allocated() / 2**30:.1f} GB allocated", flush=True)
lock = threading.Lock()                 # one generation at a time


def write_wav(path: str, audio) -> float:
    x = audio.detach().float().cpu().numpy()
    if x.ndim == 3:
        x = x[0]                         # (B, C, T) -> (C, T)
    print(f"raw output: peak {np.abs(x).max():.3f}, rms {np.sqrt((x ** 2).mean()):.3f}", flush=True)
    x = np.clip(x.T, -1, 1)              # (T, C)
    with wave.open(path, "wb") as w:
        w.setnchannels(x.shape[1])
        w.setsampwidth(2)
        w.setframerate(SAMPLE_RATE)
        w.writeframes((x * 32767).astype("<i2").tobytes())
    return x.shape[0] / SAMPLE_RATE


class Handler(BaseHTTPRequestHandler):
    def _send(self, code: int, body: dict) -> None:
        data = json.dumps(body).encode()
        self.send_response(code)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(data)))
        self.end_headers()
        self.wfile.write(data)

    def do_GET(self):
        if self.path == "/health":
            self._send(200, {"ok": True, "model": args.model, "sample_rate": SAMPLE_RATE})
        else:
            self._send(404, {"error": "not found"})

    def do_POST(self):
        if self.path != "/generate":
            return self._send(404, {"error": "not found"})
        try:
            req = json.loads(self.rfile.read(int(self.headers.get("Content-Length", 0))))
            seconds = float(req.get("seconds", 2.0))
            # The pipeline denoises a fixed canvas and crops to `seconds`. Keep the trained 30 s canvas: measured
            # 2026-11-03, a 5 s canvas gave saturated noise and a 10 s one a late, undecaying sound, while 30 s gave
            # a clean attack and decay (16 s per effect, 9.6 GB peak). `canvas_seconds` stays for experiments.
            canvas = int(req.get("canvas_seconds") or MAX_SECONDS)
            with lock:
                torch.cuda.reset_peak_memory_stats()
                t0 = time.monotonic()
                # The pipeline seeds its own noise from `seed` (torch.manual_seed has no effect on it).
                audio = pipe(prompt=req["prompt"], seconds=seconds, max_inference_seconds=canvas,
                             seed=int(req.get("seed", 0)),
                             num_inference_steps=int(req.get("steps", 50)), cfg_scale=float(req.get("cfg", 4.0)))
                secs = write_wav(req["out"], audio)
                took = time.monotonic() - t0
            peak = torch.cuda.max_memory_allocated() / 2**30
            print(f"generated {secs:.2f}s (canvas {canvas}s) in {took:.1f}s, peak {peak:.1f} GB", flush=True)
            self._send(200, {"path": req["out"], "seconds": secs, "sample_rate": SAMPLE_RATE,
                             "took_s": round(took, 1), "peak_gb": round(peak, 2), "canvas_seconds": canvas})
        except Exception as e:           # report, keep serving
            self._send(500, {"error": f"{type(e).__name__}: {e}"})

    def log_message(self, fmt, *a):
        print("moss:", fmt % a, flush=True)


print(f"MOSS-SoundEffect ready on 127.0.0.1:{args.port} ({SAMPLE_RATE} Hz)", flush=True)
ThreadingHTTPServer(("127.0.0.1", args.port), Handler).serve_forever()
