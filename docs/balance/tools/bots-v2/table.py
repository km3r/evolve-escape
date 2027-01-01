"""Win rates from sweep output folders (ladder.sh, evolve-runner sweep).
   python table.py <dir> [<dir>...] [--seeds N] [--matrix]
   --seeds N   only the first N seeds of each cell, so two folders compare the same runs
   --matrix    one row per step and team size, a column per player level (ladder.sh cells)
Margins are 95% (Wilson), shown as the lowest and highest win rate that fits. Cells that stopped early lean away from
their target: read them as "above" or "below", not as a number."""
import glob, json, math, os, sys
args = sys.argv[1:]
matrix = "--matrix" in args
if matrix: args.remove("--matrix")
n = 10**9
if "--seeds" in args:
    i = args.index("--seeds"); n = int(args[i + 1]); del args[i:i + 2]

def margin(won, k, z=1.96):
    p = won / k; d = 1 + z * z / k; mid = (p + z * z / (2 * k)) / d
    half = z * math.sqrt(p * (1 - p) / k + z * z / (4 * k * k)) / d
    return max(0, mid - half), min(1, mid + half)

def load(d):
    log = os.path.join(d, "cells.log")
    stopped = {l.split(":")[0] for l in open(log, encoding="utf-8") if "stopped:" in l} if os.path.exists(log) else set()
    out = {}
    for f in sorted(glob.glob(os.path.join(d, "*.jsonl"))):
        runs = sorted((json.loads(l) for l in open(f, encoding="utf-8") if l.startswith("{")), key=lambda r: r["seed"])[:n]
        if not runs: continue
        k = len(runs); won = sum(r["outcome"] == "success" for r in runs); name = os.path.basename(f)[:-6]
        out[name] = (won, k, sum(r["waves_cleared"] for r in runs) / k, sorted(r["currency_left"] for r in runs)[k // 2], name in stopped)
    return out

for d in args:
    cells = load(d)
    print(f"\n{d}")
    if not matrix:
        print(f"{'cell':44s} won   95% margin   runs waves money left (median)")
        for c, (w, k, waves, money, stop) in cells.items():
            lo, hi = margin(w, k)
            print(f"{c:44s} {100*w/k:3.0f}%  {100*lo:3.0f} to {100*hi:3.0f}  {k:4d} {waves:5.1f} {money:6d}{'  stopped early' if stop else ''}")
        continue
    levels = ["novice", "human-normal", "skilled", "mixed"]
    print("| Step | Players | New | Average | Good | New + good |\n|---|---|---|---|---|---|")
    for s in ["easy", "normal", "hard", "a1", "a2", "a3", "a4", "a5"]:
        for p in "1234":
            row = []
            for who in levels:
                c = next((v for k, v in cells.items() if k.startswith(f"{s}-{p}p-{who}-") and "fusion" not in k), None)
                lo, hi = margin(c[0], c[1]) if c else (0, 0)
                row.append(f"{100*c[0]/c[1]:.0f} ({100*lo:.0f}-{100*hi:.0f}){'*' if c[4] else ''}" if c else "-")
            if any(x != "-" for x in row): print(f"| {s} | {p} | {' | '.join(row)} |")
