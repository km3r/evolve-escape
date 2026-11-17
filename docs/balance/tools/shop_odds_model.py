"""Shop / mutation offer odds model (playtest F3, 2026-11-16).

Monte Carlo of ONE player's offers over a run under candidate offer rules.
Stdlib only, deterministic (SEED below), runs in well under 30 s:  python shop_odds_model.py

Mirrors (simplified) World.Shop.cs RollShop and World.Mutations.cs RollMutationCards:
  shop: 4 cards, each item p=0.33 else weapon, uniform without replacement, tier from tierOdds
        by PriceWave (model: cleared wave + 1), weapon guaranteed through PriceWave 2.
  mutations: 2 serums + 1 implant, lean strain x2, own exclusive x1.5; serums may repeat and
        every copy counts toward the strain set (World.Strains.StrainCount); owned implants leave the pool.
Simplifications are marked (assumption) in docs/balance/2026-11-16-shop-odds.md.
"""
import random
import statistics

SEED = 20261116
TRIALS = 800   # SE <= 1.8 pp per cell; raise for a final pass (runtime scales linearly)

TIER_ODDS = [(1, [100, 0, 0, 0]), (4, [70, 30, 0, 0]), (7, [40, 45, 15, 0]), (13, [15, 40, 35, 10])]
ITEM_CHANCE = 0.33
CARDS = 4
SHOP_BREAKS = range(1, 18)          # shop after waves 1..17 (assumption: none after the final boss)
# mutation picks: 2 starting picks (implant-only, then serum-only) before wave 1, then 10 level picks
LEVEL_PICK_WAVES = [round(1.7 * i) for i in range(1, 11)]   # 2,3,5,7,8,10,12,14,15,17 (assumption)

SCALES = {
    # weapons in shop, items, strains, general serums / implants per strain, partners of the starter
    "today": dict(weapons=13, items=11, strains=4, serums=2, implants=2, partners=1),
    "3x":    dict(weapons=40, items=33, strains=8, serums=4, implants=4, partners=1),
    "3x-2p": dict(weapons=40, items=33, strains=8, serums=4, implants=4, partners=2),
}

RULES = {
    # k: affinity weight; pity: breaks/offers without an on-build card before one is forced;
    # explore_shop / explore_mut: one card drawn only from families / strains you do not own;
    # rerolls: shop rerolls per break when nothing on-target rolled
    "R0 current":        dict(k=1, pity=0, explore_shop=False, explore_mut=False, rerolls=0),
    "R0 +1 reroll":      dict(k=1, pity=0, explore_shop=False, explore_mut=False, rerolls=1),
    "R1 k=2":            dict(k=2, pity=0, explore_shop=False, explore_mut=False, rerolls=0),
    "R1 k=3":            dict(k=3, pity=0, explore_shop=False, explore_mut=False, rerolls=0),
    "R2 N=2":            dict(k=1, pity=2, explore_shop=False, explore_mut=False, rerolls=0),
    "R2 N=3":            dict(k=1, pity=3, explore_shop=False, explore_mut=False, rerolls=0),
    "R3 shop only":      dict(k=1, pity=0, explore_shop=True, explore_mut=False, rerolls=0),
    "R3 shop+mut":       dict(k=1, pity=0, explore_shop=True, explore_mut=True, rerolls=0),
    "R4 k2 N3 R3shop":   dict(k=2, pity=3, explore_shop=True, explore_mut=False, rerolls=0),
    "R4 k2 N3 R3both":   dict(k=2, pity=3, explore_shop=True, explore_mut=True, rerolls=0),
    # R5: affinity as a target SHARE of weapon draws (scales with pool size; x1 today), mutations k=2
    "R5 share33 +R3shop": dict(k=2, share=0.33, max_mult=4, pity=0, explore_shop=True, explore_mut=False, rerolls=0),
    "R5 +pity N=3":       dict(k=2, share=0.33, max_mult=4, pity=3, explore_shop=True, explore_mut=False, rerolls=0),
}
FAMILIES = 4


