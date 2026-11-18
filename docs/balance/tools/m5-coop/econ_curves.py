"""M5 Issue 9: per-player-count economy curves from `evolve-runner economy --csv` output (stdlib only).
usage: python econ_curves.py file.csv   -> per wave per-player earned/level (cumulative and per-wave delta), by player count."""
import csv, sys, collections, statistics as st
rows = list(csv.DictReader(open(sys.argv[1], encoding="utf-8")))
by = collections.defaultdict(dict)  # (n,seed,player) -> wave -> (earned, level, left)
for r in rows:
    by[(int(r["players"]), int(r["seed"]), int(r["player"]))][int(r["wave"])] = (int(r["earned"]), int(r["level"]), int(r["left"]))
ns = sorted({k[0] for k in by})
W = sorted({w for v in by.values() for w in v})
print("per-wave (delta) currency earned per player, and level gained per wave; cumulative level")
for n in ns:
    ks = [k for k in by if k[0] == n]
    line_e, line_l, line_c = [], [], []
    for w in W:
        de, dl, cl = [], [], []
        for k in ks:
            v = by[k]
            if w in v and (w == 1 or (w - 1) in v):
                p = v[w - 1] if w > 1 else (0, 0, 0)
                de.append(v[w][0] - p[0]); dl.append(v[w][1] - p[1]); cl.append(v[w][1])
        line_e.append(st.mean(de) if de else float('nan')); line_l.append(st.mean(dl) if dl else float('nan')); line_c.append(st.mean(cl) if cl else float('nan'))
    print(f"{n}P earned/wave " + " ".join(f"{x:6.1f}" for x in line_e) + f" | total {sum(line_e):6.1f}")
    print(f"{n}P levels/wave " + " ".join(f"{x:6.2f}" for x in line_l))
    print(f"{n}P cum level   " + " ".join(f"{x:6.2f}" for x in line_c))
    fin = [by[k][max(by[k])][1] for k in ks]
    fin_all = [by[k][W[-1]][1] for k in ks if W[-1] in by[k]]
    print(f"{n}P final level mean {st.mean(fin):.2f} sd {st.pstdev(fin):.2f} (reached W{W[-1]}: {len(fin_all)}/{len(ks)}) n={len(ks)}")
