"""assetgen under a real gpushare broker (private instance, fake GPU telemetry) with a fake ComfyUI.

Never touches the broker on 127.0.0.1:8095, so tests can't make another project drop its model."""

import asyncio
import socket
import sys
import threading
import time
from pathlib import Path

import pytest

uvicorn = pytest.importorskip("uvicorn")
service = pytest.importorskip("gpushare.service")

from gpushare_client import Lease  # noqa: E402

from assetgen.comfy import Comfy  # noqa: E402
from assetgen.governor import GpuRuntime  # noqa: E402

TOKEN = "test-token"
FAKE = Path(__file__).with_name("fake_comfy.py")


class FakeGpu:
    def sample(self, tenant_pids):
        return {"vram_used_mb": 2000, "vram_total_mb": 16303, "top_consumer": None,
                "tenant_mb": {n: (0, 0) for n in tenant_pids}}


def free_port():
    with socket.socket() as s:
        s.bind(("127.0.0.1", 0))
        return s.getsockname()[1]


@pytest.fixture
def broker(tmp_path):
    cfg = {"scheduling": {"capacity_mb": 14000, "quantum_s": 600, "release_grace_s": 30, "lease_ttl_s": 20},
           "desktop": {"tick_s": 0.2, "max_others_at_load_mb": 6000}}
    port = free_port()
    b = service.Broker(cfg, gpu=FakeGpu(), presence=lambda: (0.0, 5), state_file=tmp_path / "state.json")
    server = uvicorn.Server(uvicorn.Config(b.app(TOKEN), host="127.0.0.1", port=port, log_level="warning",
                                           lifespan="off"))
    loop = asyncio.new_event_loop()

    async def main():
        task = asyncio.ensure_future(b.run_loop())
        await server.serve()
        task.cancel()

    th = threading.Thread(target=lambda: loop.run_until_complete(main()), daemon=True)
    th.start()
    deadline = time.monotonic() + 10
    while not server.started and time.monotonic() < deadline:
        time.sleep(0.05)
    b.url = f"http://127.0.0.1:{port}"
    yield b
    server.should_exit = True
    th.join(5)


GOV = {"governor": {"tenant": "assetgen-test", "label": "assetgen test", "default_tier": "batch", "linger_s": 0,
                    "vram_mb": {"image": 11000, "mesh": 14000, "audio": 9000}}}


def runtime(broker, tmp_path, delay):
    rt = GpuRuntime(GOV, url=broker.url, token=TOKEN, poll_s=2, kill_after_s=5, wait_report_s=2)
    port = free_port()
    url = f"http://127.0.0.1:{port}"
    rt.add_backend("comfyui", [sys.executable, str(FAKE), "--port", str(port), "--out", str(tmp_path / "out"),
                               "--delay", str(delay)],
                   health_url=url + "/system_stats", interrupt=Comfy(url).interrupt, ready_timeout_s=30)
    return rt, Comfy(url)


def unit(rt, comfy, tmp_path, runs):
    def go():
        runs.append(time.monotonic())
        graph = {"s": {"class_type": "SaveImage", "inputs": {"filename_prefix": "assetgen/t/img"}}}
        comfy.wait(comfy.queue(graph), poll_s=0.1, interrupted=lambda: rt.preempted)
        return sorted((tmp_path / "out" / "assetgen" / "t").glob("img*.png"))
    return go


def test_job_runs_under_a_lease_and_server_stops_after(broker, tmp_path):
    rt, comfy = runtime(broker, tmp_path, delay=0.5)
    try:
        files = rt.run("image", "comfyui", unit(rt, comfy, tmp_path, []))
        assert files and files[0].exists()
        assert rt.lease.grant.hold
        assert rt.backends["comfyui"].proc.pid      # reported to the broker as ours
        assert rt.backends["comfyui"].proc.pid in rt.lease._pids
    finally:
        rt.close()
    assert not rt.backends["comfyui"].proc.loaded   # nothing outlives the lease
    assert not comfy.healthy()


def test_higher_tier_preempts_then_job_resumes(broker, tmp_path):
    rt, comfy = runtime(broker, tmp_path, delay=4.0)
    runs: list[float] = []
    rival_held = {}
    result = {}

    def job():
        result["files"] = rt.run("image", "comfyui", unit(rt, comfy, tmp_path, runs))

    t = threading.Thread(target=job)
    t.start()
    deadline = time.monotonic() + 30
    while not runs and time.monotonic() < deadline:      # first attempt is running on the GPU
        time.sleep(0.05)
    assert runs, "job never started"

    rival = Lease("rival", vram_mb=14000, url=broker.url, token=TOKEN, poll_s=2).start()
    rival.want("interactive")
    assert rival.wait_hold(20), "rival never got the GPU: assetgen did not give it back"
    rival.set_holding(True)
    rival_held["server_up_while_rival_held"] = comfy.healthy()
    rival_held["assetgen_holding"] = rt.lease.holding
    time.sleep(1.0)
    rival.want(None)
    rival.set_holding(False)

    t.join(40)
    rt.close()
    rival.close()
    assert not t.is_alive()
    assert result["files"], "job did not finish after the GPU came back"
    assert len(runs) == 2, f"expected the unit to be redone once, ran {len(runs)} times"
    assert rival_held == {"server_up_while_rival_held": False, "assetgen_holding": False}
