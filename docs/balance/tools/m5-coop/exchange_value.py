"""Exchange analysis (stdlib only): (1) integer-exact route efficiency for gifts / pools / passes / buy-pass-sell loops over tiers, waves and tax or fee settings;
(2) how often a gift would unlock a T3 buy, from `economy --csv` wallets at the start of a break (earned_w - spent_(w-1))."""
import csv, sys, collections, math
PRICE = [20, 44, 90, 185]; INFL = 0.07; SELL = 0.4
def wp(t, wave): return round(PRICE[t - 1] * (1 + INFL * (wave - 1)))  # MathF.Round is banker's; .5 ties are rare, see note
def tax(x, rate): return -(-x * round(rate * 1000) // 1000) if x > 0 else 0   # ceil(x * pm / 1000)
def sell(t, wave): return round(SELL * wp(t, wave))
def fee(t, wave, fr, tr): return max(-(-wp(t, wave) * round(fr * 1000) // 1000), tax(sell(t, wave), tr))

print("== (1) Route efficiency = what B gets / what A gives up (A's give-up = cash out + the weapon's sale value forgone)")
bad = 0; tot = 0
for tr in (0.10, 0.20, 0.30):
    for fr in (0.10, 0.20, 0.30):
        worst = 9; worst_case = None; guard_ok = fr >= tr * SELL
        for wave in range(1, 19):
            for t in (1, 2, 3, 4):
                P, sv, f = wp(t, wave), sell(t, wave), fee(t, wave, fr, tr)
                gift_eff = (sv - tax(sv, tr)) / sv            # sell then gift the proceeds
                pass_sell = sv / (sv + f)                      # pass it, B sells it
                buy_pass_sell = sv / (P + f)                   # A buys it new, passes, B sells it
                tot += 1
                if pass_sell > gift_eff + 1e-9 or buy_pass_sell > gift_eff + 1e-9: bad += 1
                worst = min(worst, gift_eff - pass_sell)
        print(f"tax {tr:.0%} fee {fr:.0%}: lint (fee >= tax*sellFraction = {tr*SELL:.3f}) {'ok' if guard_ok else 'FAIL'}; min(gift eff - pass+sell eff) over W1-18 x T1-4 = {worst:+.3f}  (negative = a loop beats the gift)")
print(f"loop beats gift in {bad} of {tot} (tax,fee,wave,tier) cells")
print("exact tie rate (pass+sell = sell+gift): fee_rate* = sellFraction*tax/(1-tax):", {f"tax {t:.0%}": round(SELL * t / (1 - t), 3) for t in (0.1, 0.2, 0.3)})
print("\n== gift tax by amount at 20%:")
print(" amount  tax  receives  efficiency:", "  ".join(f"{x}:{tax(x,0.2)}/{(x-tax(x,0.2))/x:.0%}" for x in (5, 6, 10, 11, 15, 20, 25, 30, 50, 100)))
print("\n== pass vs the alternatives (receiver USES the weapon; value = replacement price P)  at 20% fee, W6")
for t in (1, 2, 3, 4):
    P, sv, f = wp(t, 6), sell(t, 6), fee(t, 6, .2, .2)
    print(f" T{t}: price {P}, sells {sv}, fee {f}. B gets a P={P} weapon for a cost to A of {f} cash + {sv} forgone = {f+sv}; moving the same P by gift costs {math.ceil(P/0.8)}")
if len(sys.argv) > 1:
    rows = list(csv.DictReader(open(sys.argv[1], encoding="utf-8")))
    by = collections.defaultdict(dict)
    for r in rows: by[(int(r["players"]), int(r["seed"]))][(int(r["player"]), int(r["wave"]))] = (int(r["earned"]), int(r["spent"]))
    print("\n== (2) breaks where a gift (tax 20%) unlocks a T3 buy nobody could afford alone; donors keep a reserve = one T2 price (or 0)")
    print("N wave  n_breaks  nobody-can-afford-T3  unlocked(reserve T2)  unlocked(reserve 0)  mean team wallet  mean max-min spread")
    for n in (2, 3, 4):
        for wave in (3, 4, 5, 6, 7):
            p3, p2 = wp(3, wave), wp(2, wave); cnt = nb = u1 = u0 = 0; tw = sp = 0
            for (nn, seed), v in by.items():
                if nn != n: continue
                try: w = [v[(p, wave)][0] - (v[(p, wave - 1)][1] if (p, wave - 1) in v else 0) for p in range(1, n + 1)]
                except KeyError: continue
                cnt += 1; tw += sum(w); sp += max(w) - min(w)
                if max(w) >= p3: continue
                nb += 1
                r = max(range(n), key=lambda i: w[i])        # best placed receiver
                for res, k in ((p2, 1), (0, 0)):
                    spare = sum(max(0, w[i] - res) for i in range(n) if i != r)
                    # gifts are taxed 20% on top-of-amount: receiver gets 0.8 of what leaves (ceil rounding ignored)
                    if w[r] + 0.8 * spare >= p3: (u1 if k else u0).__iadd__(0) if False else None
                    if w[r] + 0.8 * spare >= p3:
                        if k: u1 += 1
                        else: u0 += 1
            if cnt: print(f"{n} W{wave}  {cnt:4d}   {nb:4d} ({nb/cnt:4.0%})          {u1:4d} ({u1/cnt:4.0%})         {u0:4d} ({u0/cnt:4.0%})        {tw/cnt:6.0f}       {sp/cnt:6.0f}")
