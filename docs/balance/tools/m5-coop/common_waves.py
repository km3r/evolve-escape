"""Levels and currency per player on the waves every player count shares (W1 W2 W4 W5 W7) vs the branch waves (W3 W6)."""
import csv, sys, collections, statistics as st
rows = list(csv.DictReader(open(sys.argv[1], encoding="utf-8")))
by = collections.defaultdict(dict)
for r in rows:
    by[(int(r["players"]), int(r["seed"]), int(r["player"]))][int(r["wave"])] = (int(r["earned"]), int(r["level"]))
def xp(L): return 45 * L + 11 * L * (L - 1)  # cumulative XP to reach level L (levelXpBase 45, step 22)
COMMON = (1, 2, 4, 5, 7)
res = {}
for n in (1, 2, 3, 4):
    c_l, b_l, c_e, b_e, tot_l, tot_x = [], [], [], [], [], []
    for k, v in by.items():
        if k[0] != n or len(v) < 7: continue
        dl = {w: v[w][1] - (v[w - 1][1] if w > 1 else 0) for w in v}
        de = {w: v[w][0] - (v[w - 1][0] if w > 1 else 0) for w in v}
        c_l.append(sum(dl[w] for w in COMMON)); b_l.append(dl[3] + dl[6])
        c_e.append(sum(de[w] for w in COMMON)); b_e.append(de[3] + de[6])
        tot_l.append(v[7][1]); tot_x.append(xp(v[7][1]))
    res[n] = [st.mean(x) for x in (c_l, b_l, tot_l, tot_x, c_e, b_e)]
base = res[1]
print("N  commonLv  branchLv  endLv  endXPeq  commonCur  branchCur | ratio to 1P: commonLv endLv endXPeq commonCur")
for n in (1, 2, 3, 4):
    r = res[n]
    print(f"{n}  {r[0]:7.2f}  {r[1]:7.2f}  {r[2]:5.2f}  {r[3]:7.0f}  {r[4]:8.1f}  {r[5]:8.1f} | {r[0]/base[0]:.2f} {r[2]/base[2]:.2f} {r[3]/base[3]:.2f} {r[4]/base[4]:.2f}")
