"""All GPU work goes through here, under one gpushare lease ("tenant") for this process.

GPU backends are model servers we start only while we hold the GPU (gpushare `ManagedProcess`): ComfyUI
(images, textures, Pixal3D meshes) and the MOSS sound-effect server. One unit of work (an image, a mesh, a
sound) is one `Gate.step()`, declared at the VRAM its kind needs (config: governor.vram_mb).

When the broker asks for the GPU back during a unit of work, we interrupt it (ComfyUI /interrupt; the MOSS
server is stopped), give the GPU back, and redo that unit once the GPU is ours again. If a backend ignores the
interrupt, it is killed after `kill_after_s`, so we never sit on the GPU past the broker's grace period.

Rules from gpushare's README that this follows: one tenant name per process; holding=True before allocating
(the Gate does it on step entry); servers' pids are reported (ManagedProcess does it); if the broker is
unreachable we keep what we hold and start nothing new (fail static, from the client).
"""

from __future__ import annotations

import logging
import threading
import time
from dataclasses import dataclass
from typing import Callable, TypeVar

try:
    from gpushare_client import Gate, Grant, Lease, ManagedProcess
except ImportError:      # not published: everything that doesn't use the GPU works without it (README.md)
    Gate = Grant = Lease = ManagedProcess = None

log = logging.getLogger("assetgen.gpu")
T = TypeVar("T")


def require_client() -> None:
    if Lease is None:
        raise SystemExit("GPU jobs need gpushare-client, which isn't installed: see tools/assetgen/README.md")


class Preempted(Exception):
    """Raised inside a unit of work when the broker took the GPU back; the unit is retried."""


@dataclass
class Backend:
    name: str
    proc: ManagedProcess
    interrupt: Callable[[], None]       # ask the backend to stop the current job (best effort)


class GpuRuntime:
    def __init__(self, cfg, *, tier: str | None = None, url: str | None = None, token: str | None = None,
                 poll_s: float = 10.0, kill_after_s: float = 20.0, wait_report_s: float = 30.0):
        require_client()
        g = cfg["governor"]
        self.vram = dict(g["vram_mb"])
        self.tier = tier or g["default_tier"]
        self.lease = Lease(g["tenant"], vram_mb=max(self.vram.values()), label=g["label"], url=url, token=token,
                           poll_s=poll_s).start()
        self.gate = Gate(self.lease, default_tier=self.tier, linger_s=g.get("linger_s", 60))
        self.backends: dict[str, Backend] = {}
        self.kill_after_s, self.wait_report_s = kill_after_s, wait_report_s
        self._busy: Backend | None = None
        self._preempted = threading.Event()
        self._lock = threading.Lock()
        self.lease.add_listener(self._on_grant)

    # --- backends ---------------------------------------------------------------------------

    def add_backend(self, name: str, cmd: list[str], *, health_url: str, interrupt: Callable[[], None] | None = None,
                    **kw) -> Backend:
        proc = self.gate.process(name, cmd, health_url=health_url, **kw)
        b = Backend(name, proc, interrupt or (lambda: proc.unload()))
        self.backends[name] = b
        return b

    # --- preemption -------------------------------------------------------------------------

    def _on_grant(self, g: Grant) -> None:
        if g.hold or not g.connected:
            return
        with self._lock:
            b = self._busy
            if b is None or self._preempted.is_set():
                return
            self._preempted.set()
        log.warning("GPU broker wants the GPU back (%s); interrupting %s", g.reason, b.name)
        try:
            b.interrupt()
        except Exception:
            log.exception("interrupting %s failed", b.name)
        threading.Thread(target=self._kill_if_stuck, args=(b,), daemon=True).start()

    def _kill_if_stuck(self, b: Backend) -> None:
        deadline = time.monotonic() + self.kill_after_s
        while time.monotonic() < deadline:
            if self._busy is not b:
                return
            time.sleep(0.5)
        if self._busy is b:
            log.warning("%s did not stop within %.0f s; stopping it to free the GPU", b.name, self.kill_after_s)
            b.proc.unload()

    @property
    def preempted(self) -> bool:
        return self._preempted.is_set()

    # --- running work -----------------------------------------------------------------------

    def run(self, kind: str, backend: str, fn: Callable[[], T], *, tier: str | None = None) -> T:
        """Run one unit of GPU work on `backend`, declared as `kind` (image / mesh / audio). Blocks until the
        broker grants the GPU; retries the unit if the GPU is taken back while it runs."""
        b = self.backends[backend]
        tier = tier or self.tier
        with self.gate.session(tier, vram_mb=self.vram[kind]):
            attempt = 0
            while True:
                attempt += 1
                waited = time.monotonic()
                while True:
                    try:
                        step = self.gate.step(timeout=self.wait_report_s)
                        step.__enter__()
                        break
                    except TimeoutError:
                        log.info("waiting for the GPU (%.0f s so far): %s", time.monotonic() - waited,
                                 self.lease.grant.reason or "queued")
                try:
                    with self._lock:
                        self._preempted.clear()
                        self._busy = b
                    for other in self.backends.values():   # one backend at a time keeps us inside our declaration
                        if other is not b and other.proc.loaded:
                            log.info("stopping %s to make room for %s", other.name, b.name)
                            other.proc.unload()
                    b.proc.get()
                    try:
                        return fn()
                    except Exception as e:
                        if self._preempted.is_set():
                            raise Preempted(str(e)) from e
                        raise
                except Preempted as e:
                    log.warning("%s work was preempted (%s); it will be redone when the GPU is back (attempt %d)",
                                b.name, e, attempt)
                finally:
                    with self._lock:
                        self._busy = None
                    step.__exit__(None, None, None)

    def close(self) -> None:
        """Stop our servers and leave the broker. Call at exit so nothing outlives the lease."""
        try:
            self.gate.release_all()
        finally:
            self.lease.close()


