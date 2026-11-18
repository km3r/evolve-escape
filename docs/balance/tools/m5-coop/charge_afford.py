"""Can the team afford a revive charge at the Special shop (after slot 6 in run/biome-1)? From `economy --csv` rows (stdlib only).
Wallet at the start of break w = earned_w - spent_(w-1) per player. Price = round(round(90*(1+0.07*(w-1))) * 1.5 * team[n] * (1+0.25*bought))."""
import csv, sys, collections, statistics as st
W = int(sys.argv[2]) if len(sys.argv) > 2 else 6
TEAM = [1, 1.6, 2.1, 2.6]
rows = list(csv.DictReader(open(sys.argv[1], encoding="utf-8")))
by = collections.defaultdict(dict)
for r in rows:
    by[(int(r["players"]), int(r["seed"]))][(int(r["player"]), int(r["wave"]))] = (int(r["earned"]), int(r["spent"]), int(r["left"]))
t3 = round(90 * (1 + 0.07 * (W - 1)))
print(f"W{W} T3 price {t3}")
print("N  price  (per-player share)  wallet/player mean  team wallet mean  p10-p90 team  afford1  afford2(+25%)  afford3(+50%)  share-of-wallet  T3-equivalents")
for n in (1, 2, 3, 4):
    team = []
    for (nn, seed), v in by.items():
        if nn != n: continue
        tot = 0
        for p in range(1, n + 1):
            if (p, W) not in v: break
            e, s, l = v[(p, W)]
            prev_spent = v[(p, W - 1)][1] if (p, W - 1) in v else 0
            tot += e - prev_spent
        else:
            team.append(tot)
    price = lambda b: round(t3 * 1.5 * TEAM[n - 1] * (1 + 0.25 * b))
    a = [sum(t >= price(b) for t in team) / len(team) * 100 for b in (0, 1, 2)]
    q = sorted(team)
    print(f"{n}  {price(0):4d}   ({price(0)/n:5.0f})       {st.mean(team)/n:7.1f}            {st.mean(team):7.1f}       {q[len(q)//10]:.0f}-{q[9*len(q)//10]:.0f}   {a[0]:5.0f}%   {a[1]:5.0f}%   {a[2]:5.0f}%    {price(0)/st.mean(team)*100:5.0f}%     {price(0)/n/t3:.2f}")
