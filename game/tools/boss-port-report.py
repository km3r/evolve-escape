"""N1 Issue 9: summarize boss-port.ps1's JSONL into a boss port bar's rows 0-2 (Markdown on stdout); warden-spike-report.py
generalized to any boss wave and phase count.
Usage: python game/tools/boss-port-report.py <dir> <seeds> <wave id> <phases>   (Python 3, stdlib only; any shell)
  e.g. python game/tools/boss-port-report.py game/build/lockdown-ai-port 50 wave/lockdown-ai 4"""
import json, os, statistics, sys
sys.stdout.reconfigure(encoding="utf-8")

d = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(__file__), "..", "build", "lockdown-ai-port")
n = int(sys.argv[2]) if len(sys.argv) > 2 else 50
WAVE = (sys.argv[3] if len(sys.argv) > 3 else "wave/lockdown-ai").replace("/", "_")
NPH = int(sys.argv[4]) if len(sys.argv) > 4 else 4

def load(arm, target, p, first, mode):
    with open(os.path.join(d, f"{arm}-{target}-{p}p-s{first}-{mode}.jsonl"), encoding="utf-8") as f:
        return [json.loads(l) for l in f if l.strip()]

def clears(rs): return sum(r["outcome"] == "success" for r in rs)
def med(xs): return statistics.median(xs) if xs else float("nan")
def kill_med(rs): return med([r["game_s"] for r in rs if r["outcome"] == "success"])
def phases(rs):
    """Per phase, the median duration over the runs that finished that phase (the last one: the runs that killed the boss)."""
    out = [[] for _ in range(NPH)]
    for r in rs:
        t = [0.0] + r["boss_phase_s"] + ([r["game_s"]] if r["outcome"] == "success" else [])
        for i in range(len(t) - 1): out[i].append(t[i + 1] - t[i])
    return [med(x) for x in out]
def pct(a, b): return (b - a) / a * 100.0

ok = True
print(f"### Row 0: A/A noise (legacy seeds 1-{n} vs {n+1}-{2*n}, human-normal, Normal, no god)\n")
print("| Target | P | Clears A | Clears B | Spread | Median clear time A (s) | B (s) | Diff |")
print("|---|---|---|---|---|---|---|---|")
spread = {}
for target, ps in ((WAVE, (1, 2, 3, 4)), ("run_biome-1", (1, 4))):
    for p in ps:
        a, b = load("legacy", target, p, 1, "human"), load("legacy", target, p, n + 1, "human")
        s = abs(clears(a) - clears(b)); spread[(target, p)] = s
        print(f"| {target} | {p} | {clears(a)} | {clears(b)} | ±{s} | {kill_med(a):.1f} | {kill_med(b):.1f} | {pct(kill_med(a), kill_med(b)):+.1f}% |")
print("\nKill-time noise (legacy, --god, all seeds kill): median wave seconds, seeds A vs B\n")
print("| P | A (s) | B (s) | Diff |")
print("|---|---|---|---|")
for p in (1, 2, 3, 4):
    a, b = load("legacy", WAVE, p, 1, "god"), load("legacy", WAVE, p, n + 1, "god")
    ma, mb = med([r["game_s"] for r in a]), med([r["game_s"] for r in b])
    print(f"| {p} | {ma:.2f} | {mb:.2f} | {pct(ma, mb):+.1f}% |")
wide = [k for k, s in spread.items() if s > 2]
print(f"\nSpread wider than ±2 of {n}: {', '.join(f'{t} {p}P' for t, p in wide) or 'none'}\n")

print(f"### Row 1: clear rate, legacy vs pattern (seeds 1-{n}, human-normal)\n")
print("| Target | P | Legacy | Pattern | Diff | A/A spread | Same per seed | Pass |")
print("|---|---|---|---|---|---|---|---|")
for target, ps in ((WAVE, (1, 2, 3, 4)), ("run_biome-1", (1, 4))):
    for p in ps:
        l, q = load("legacy", target, p, 1, "human"), load("pattern", target, p, 1, "human")
        same = sum(all(x[k] == y[k] for k in ("outcome", "game_s", "kills", "downs", "boss_phase_s")) for x, y in zip(l, q))
        diff = clears(q) - clears(l); good = abs(diff) <= spread[(target, p)]
        ok &= good
        print(f"| {target} | {p} | {clears(l)} | {clears(q)} | {diff:+d} | ±{spread[(target, p)]} | {same}/{len(l)} | {'PASS' if good else 'FAIL'} |")

print("\nThe wave alone: phases reached (P2+ / P3) and median survival time, legacy vs pattern (human-normal):\n")
print("| P | Legacy phases reached (P2+ / ... / last) | Pattern | Legacy median game s | Pattern median game s |")
print("|---|---|---|---|---|")
for p in (1, 2, 3, 4):
    l, q = load("legacy", WAVE, p, 1, "human"), load("pattern", WAVE, p, 1, "human")
    reach = lambda rs: " / ".join(str(sum(len(r['boss_phase_s']) >= k for r in rs)) for k in range(1, NPH))
    print(f"| {p} | {reach(l)} | {reach(q)} | {med([r['game_s'] for r in l]):.1f} | {med([r['game_s'] for r in q]):.1f} |")

print(f"\n### Row 2: kill time with --god (seeds 1-{n}, median over all seeds)\n")
print("| P | Kills L/P | Legacy (s) | Pattern (s) | Diff | Pass (±5%) | " + " | ".join(f"Phase {i + 1} L/P (s)" for i in range(NPH)) + " | Phases within ±10% | Same per seed |")
print("|---|---|---|---|---|---|" + "---|" * NPH + "---|---|")
for p in (1, 2, 3, 4):
    l, q = load("legacy", WAVE, p, 1, "god"), load("pattern", WAVE, p, 1, "god")
    # Every god seed kills the Warden; the Lockdown AI's slowest god runs reach the hard limit (240 s) instead. The median
    # is over all seeds either way (a timeout counts at its time, so the arms stay comparable seed for seed).
    lm, qm = med([r["game_s"] for r in l]), med([r["game_s"] for r in q])
    good = abs(pct(lm, qm)) <= 5.0; ok &= good
    lp, qp = phases(l), phases(q)
    ph_ok = all(abs(pct(a, b)) <= 10.0 for a, b in zip(lp, qp)); ok &= ph_ok
    cells = " | ".join(f"{a:.1f} / {b:.1f}" for a, b in zip(lp, qp))
    # Same per seed: outcome, wave time, kills, downs and every phase time (the final hash differs by design once the boss's
    # state moves into the pattern's).
    same = sum(all(x[k] == y[k] for k in ("outcome", "game_s", "kills", "downs", "boss_phase_s")) for x, y in zip(l, q))
    print(f"| {p} | {clears(l)} / {clears(q)} | {lm:.2f} | {qm:.2f} | {pct(lm, qm):+.2f}% | {'PASS' if good else 'FAIL'} | {cells} | {'yes' if ph_ok else 'no'} | {same}/{len(l)} |")
print(f"\nRows 1-2: {'PASS' if ok else 'FAIL'}")
