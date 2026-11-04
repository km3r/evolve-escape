import subprocess
import sys
import time

from assetgen.governor import InstanceLock

HOLD = """
import sys, time
sys.path.insert(0, sys.argv[2])
from assetgen.governor import InstanceLock
from pathlib import Path
l = InstanceLock(Path(sys.argv[1])); l.acquire(); print("held", flush=True); time.sleep(2); l.release()
"""


def test_second_process_waits_for_the_first(tmp_path):
    import assetgen
    src = str(__import__("pathlib").Path(assetgen.__file__).parents[1])
    lock_path = tmp_path / "assetgen.lock"
    p = subprocess.Popen([sys.executable, "-c", HOLD, str(lock_path), src], stdout=subprocess.PIPE, text=True)
    assert p.stdout.readline().strip() == "held"
    t0 = time.monotonic()
    mine = InstanceLock(lock_path)
    mine.acquire()
    waited = time.monotonic() - t0
    mine.release()
    p.wait(10)
    assert waited > 1.0, f"got the lock after {waited:.2f} s while another process held it"
