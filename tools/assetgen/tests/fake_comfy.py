"""A stand-in ComfyUI for tests: /system_stats, /prompt, /history, /interrupt. Each prompt "runs" for --delay
seconds (interruptible), then writes a PNG under the SaveImage prefix like the real server."""

import argparse
import json
import threading
import time
import uuid
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path

ap = argparse.ArgumentParser()
ap.add_argument("--port", type=int, required=True)
ap.add_argument("--out", type=Path, required=True)
ap.add_argument("--delay", type=float, default=1.0)
args = ap.parse_args()

history: dict[str, dict] = {}
interrupt = threading.Event()
PNG = bytes.fromhex("89504e470d0a1a0a0000000d4948445200000001000000010806000000"
                    "1f15c4890000000d49444154789c6360000002000154a24f5d0000000049454e44ae426082")


def execute(pid: str, graph: dict) -> None:
    interrupt.clear()
    end = time.monotonic() + args.delay
    while time.monotonic() < end:
        if interrupt.is_set():
            history[pid] = {"status": {"status_str": "error", "completed": False,
                                       "messages": [["execution_interrupted", {}]]}, "outputs": {}}
            return
        time.sleep(0.05)
    prefix = next(n["inputs"]["filename_prefix"] for n in graph.values() if n["class_type"] == "SaveImage")
    target = args.out / f"{prefix}_00001_.png"
    target.parent.mkdir(parents=True, exist_ok=True)
    target.write_bytes(PNG)
    history[pid] = {"status": {"status_str": "success", "completed": True, "messages": []}, "outputs": {}}


class H(BaseHTTPRequestHandler):
    def _send(self, code, body):
        data = json.dumps(body).encode()
        self.send_response(code)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(data)))
        self.end_headers()
        self.wfile.write(data)

    def do_GET(self):
        if self.path == "/system_stats":
            return self._send(200, {"system": {}})
        if self.path.startswith("/history/"):
            pid = self.path.rsplit("/", 1)[1]
            return self._send(200, {pid: history[pid]} if pid in history else {})
        self._send(404, {})

    def do_POST(self):
        body = json.loads(self.rfile.read(int(self.headers.get("Content-Length", 0))) or b"{}")
        if self.path == "/prompt":
            pid = uuid.uuid4().hex
            threading.Thread(target=execute, args=(pid, body["prompt"]), daemon=True).start()
            return self._send(200, {"prompt_id": pid, "node_errors": {}})
        if self.path == "/interrupt":
            interrupt.set()
            return self._send(200, {})
        self._send(404, {})

    def log_message(self, *a):
        pass


ThreadingHTTPServer(("127.0.0.1", args.port), H).serve_forever()