def tier_weights(wave):
    w = TIER_ODDS[0][1]
    for start, ws in TIER_ODDS:
        if wave >= start:
            w = ws
    return w


def wpick(rng, pool, weight):
    """Weighted draw of one element of pool (list); returns index."""
    total = sum(weight(x) for x in pool)
    r = rng.random() * total
    for i, x in enumerate(pool):
        r -= weight(x)
        if r < 0:
            return i
    return len(pool) - 1


# ---------------------------------------------------------------- shop / fusion
def build_recipes(rng, n_weapons, partners):
    """Starter A=0 with `partners` partners (1..partners); fillers 10,11 (or 5,6 today) get random partners."""
    partner = {w: set() for w in range(n_weapons)}
    for b in range(1, partners + 1):
        partner[0].add(b)
        partner[b].add(0)
    # other weapons: pair the rest up, ~90% of weapons in a recipe (12/13 today, 36/40 at 3x)
    rest = list(range(partners + 1, n_weapons))
    rng.shuffle(rest)
    keep = int(len(rest) * 0.9) // 2 * 2
    for i in range(0, keep, 2):
        partner[rest[i]].add(rest[i + 1])
        partner[rest[i + 1]].add(rest[i])
    return partner, rest[:2]


def sim_shop(rule, sc, rng):
    nW, nI = sc["weapons"], sc["items"]
    partner, fillers = build_recipes(rng, nW, sc["partners"])
    targets_b = set(partner[0])
    fam = lambda w: w % FAMILIES
    held = {0: [1], fillers[0]: [1], fillers[1]: [1]}   # weapon -> list of copy tiers (assumption: 2 filler weapons)
    seen_a = seen_b = None
    ready = None
    dry = 0
    explore = []

    def max_tier(w):
        return max(held[w]) if w in held else 0

    def add_copy(w, t):
        tiers = held.setdefault(w, [])
        tiers.append(t)
        tiers.sort()
        merged = True
        while merged:                      # free combine: two same-tier copies -> tier + 1
            merged = False
            for i in range(len(tiers) - 1):
                if tiers[i] == tiers[i + 1] and tiers[i] < 4:
                    t2 = tiers[i] + 1
                    del tiers[i:i + 2]
                    tiers.append(t2)
                    tiers.sort()
                    merged = True
                    break

    def on_build(w):  # copy of a held weapon (below T4) or recipe partner of a held weapon
        return (w in held and max_tier(w) < 4) or any(w in partner[h] for h in held)

    def roll(wave):
        weights = tier_weights(wave + 1)
        wpool = list(range(nW))
        ipool = nI
        cards = []
        ob = {w for w in wpool if on_build(w)}
        k = rule["k"]
        if "share" in rule:   # weight so on-build weapons are ~share of weapon draws, clamped to [1, max_mult]
            n_on, n_off = len(ob), nW - len(ob)
            k = 1.0 if n_on == 0 else min(rule["max_mult"], max(1.0, rule["share"] * n_off / ((1 - rule["share"]) * n_on)))
        wt = lambda w: k if w in ob else 1
        n_cards = CARDS
        explore_card = None
        if rule["explore_shop"]:
            owned_f = {fam(h) for h in held}
            cand = [w for w in wpool if fam(w) not in owned_f]
            if cand:
                explore_card = cand[rng.randrange(len(cand))]
                wpool.remove(explore_card)
                n_cards -= 1
        for _ in range(n_cards):
            if ipool > 0 and rng.random() < ITEM_CHANCE:
                ipool -= 1
                cards.append(("item", None, 0))
            else:
                w = wpool.pop(wpick(rng, wpool, wt))
                t = 1 + wpick(rng, [0, 1, 2, 3], lambda i: weights[i])
                cards.append(("weapon", w, t))
        if explore_card is not None:
            cards.append(("weapon", explore_card, 1 + wpick(rng, [0, 1, 2, 3], lambda i: weights[i])))
        if wave + 1 <= 2 and not any(c[0] == "weapon" for c in cards):
            w = wpool.pop(rng.randrange(len(wpool)))
            cards[-1] = ("weapon", w, 1)
        return cards, wpool, weights

    for wave in SHOP_BREAKS:
        cards, wpool, weights = roll(wave)
        if rule["pity"] and dry >= rule["pity"] and not any(c[0] == "weapon" and on_build(c[1]) for c in cards):
            cand = [w for w in wpool if on_build(w)]
            if cand:
                w = cand[rng.randrange(len(cand))]
                idx = next((i for i, c in enumerate(cards) if c[0] == "item"), len(cards) - 1)
                cards[idx] = ("weapon", w, 1 + wpick(rng, [0, 1, 2, 3], lambda i: weights[i]))
        owned_f = {fam(h) for h in held}
        explore.append(len({fam(c[1]) for c in cards if c[0] == "weapon"} - owned_f))
        dry = 0 if any(c[0] == "weapon" and on_build(c[1]) for c in cards) else dry + 1
        budget = 2                          # ~1-2 on-target buys per break (assumption); a T3+ card costs 2
        rerolls = rule["rerolls"]
        while True:
            # A copies count as "seen A" (the starter is held; a second copy is needed to reach T2)
            for kind, w, t in cards:
                if kind != "weapon":
                    continue
                if w == 0 and seen_a is None:
                    seen_a = wave
                if w in targets_b and seen_b is None:
                    seen_b = wave
            if ready is None:
                buys = sorted([c for c in cards if c[0] == "weapon" and (c[1] == 0 or c[1] in targets_b)],
                              key=lambda c: -c[2])
                bought = False
                for kind, w, t in buys:
                    if w == 0 and max_tier(0) >= 2:
                        continue
                    if w in targets_b and any(max_tier(b) >= 2 for b in targets_b):
                        continue
                    cost = 2 if t >= 3 else 1
                    if cost <= budget:
                        budget -= cost
                        add_copy(w, t)
                        bought = True
                if max_tier(0) >= 2 and any(max_tier(b) >= 2 for b in targets_b):
                    ready = wave
                if not bought and rerolls > 0 and ready is None:
                    rerolls -= 1
                    cards, wpool, weights = roll(wave)
                    continue
            break
    return seen_a, seen_b, ready, statistics.mean(explore)


