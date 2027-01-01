"""Win rates from ladder.sh output folders, side by side.
   python table.py <before dir> <after dir> [--seeds N]   (N: only the first N seeds of each cell, so both use the same)"""
import glob, json, math, os, sys
args = [a for a in sys.argv[1:] if not a.startswith("--")]
n = int(sys.argv[sys.argv.index("--seeds") + 1]) if "--seeds" in sys.argv else 10**9
if "--seeds" in sys.argv: args.remove(str(n))
def load(d):
    out = {}
    for f in sorted(glob.glob(os.path.join(d, "*.jsonl"))):
        runs = sorted((json.loads(l) for l in open(f, encoding="utf-8") if l.startswith("{")), key=lambda r: r["seed"])[:n]
        if not runs: continue
        won = sum(r["outcome"] == "success" for r in runs); k = len(runs); p = won / k
        out[os.path.basename(f)[:-6]] = (p, math.sqrt(max(p * (1 - p), 0.25 / k) / k), k, sum(r["waves_cleared"] for r in runs) / k,
            sorted(r["currency_left"] for r in runs)[k // 2])
    return out
for d in args:
    print(f"\n{d}\n{'cell':44s} won   +-95%  runs waves money left (median)")
    for c, (p, e, k, w, m) in load(d).items(): print(f"{c:44s} {100*p:3.0f}%  {196*e:4.0f}  {k:4d} {w:5.1f} {m:6d}")
