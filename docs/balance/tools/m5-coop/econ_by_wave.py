"""Per wave-id income and level gain per player by player count from an `economy --csv` file (stdlib only)."""
import csv, sys, collections, statistics as st
rows = list(csv.DictReader(open(sys.argv[1], encoding="utf-8")))
by = collections.defaultdict(dict)
meta = {}
for r in rows:
    k = (int(r["players"]), int(r["seed"]), int(r["player"]))
    by[k][int(r["wave"])] = (int(r["earned"]), int(r["level"]), float(r["wave_s"]))
    meta[(k, int(r["wave"]))] = r["wave_id"]
acc = collections.defaultdict(lambda: collections.defaultdict(list))
for k, v in by.items():
    for w in v:
        if w > 1 and (w - 1) not in v: continue
        p = v[w - 1] if w > 1 else (0, 0, 0)
        acc[(w, meta[(k, w)])][k[0]].append((v[w][0] - p[0], v[w][1] - p[1], v[w][2]))
print("wave  wave_id                         | per N: n  earned  dLevel  secs")
for (w, wid) in sorted(acc):
    s = f"W{w} {wid:32s}"
    for n in (1, 2, 3, 4):
        x = acc[(w, wid)].get(n, [])
        if x: s += f" | {n}P n={len(x)//n:3d} {st.mean(a for a,_,_ in x):6.1f} {st.mean(b for _,b,_ in x):5.2f} {st.mean(c for _,_,c in x):5.1f}"
        else: s += " | -"
    print(s)