# ---------------------------------------------------------------- mutations
def build_mutations(sc, lean):
    """List of (id, strain, kind, base_weight). Exclusive implant for the character's lean strain."""
    muts = []
    for s in range(sc["strains"]):
        for _ in range(sc["serums"]):
            muts.append((len(muts), s, "serum", 1.0))
        for _ in range(sc["implants"]):
            muts.append((len(muts), s, "implant", 1.0))
    muts.append((len(muts), lean, "implant", 1.5))   # own exclusive x1.5
    return muts


def sim_mut(rule, sc, rng, lean_on_target):
    target = 0
    lean = 0 if lean_on_target else 1
    muts = build_mutations(sc, lean)
    counts = {}
    owned_implants = set()
    dry = 0
    got12 = got_end = None
    explore = []
    picks = [("implant", -1), ("serum", -1)] + [(None, w) for w in LEVEL_PICK_WAVES]
    for n, (only, wave) in enumerate(picks):
        k = rule["k"]
        live = lambda s: 0 < counts.get(s, 0) < 3      # working toward a set
        def weight(m):
            w = m[3] * (2.0 if m[1] == lean else 1.0)
            return w * (k if live(m[1]) else 1)
        pool = [m for m in muts if not (m[2] == "implant" and m[0] in owned_implants)]
        cards = []

        def draw(kind, count, restrict=None):
            for _ in range(count):
                cand = [m for m in pool if (kind is None or m[2] == kind) and (restrict is None or restrict(m))]
                if not cand:
                    return
                m = cand[wpick(rng, cand, weight)]
                pool.remove(m)
                cards.append(m)

        if only:
            draw(only, 3)
        else:
            if rule["explore_mut"]:
                draw("serum", 1)
                draw("serum", 1, restrict=lambda m: counts.get(m[1], 0) == 0)
                if len(cards) < 2:
                    draw("serum", 2 - len(cards))
            else:
                draw("serum", 2)
            draw("implant", 1)
            draw(None, 3 - len(cards))
        if rule["pity"] and dry >= rule["pity"] and not any(live(m[1]) for m in cards):
            cand = [m for m in pool if live(m[1]) and m[2] == cards[0][2]]
            if cand:
                cards[0] = cand[rng.randrange(len(cand))]
        explore.append(len({m[1] for m in cards if counts.get(m[1], 0) == 0}))
        dry = 0 if any(live(m[1]) for m in cards) else dry + 1
        on_t = [m for m in cards if m[1] == target]
        pick = on_t[0] if on_t else cards[rng.randrange(len(cards))]   # committed: target if offered, else random
        counts[pick[1]] = counts.get(pick[1], 0) + 1
        if pick[2] == "implant":
            owned_implants.add(pick[0])
        if counts.get(target, 0) >= 3:
            if wave < 12 and got12 is None:
                got12 = True
            got_end = True
    return bool(got12), bool(got_end), statistics.mean(explore)


