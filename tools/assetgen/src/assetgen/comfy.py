"""Minimal ComfyUI HTTP client (stdlib only)."""

from __future__ import annotations

import json
import time
import urllib.error
import urllib.request
import uuid
from typing import Callable


class ComfyError(RuntimeError):
    pass


class Interrupted(ComfyError):
    """The prompt was interrupted (we asked ComfyUI to stop because the GPU broker wants the GPU back)."""


class Comfy:
    def __init__(self, base_url: str):
        self.base = base_url.rstrip("/")
        self.client_id = uuid.uuid4().hex

    def _call(self, method: str, path: str, body: dict | None = None, timeout: float = 30) -> dict:
        data = json.dumps(body).encode() if body is not None else None
        req = urllib.request.Request(self.base + path, data=data, method=method,
                                     headers={"Content-Type": "application/json"})
        try:
            with urllib.request.urlopen(req, timeout=timeout) as r:
                raw = r.read()
                return json.loads(raw) if raw else {}
        except urllib.error.HTTPError as e:
            detail = e.read().decode(errors="replace")
            raise ComfyError(f"ComfyUI {method} {path} -> {e.code}: {detail[:2000]}") from None

    def healthy(self) -> bool:
        try:
            self._call("GET", "/system_stats", timeout=3)
            return True
        except (OSError, ComfyError):
            return False

    def object_info(self) -> dict:
        return self._call("GET", "/object_info", timeout=60)

    def queue(self, graph: dict) -> str:
        res = self._call("POST", "/prompt", {"prompt": graph, "client_id": self.client_id})
        if res.get("node_errors"):
            raise ComfyError(f"ComfyUI rejected the workflow: {json.dumps(res['node_errors'])[:2000]}")
        return res["prompt_id"]

    def interrupt(self) -> None:
        try:
            self._call("POST", "/interrupt", {}, timeout=5)
        except (OSError, ComfyError):
            pass

    def wait(self, prompt_id: str, *, poll_s: float = 1.0, timeout_s: float = 3600,
             interrupted: Callable[[], bool] = lambda: False) -> dict:
        """Block until the prompt finishes; return its history entry."""
        deadline = time.monotonic() + timeout_s
        slow_since = None
        while time.monotonic() < deadline:
            try:
                hist = self._call("GET", f"/history/{prompt_id}", timeout=10)
                slow_since = None
            except OSError:
                if interrupted():          # server killed after an interrupt: that's the preemption
                    raise Interrupted("ComfyUI stopped while the GPU was being handed back") from None
                # ComfyUI can stall its HTTP replies while a node holds the GIL (Pixal3D's texture bake): one slow
                # poll used to fail the whole job (M6 B1a, Sightline). Keep polling; give up after 5 min of no reply.
                slow_since = slow_since or time.monotonic()
                if time.monotonic() - slow_since > 300:
                    raise
                time.sleep(poll_s)
                continue
            entry = hist.get(prompt_id)
            if entry:
                status = entry.get("status", {})
                msgs = [m[0] for m in status.get("messages", [])]
                if "execution_interrupted" in msgs or interrupted():
                    raise Interrupted("ComfyUI prompt interrupted")
                if status.get("status_str") == "error":
                    err = next((m[1] for m in status.get("messages", []) if m[0] == "execution_error"), status)
                    raise ComfyError(f"ComfyUI prompt failed: {json.dumps(err)[:2000]}")
                if status.get("completed", True):
                    return entry
            time.sleep(poll_s)
        raise TimeoutError(f"ComfyUI prompt {prompt_id} not done after {timeout_s:.0f} s")
