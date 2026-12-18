"""N1 Issue 8: summarize warden-spike.ps1's JSONL into the bar's rows 0-2 (Markdown on stdout).
Usage: python game/tools/warden-spike-report.py [game/build/warden-spike] [seeds]   (Python 3, stdlib only; any shell)"""
import json, os, statistics, sys
sys.stdout.reconfigure(encoding="utf-8")

d = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(__file__), "..", "build", "warden-spike")
n = int(sys.argv[2]) if len(sys.argv) > 2 else 50

def load(arm, target, p, first, mode):
    with open(os.path.join(d, f"{arm}-{target}-{p}p-s{first}-{mode}.jsonl"), encoding="utf-8") as f:
        return [json.loads(l) for l in f if l.strip()]

def clears(rs): return sum(r["outcome"] == "success" for r in rs)
def med(xs): return statistics.median(xs) if xs else float("nan")
def kill_med(rs): return med([r["game_s"] for r in rs if r["outcome"] == "success"])
def phases(rs):
    out = [[], [], []]
    for r in rs:
        if r["outcome"] != "success" or len(r["boss_phase_s"]) != 2: continue
        a, b = r["boss_phase_s"]
        out[0].append(a); out[1].append(b - a); out[2].append(r["game_s"] - b)
    return [med(x) for x in out]
def pct(a, b): return (b - a) / a * 100.0

ok = True
print(f"### Row 0: A/A noise (legacy seeds 1-{n} vs {n+1}-{2*n}, human-normal, Normal, no god)\n")
print("| Target | P | Clears A | Clears B | Spread | Median clear time A (s) | B (s) | Diff |")
print("|---|---|---|---|---|---|---|---|")
spread = {}
for target, ps in (("wave_warden-unit", (1, 2, 3, 4)), ("run_biome-1", (1, 4))):
    for p in ps:
        a, b = load("legacy", target, p, 1, "human"), load("legacy", target, p, n + 1, "human")
        s = abs(clears(a) - clears(b)); spread[(target, p)] = s
        print(f"| {target} | {p} | {clears(a)} | {clears(b)} | ±{s} | {kill_med(a):.1f} | {kill_med(b):.1f} | {pct(kill_med(a), kill_med(b)):+.1f}% |")
print("\nKill-time noise (legacy, --god, all seeds kill): median wave seconds, seeds A vs B\n")
print("| P | A (s) | B (s) | Diff |")
print("|---|---|---|---|")
for p in (1, 2, 3, 4):
    a, b = load("legacy", "wave_warden-unit", p, 1, "god"), load("legacy", "wave_warden-unit", p, n + 1, "god")
    ma, mb = med([r["game_s"] for r in a]), med([r["game_s"] for r in b])
    print(f"| {p} | {ma:.2f} | {mb:.2f} | {pct(ma, mb):+.1f}% |")
wide = [k for k, s in spread.items() if s > 2]
print(f"\nSpread wider than ±2 of {n}: {', '.join(f'{t} {p}P' for t, p in wide) or 'none'}\n")

print(f"### Row 1: clear rate, legacy vs pattern (seeds 1-{n}, human-normal)\n")
print("| Target | P | Legacy | Pattern | Diff | A/A spread | Same per seed | Pass |")
print("|---|---|---|---|---|---|---|---|")
for target, ps in (("wave_warden-unit", (1, 2, 3, 4)), ("run_biome-1", (1, 4))):
    for p in ps:
        l, q = load("legacy", target, p, 1, "human"), load("pattern", target, p, 1, "human")
        same = sum(x["outcome"] == y["outcome"] and x["game_s"] == y["game_s"] for x, y in zip(l, q))
        diff = clears(q) - clears(l); good = abs(diff) <= spread[(target, p)]
        ok &= good
        print(f"| {target} | {p} | {clears(l)} | {clears(q)} | {diff:+d} | ±{spread[(target, p)]} | {same}/{len(l)} | {'PASS' if good else 'FAIL'} |")

print("\nThe wave alone: phases reached (P2+ / P3) and median survival time, legacy vs pattern (human-normal):\n")
print("| P | Legacy P2+ / P3 | Pattern P2+ / P3 | Legacy median game s | Pattern median game s |")
print("|---|---|---|---|---|")
for p in (1, 2, 3, 4):
    l, q = load("legacy", "wave_warden-unit", p, 1, "human"), load("pattern", "wave_warden-unit", p, 1, "human")
    reach = lambda rs: f"{sum(len(r['boss_phase_s']) >= 1 for r in rs)} / {sum(len(r['boss_phase_s']) >= 2 for r in rs)}"
    print(f"| {p} | {reach(l)} | {reach(q)} | {med([r['game_s'] for r in l]):.1f} | {med([r['game_s'] for r in q]):.1f} |")

print(f"\n### Row 2: kill time with --god (seeds 1-{n}, median over all seeds)\n")
print("| P | Legacy (s) | Pattern (s) | Diff | Pass (±5%) | Phase 1 L/P (s) | Phase 2 L/P (s) | Phase 3 L/P (s) | Phases within ±10% |")
print("|---|---|---|---|---|---|---|---|---|")
for p in (1, 2, 3, 4):
    l, q = load("legacy", "wave_warden-unit", p, 1, "god"), load("pattern", "wave_warden-unit", p, 1, "god")
    assert clears(l) == len(l) and clears(q) == len(q), "god runs must all kill"
    lm, qm = med([r["game_s"] for r in l]), med([r["game_s"] for r in q])
    good = abs(pct(lm, qm)) <= 5.0; ok &= good
    lp, qp = phases(l), phases(q)
    ph_ok = all(abs(pct(a, b)) <= 10.0 for a, b in zip(lp, qp))
    cells = " | ".join(f"{a:.1f} / {b:.1f}" for a, b in zip(lp, qp))
    print(f"| {p} | {lm:.2f} | {qm:.2f} | {pct(lm, qm):+.2f}% | {'PASS' if good else 'FAIL'} | {cells} | {'yes' if ph_ok else 'no'} |")
print(f"\nRows 1-2: {'PASS' if ok else 'FAIL'}")
