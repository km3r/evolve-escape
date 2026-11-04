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
SAMPLE_RATE = int(getattr(pipe, "sample_rate", 0) or 48000)
lock = threading.Lock()                 # one generation at a time


def write_wav(path: str, audio) -> float:
    x = audio.detach().float().cpu().numpy()
    if x.ndim == 3:
        x = x[0]                         # (B, C, T) -> (C, T)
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
            with lock:
                torch.manual_seed(int(req.get("seed", 0)))
                audio = pipe(prompt=req["prompt"], seconds=float(req.get("seconds", 2.0)),
                             num_inference_steps=int(req.get("steps", 50)), cfg_scale=float(req.get("cfg", 4.0)))
                secs = write_wav(req["out"], audio)
            self._send(200, {"path": req["out"], "seconds": secs, "sample_rate": SAMPLE_RATE})
        except Exception as e:           # report, keep serving
            self._send(500, {"error": f"{type(e).__name__}: {e}"})

    def log_message(self, fmt, *a):
        print("moss:", fmt % a, flush=True)


print(f"MOSS-SoundEffect ready on 127.0.0.1:{args.port} ({SAMPLE_RATE} Hz)", flush=True)
ThreadingHTTPServer(("127.0.0.1", args.port), Handler).serve_forever()
