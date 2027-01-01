"""Damage players took per minute of waves, by source, from `evolve-runner run --telemetry <dir>` folders.
   python taken.py <dir> [<dir to compare with>] [--top N]"""
import glob, json, os, sys
def load(d):
    by, mins, runs, won = {}, 0.0, 0, 0
    for f in sorted(glob.glob(os.path.join(d, "**", "*.telemetry.json"), recursive=True)):
        t = json.load(open(f, encoding="utf-8")); t = t.get("telemetry", t)
        runs += 1
        secs = sum(w.get("seconds", 0) for w in t["waves"])
        for p in t["playerStats"]:
            mins += secs / 60
            for k, v in p["takenBy"].items(): by[k] = by.get(k, 0) + v
    return {k: v / max(mins, 1e-9) for k, v in by.items()}, runs, mins
args = [a for a in sys.argv[1:] if not a.startswith("--")]
top = int(sys.argv[sys.argv.index("--top") + 1]) if "--top" in sys.argv else 40
if "--top" in sys.argv: args.remove(str(top))
a, ra, ma = load(args[0]); b, rb, mb = load(args[1]) if len(args) > 1 else ({}, 0, 0)
print(f"{args[0]}: {ra} runs, {ma:.0f} player-minutes, {sum(a.values()):.1f} damage/min" + (f" | {args[1]}: {rb} runs, {mb:.0f} min, {sum(b.values()):.1f}/min" if b else ""))
for k in sorted(set(a) | set(b), key=lambda k: -max(a.get(k, 0), b.get(k, 0)))[:top]:
    print(f"{a.get(k,0):7.2f}" + (f" {b.get(k,0):7.2f} {100*(b.get(k,0)/a[k]-1) if a.get(k) else 0:+5.0f}%" if b else "") + f"  {k}")
