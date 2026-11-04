"""Download one setup stage's models (data/downloads.json). Run with a venv that has huggingface_hub.

python fetch_models.py <stage> <models_dir> [--plan]

CPU and network only: no GPU lease needed. Gated repos (FLUX 3) need `hf auth login` and the license
accepted on the model page first; that is the user's step.
"""

import argparse
import json
import shutil
import sys
from pathlib import Path

ap = argparse.ArgumentParser()
ap.add_argument("stage")
ap.add_argument("models_dir", type=Path)
ap.add_argument("--plan", action="store_true")
args = ap.parse_args()

manifest = json.loads((Path(__file__).resolve().parents[1] / "data" / "downloads.json").read_text())
items = manifest[args.stage]
print(f"{args.stage}: {len(items)} download(s), about {sum(i['gb'] for i in items):.1f} GB")
for it in items:
    print(f"  {it['repo']} {it['include']} -> {it['dest']} ({it['gb']} GB, {it['license']})")
if args.plan:
    sys.exit(0)

from huggingface_hub import snapshot_download  # noqa: E402

for it in items:
    if it["dest"] == "hf-cache":
        snapshot_download(it["repo"], allow_patterns=it["include"], ignore_patterns=it.get("exclude"))
        continue
    dest = args.models_dir / it["dest"]
    if not it["flatten"]:
        snapshot_download(it["repo"], allow_patterns=it["include"], ignore_patterns=it.get("exclude"), local_dir=dest)
        continue
    names = [pat.lstrip("*") for pat in it["include"]]
    if all("*" not in n and (dest / n).exists() for n in names):
        print(f"  already have {names} in {dest}")
        continue
    staging = args.models_dir / ".assetgen-staging" / it["repo"].replace("/", "_")
    snapshot_download(it["repo"], allow_patterns=it["include"], ignore_patterns=it.get("exclude"), local_dir=staging)
    dest.mkdir(parents=True, exist_ok=True)
    found = [p for p in staging.rglob("*") if p.is_file() and ".cache" not in p.parts]
    if not found:
        sys.exit(f"nothing in {it['repo']} matched {it['include']}")
    for p in found:
        target = dest / p.name
        if not target.exists():
            shutil.move(str(p), target)
        print(f"  -> {target}")
    shutil.rmtree(staging, ignore_errors=True)
print("done")