class InstanceLock:
    """gpushare allows one process per tenant name (two would overwrite each other's lease). A second assetgen
    GPU run therefore waits here until the first has finished."""

    def __init__(self, path):
        self.path = path
        self._f = None

    def acquire(self, report_s: float = 30.0) -> None:
        import os
        self.path.parent.mkdir(parents=True, exist_ok=True)
        self._f = open(self.path, "a+")
        waited = time.monotonic()
        last = 0.0
        while True:
            try:
                if os.name == "nt":
                    import msvcrt
                    self._f.seek(0)
                    msvcrt.locking(self._f.fileno(), msvcrt.LK_NBLCK, 1)
                else:
                    import fcntl
                    fcntl.flock(self._f.fileno(), fcntl.LOCK_EX | fcntl.LOCK_NB)
                return
            except OSError:
                if time.monotonic() - last >= report_s:
                    log.info("another assetgen run holds the GPU lease (%s); waiting (%.0f s so far)",
                             self.path, time.monotonic() - waited)
                    last = time.monotonic()
                time.sleep(1.0)

    def release(self) -> None:
        if self._f is not None:
            try:
                import os
                if os.name == "nt":
                    import msvcrt
                    self._f.seek(0)
                    msvcrt.locking(self._f.fileno(), msvcrt.LK_UNLCK, 1)
            except OSError:
                pass
            self._f.close()
            self._f = None


def build(cfg, *, tier: str | None = None, url: str | None = None, token: str | None = None) -> GpuRuntime:
    """The runtime with this project's two backends registered (nothing starts until work needs it).
    Holds the single-instance lock until `close()`."""
    from pathlib import Path

    from .comfy import Comfy

    require_client()
    lock = InstanceLock(Path(cfg.raw["runtime"]) / "assetgen.lock")
    lock.acquire()
    rt = GpuRuntime(cfg, tier=tier, url=url, token=token)
    close = rt.close

    def close_and_unlock() -> None:
        try:
            close()
        finally:
            lock.release()
    rt.close = close_and_unlock
    c = cfg["comfyui"]
    comfy_dir = cfg.path("comfyui", "dir")
    for d in ("input_dir", "output_dir", "log"):
        p = cfg.path("comfyui", d)
        (p.parent if d == "log" else p).mkdir(parents=True, exist_ok=True)
    comfy_url = f"http://127.0.0.1:{c['port']}"
    rt.add_backend(
        "comfyui",
        [str(cfg.path("comfyui", "python")), "main.py", "--listen", "127.0.0.1", "--port", str(c["port"]),
         "--input-directory", str(cfg.path("comfyui", "input_dir")),
         "--output-directory", str(cfg.path("comfyui", "output_dir")), *c.get("extra_args", [])],
        health_url=comfy_url + "/system_stats", interrupt=Comfy(comfy_url).interrupt, cwd=str(comfy_dir),
        log_path=str(cfg.path("comfyui", "log")), ready_timeout_s=c.get("ready_timeout_s", 600))

    m = cfg["moss"]
    from .config import TOOL_DIR
    cfg.path("moss", "log").parent.mkdir(parents=True, exist_ok=True)
    rt.add_backend(
        "moss",
        [str(cfg.path("moss", "python")), str(TOOL_DIR / "servers" / "moss_server.py"),
         "--port", str(m["port"]), "--model", m["model"]],
        health_url=f"http://127.0.0.1:{m['port']}/health",
        env={"TORCHDYNAMO_DISABLE": "1", "PYTHONUNBUFFERED": "1"},
        log_path=str(cfg.path("moss", "log")), ready_timeout_s=m.get("ready_timeout_s", 900))
    return rt