def pct(x):
    return f"{100 * x:5.1f}%"


def main():
    print(f"seed={SEED} trials={TRIALS}  level mutation picks after waves {LEVEL_PICK_WAVES}")
    for sname, sc in SCALES.items():
        print(f"\n== {sname}: {sc}")
        print(f"{'rule':20} | {'3set<w12':>8} {'3set end':>8} {'off<w12':>8} {'offEnd':>8} {'newStr':>6} |"
              f" {'AB<w9':>6} {'AB<w12':>6} {'fuse med':>8} {'fuse<12':>7} {'fuseEnd':>7} {'newFam':>6}")
        for rname, rule in RULES.items():
            shop_only = sname == "3x-2p"   # mutation pool is identical to 3x: skip, and only the key rules
            if shop_only and rname not in ("R0 current", "R0 +1 reroll", "R1 k=3", "R5 share33 +R3shop"):
                continue
            rng = random.Random(SEED)
            m_on = [(0, 0, 0)] if shop_only else [sim_mut(rule, sc, rng, True) for _ in range(TRIALS)]
            m_off = [(0, 0, 0)] if shop_only else [sim_mut(rule, sc, rng, False) for _ in range(TRIALS)]
            s = [sim_shop(rule, sc, rng) for _ in range(TRIALS)]
            ab9 = sum(1 for a, b, r, e in s if a is not None and b is not None and max(a, b) <= 8) / TRIALS
            ab12 = sum(1 for a, b, r, e in s if a is not None and b is not None and max(a, b) <= 11) / TRIALS
            ready = [r + 1 if r is not None else 99 for a, b, r, e in s]   # fusion possible before wave r+1
            f12 = sum(1 for r in ready if r <= 12) / TRIALS
            fend = sum(1 for r in ready if r < 99) / TRIALS
            med = statistics.median(ready)
            mut = (f"{'(same as 3x)':>42}" if shop_only else
                   f"{pct(sum(x[0] for x in m_on) / len(m_on)):>8} {pct(sum(x[1] for x in m_on) / len(m_on)):>8}"
                   f" {pct(sum(x[0] for x in m_off) / len(m_off)):>8} {pct(sum(x[1] for x in m_off) / len(m_off)):>8}"
                   f" {statistics.mean(x[2] for x in m_on):6.2f}")
            print(f"{rname:20} | {mut} |"
                  f" {pct(ab9):>6} {pct(ab12):>6} {('w' + str(med)) if med < 99 else 'never':>8} {pct(f12):>7} {pct(fend):>7}"
                  f" {statistics.mean(x[3] for x in s):6.2f}")


if __name__ == "__main__":
    main()
