"""Variants of combat.json `revive` (copies of the content pack in a scratch dir; the repo is untouched): summary per variant and player count."""
import re, sys, os
d = sys.argv[1]
def load(f):
    rows = []
    for line in open(f, encoding="utf-8"):
        if not re.match(r"\|\s*\d+\s*\|", line): continue
        c = [x.strip() for x in line.strip().strip("|").split("|")]
        if len(c) < 21: continue
        rows.append((c[1] == "success", int(c[6].split()[0]), int(c[8]), c[10] == "wipe", float(c[16]), int(re.match(r"(\d+) / (\d+) / (\d+)", c[9])[3])))
    return rows
variants = [("base", "run/human-normal_{n}.txt"), ("ch1.0", "var/ch1.0_hn_{n}.txt"), ("ch1.5", "var/ch1.5_hn_{n}.txt"), ("ch3.0", "var/ch3.0_hn_{n}.txt"),
            ("hp0", "var/hp0_hn_{n}.txt"), ("r2.0", "var/r2.0_hn_{n}.txt"), ("ch1.5+hp.25", "var/ch1.5hp0.25_hn_{n}.txt")]
print("variant       " + " | ".join(f"{n}P won wipe dn/run rev/run rev%" for n in (2, 3, 4)))
for name, pat in variants:
    cells = []
    for n in (2, 3, 4):
        r = load(os.path.join(d, pat.format(n=n)))
        k = len(r); dn = sum(x[1] for x in r); rv = sum(x[2] for x in r)
        cells.append(f"{sum(x[0] for x in r):2d}  {sum(x[3] for x in r):2d}  {dn/k:5.2f}  {rv/k:5.2f}  {rv/dn*100:3.0f}%")
    print(f"{name:12s}  " + " | ".join(cells))
