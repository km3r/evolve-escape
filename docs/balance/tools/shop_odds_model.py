"""Shop / mutation offer odds model (playtest F3, 2026-11-16).

Monte Carlo of ONE player's offers over a run under candidate offer rules.
Stdlib only, deterministic (SEED below), runs in well under 30 s:  python shop_odds_model.py

Mirrors (simplified) World.Shop.cs RollShop and World.Mutations.cs RollMutationCards:
  shop: 4 cards, each item p=0.33 else weapon, uniform without replacement, tier from tierOdds
        by PriceWave (model: cleared wave + 1), weapon guaranteed through PriceWave 2.
  mutations: 2 serums + 1 implant, lean strain x2, own exclusive x1.5; serums may repeat and
        every copy counts toward the strain set (World.Strains.StrainCount); owned implants leave the pool.
Simplifications are marked (assumption) in docs/balance/2026-11-16-shop-odds.md.

2026-11-17 section (Q-141 (a), Q-142 (c); docs/balance/2026-11-17-set-odds.md): sim_mut2 / sim_shop2 mirror the
SHIPPED Q-140 rules (pity forces on the Nth dry offer and replaces the last card of the candidate's kind; shop explore
only when no card is new; shop pity on break-start shops), a set-count rule switch (full / once / b) and a
mutationOffers sweep. Scale SCALE_Q141 gives every weapon 2 recipe partners (~40 recipes, one random cycle).

  python shop_odds_model.py                  both sections
  python shop_odds_model.py --section 1117   only the 2026-11-17 tables
  python shop_odds_model.py --section 1116   only the 2026-11-16 tables
"""
import random
import statistics
import sys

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
# 2026-11-17: Q-141 (a) launch case, 2 partners for EVERY weapon (one random 40-cycle = 40 recipes)
SCALE_Q141 = dict(weapons=40, items=33, strains=8, serums=4, implants=4, partners=2, graph="cycle2")
# Q-049 launch count (~30 base weapons): 1 partner (pairs, ~14 recipes) vs 2 partners (30 recipes); 25 items (assumption)
SCALE_30 = dict(weapons=30, items=25, strains=8, serums=4, implants=4, partners=1)
SCALE_30_Q141 = dict(weapons=30, items=25, strains=8, serums=4, implants=4, partners=2, graph="cycle2")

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


# ---------------------------------------------------------------- 2026-11-17: shipped Q-140 rules
SHIPPED_MUT = dict(serums=2, implants=1, lean=2.0, excl=1.5, owned=2.0, pity=3)   # progression.json mutationOffers
TRIALS2 = 2000   # SE <= 1.1 pp per cell


def sim_mut2(cfg, sc, rng, lean_on_target, count_mode="full", choose_at_start=False):
    """Mirror of World.Mutations.cs RollMutationCards + MutationPity (Q-140 as shipped).

    count_mode: "full" = every copy counts toward the set (shipped); "once" = a repeated serum counts once (Q-142 a);
    "b" = copies count but the 3-set needs >= 2 distinct mutations (Q-142 b).
    choose_at_start (off-lean only): the target is the strain of the first non-lean card the player takes (at the
    starting implant pick), instead of a strain fixed blind before any offer.
    Returns (3-set before W12, 3-set by end, target share of level-offer cards, share of level offers whose 3 cards
    are one strain, mean unowned strains per offer, then raw counts while the target set is open: target cards,
    cards, offers with >= 2 target cards, offers).
    """
    target = 0
    lean = 0 if lean_on_target else 1
    if choose_at_start and not lean_on_target:
        target = None
    muts = []   # (id, strain, kind, exclusive)
    for st in range(sc["strains"]):
        for _ in range(sc["serums"]):
            muts.append((len(muts), st, "serum", False))
        for _ in range(sc["implants"]):
            muts.append((len(muts), st, "implant", False))
    muts.append((len(muts), lean, "implant", True))
    owned = []          # mutation ids, repeats included
    owned_implants = set()
    dry = 0
    got12 = got_end = False
    tgt_cards = all_cards = mono = offers = 0
    open_offers = open_tgt = open_two = 0
    explore = []

    def copies(st):
        return sum(1 for i in owned if muts[i][1] == st)

    def distinct(st):
        return len({i for i in owned if muts[i][1] == st})

    def has3(st):
        if count_mode == "once":
            return distinct(st) >= 3
        if count_mode == "b":
            return copies(st) >= 3 and distinct(st) >= 2
        return copies(st) >= 3

    def is_open(st):   # IsOpenStrain: holds one, a set still to complete
        n = distinct(st) if count_mode == "once" else copies(st)
        return n > 0 and not has3(st)

    picks = [("implant", -1), ("serum", -1)] + [(None, w) for w in LEVEL_PICK_WAVES]
    for only, wave in picks:
        open_s = {st for st in range(sc["strains"]) if is_open(st)}
        pool = []
        for m in muts:
            if m[2] == "implant" and m[0] in owned_implants:
                continue
            w = ((cfg["lean"] if m[1] == lean else 1.0) * (cfg["excl"] if m[3] else 1.0)
                 * (cfg["owned"] if m[1] in open_s else 1.0))
            pool.append((m, w))
        cards = []

        def draw(kind, count):
            for _ in range(count):
                idx = [i for i, (m, w) in enumerate(pool) if kind is None or m[2] == kind]
                total = sum(pool[i][1] for i in idx)
                if total <= 0:
                    return
                r = rng.random() * total
                pick = idx[-1]
                for i in idx:
                    r -= pool[i][1]
                    if r < 0:
                        pick = i
                        break
                cards.append(pool.pop(pick)[0])

        n_cards = cfg["serums"] + cfg["implants"]
        if only:
            draw(only, n_cards)   # starting pick: no pity (RollMutationCards returns before MutationPity)
        else:
            draw("serum", cfg["serums"])
            draw("implant", cfg["implants"])
            draw(None, n_cards - len(cards))
            if cfg["pity"] > 0:
                if any(m[1] in open_s for m in cards):
                    dry = 0
                else:
                    cand = [(m, w) for m, w in pool if m[1] in open_s]
                    if cand:
                        dry += 1
                        if dry >= cfg["pity"]:
                            r = rng.random() * sum(w for _, w in cand)
                            pm = cand[-1][0]
                            for m, w in cand:
                                r -= w
                                if r < 0:
                                    pm = m
                                    break
                            at = max((i for i, c in enumerate(cards) if c[2] == pm[2]), default=len(cards) - 1)
                            cards[at] = pm
                            dry = 0
            offers += 1
            all_cards += len(cards)
            tgt_cards += sum(1 for m in cards if m[1] == target)
            mono += len({m[1] for m in cards}) == 1
            explore.append(len({m[1] for m in cards if copies(m[1]) == 0}))
            if target is not None and is_open(target):   # "is every offer my strain?" while the set is open
                n_t = sum(1 for m in cards if m[1] == target)
                open_offers += 1
                open_tgt += n_t
                open_two += n_t >= 2
        if target is None:
            off = [m for m in cards if m[1] != lean]
            if off:
                target = off[0][1]
        on_t = [m for m in cards if m[1] == target]
        if on_t:   # committed: a target card, a new one first
            fresh = [m for m in on_t if m[0] not in owned]
            pick = fresh[0] if fresh else on_t[0]
        else:
            pick = cards[rng.randrange(len(cards))]
        owned.append(pick[0])
        if pick[2] == "implant":
            owned_implants.add(pick[0])
        if target is not None and has3(target):
            if wave < 12:
                got12 = True
            got_end = True
    return (got12, got_end, tgt_cards / all_cards, mono / offers, statistics.mean(explore),
            open_tgt, 3 * open_offers, open_two, open_offers)


def build_recipes2(rng, sc):
    """Q-141 (a): every weapon has 2 partners (a random Hamiltonian cycle: 40 recipes over 40 weapons).

    Fillers are 2 random weapons other than A and its partners. (build_recipes, used by the 2026-11-16 tables, takes
    rest[:2], which are always each other's partners: that under-counts on-build weapons; fixed here.)"""
    if sc.get("graph") != "cycle2":
        partner, _ = build_recipes(rng, sc["weapons"], sc["partners"])
        rest = [w for w in range(1, sc["weapons"]) if w not in partner[0]]
        rng.shuffle(rest)
        return partner, rest[:2]
    n = sc["weapons"]
    order = list(range(n))
    rng.shuffle(order)
    partner = {w: set() for w in range(n)}
    for i in range(n):
        a, b = order[i], order[(i + 1) % n]
        partner[a].add(b)
        partner[b].add(a)
    rest = [w for w in range(1, n) if w not in partner[0]]
    rng.shuffle(rest)
    return partner, rest[:2]


def sim_shop2(sc, rng, affinity=True, explore=True, pity=3, share=0.33, max_mult=4.0, policy="starter"):
    """Mirror of World.Shop.cs RollShop + ShopPity (Q-140 as shipped).

    policy "starter": the player chases a recipe of starter A and commits to the first partner it buys (a T2+ card of
    the other partner is still taken). policy "any": any recipe between held weapons counts (copies of held weapons
    with a held partner first, then a new partner of a held weapon while a slot is free, then other held copies)."""
    nW, nI = sc["weapons"], sc["items"]
    partner, fillers = build_recipes2(rng, sc)
    targets_b = set(partner[0])
    fam = lambda w: w % FAMILIES
    held = {0: [1], fillers[0]: [1], fillers[1]: [1]}
    seen_a = seen_b = ready = None
    dry = 0
    newfam = []

    def max_tier(w):
        return max(held[w]) if w in held else 0

    def add_copy(w, t):
        tiers = held.setdefault(w, [])
        tiers.append(t)
        tiers.sort()
        merged = True
        while merged:
            merged = False
            for i in range(len(tiers) - 1):
                if tiers[i] == tiers[i + 1] and tiers[i] < 4:
                    t2 = tiers[i] + 1
                    del tiers[i:i + 2]
                    tiers.append(t2)
                    tiers.sort()
                    merged = True
                    break

    def tier(weights):
        return 1 + wpick(rng, [0, 1, 2, 3], lambda i: weights[i])

    for wave in SHOP_BREAKS:
        weights = tier_weights(wave + 1)
        ob = {w for w in range(nW) if w in held or any(w in partner[h] for h in held)}   # held-copy, recipe-partner
        owned_f = {fam(h) for h in held}
        wpool = list(range(nW))
        ipool = nI
        k = 1.0
        if affinity and 0 < len(ob) < nW:
            k = min(max_mult, max(1.0, share * (nW - len(ob)) / ((1 - share) * len(ob))))
        cards = []
        for _ in range(CARDS):
            if ipool > 0 and rng.random() < ITEM_CHANCE:
                ipool -= 1
                cards.append(("item", None, 0))
            else:
                w = wpool.pop(wpick(rng, wpool, lambda x: k if x in ob else 1.0))
                cards.append(("weapon", w, tier(weights)))
        placed = set()
        if explore:   # only if no card is new: the last card that isn't on-build becomes one
            placed = {i for i, c in enumerate(cards) if c[0] == "weapon" and fam(c[1]) not in owned_f}
            if not placed:
                for i in range(CARDS - 1, -1, -1):
                    if cards[i][0] == "weapon" and cards[i][1] in ob:
                        continue
                    fresh = [w for w in wpool if fam(w) not in owned_f]
                    if not fresh:
                        break
                    w = fresh[rng.randrange(len(fresh))]
                    wpool.remove(w)
                    if cards[i][0] == "weapon":
                        wpool.append(cards[i][1])
                    cards[i] = ("weapon", w, tier(weights))
                    placed.add(i)
                    break
        if pity:
            if any(c[0] == "weapon" and c[1] in ob for c in cards):
                dry = 0
            else:
                cand = [w for w in wpool if w in ob]
                if cand:
                    dry += 1
                    if dry >= pity:
                        for i in range(CARDS - 1, -1, -1):
                            if i in placed:
                                continue
                            cards[i] = ("weapon", cand[rng.randrange(len(cand))], tier(weights))
                            dry = 0
                            break
        if wave + 1 <= 2 and not any(c[0] == "weapon" for c in cards):
            cards[-1] = ("weapon", wpool[rng.randrange(len(wpool))], tier(weights))
        newfam.append(len({fam(c[1]) for c in cards if c[0] == "weapon"} - owned_f))
        for kind, w, t in cards:
            if kind != "weapon":
                continue
            if w == 0 and seen_a is None:
                seen_a = wave
            if w in targets_b and seen_b is None:
                seen_b = wave
        if ready is None and policy == "any":
            # flexible player: any recipe between held weapons counts; 4 weapon slots (3 held at the start)
            budget = 2

            def prio(c):
                w, t = c[1], c[2]
                if w in held:
                    if max_tier(w) >= 2:
                        return None
                    if any(p in held for p in partner[w]):
                        return 0
                    return 2 if len(held) < 4 and partner[w] else None   # only while a partner can still join
                if len(held) < 4 and any(p in held for p in partner[w]):
                    return 1
                return None
            buys = sorted([(prio(c), -c[2], c) for c in cards if c[0] == "weapon" and prio(c) is not None],
                          key=lambda x: (x[0], x[1]))
            for _, _, (kind, w, t) in buys:
                if prio((kind, w, t)) is None:
                    continue
                cost = 2 if t >= 3 else 1
                if cost <= budget:
                    budget -= cost
                    add_copy(w, t)
            if any(max_tier(a) >= 2 and max_tier(b) >= 2 for a in held for b in partner[a] if b in held):
                ready = wave
        elif ready is None:
            budget = 2
            mine = [b for b in targets_b if b in held]
            for kind, w, t in sorted([c for c in cards if c[0] == "weapon" and (c[1] == 0 or c[1] in targets_b)],
                                     key=lambda c: -c[2]):
                if w == 0 and max_tier(0) >= 2:
                    continue
                if w in targets_b and (any(max_tier(b) >= 2 for b in targets_b) or (mine and w not in mine and t < 2)):
                    continue
                cost = 2 if t >= 3 else 1
                if cost <= budget:
                    budget -= cost
                    add_copy(w, t)
                    if w in targets_b and w not in mine:
                        mine.append(w)
            if max_tier(0) >= 2 and any(max_tier(b) >= 2 for b in targets_b):
                ready = wave
    return seen_a, seen_b, ready, statistics.mean(newfam)


def pct(x):
    return f"{100 * x:5.1f}%"


def main_1117():
    print(f"\n######## 2026-11-17 set odds (Q-142) and 2-partner fusion (Q-141), seed={SEED} trials={TRIALS2}")
    pools = {"today": SCALES["today"], "3x": SCALES["3x"]}

    def run_mut(cfg, sc, mode):
        rng = random.Random(SEED)
        on = [sim_mut2(cfg, sc, rng, True, mode) for _ in range(TRIALS2)]
        off = [sim_mut2(cfg, sc, rng, False, mode) for _ in range(TRIALS2)]
        ch = [sim_mut2(cfg, sc, rng, False, mode, choose_at_start=True) for _ in range(TRIALS2)]
        f = lambda rs, i: sum(r[i] for r in rs) / len(rs)
        ratio = lambda rs, a, b: sum(r[a] for r in rs) / max(1, sum(r[b] for r in rs))
        return (f(on, 0), f(on, 1), f(off, 0), f(off, 1), ratio(on, 5, 6), ratio(on, 7, 8), f(on, 3), f(on, 4),
                f(ch, 0))

    def row(pname, label, r):
        print(f"{pname:6} {label:34} | {pct(r[0]):>7} {pct(r[1]):>7} {pct(r[2]):>7} {pct(r[3]):>7} {pct(r[8]):>7} |"
              f" {pct(r[4]):>7} {pct(r[5]):>6} {pct(r[6]):>6} {r[7]:6.2f}")

    hdr = (f"{'pool':6} {'config':34} | {'on<w12':>7} {'onEnd':>7} {'off<w12':>7} {'offEnd':>7} {'offCh12':>7} |"
           f" {'onOpTgt':>7} {'onOp2+':>6} {'onMono':>6} {'newStr':>6}")
    print("on/off = target strain is / isn't the character's lean; off = committed blind before any offer (the\n"
          "2026-11-16 metric); offCh12 = off-lean strain chosen at the starting implant pick; onOpTgt / onOp2+ =\n"
          "on-lean, while the set is open: share of offer cards in the strain / offers with >= 2 of its cards;\n"
          "onMono = on-lean offers whose 3 cards are one strain; newStr = unowned strains per offer")
    print("\n-- Q-142 repeats check (shipped mutationOffers): set-count rule")
    print(hdr)
    for pname, sc in pools.items():
        for mode, label in (("full", "repeats count fully (shipped)"), ("once", "repeats count once (a)"),
                            ("b", "3-set needs >= 2 distinct (b)")):
            row(pname, label, run_mut(SHIPPED_MUT, sc, mode))

    print("\n-- mutationOffers sweep (repeats count fully)")
    print(hdr)
    sweep = [("pre-Q-140 (owned 1, pity 0)", dict(owned=1.0, pity=0))]
    for pity in (3, 2):
        for owned in (2.0, 2.5, 3.0, 4.0):
            sweep.append((f"owned {owned:g}, pity {pity}" + ("  (shipped)" if (owned, pity) == (2.0, 3) else ""),
                          dict(owned=owned, pity=pity)))
    sweep += [("owned 3, pity 1", dict(owned=3.0, pity=1)),
              ("lean 1.5, owned 2, pity 3", dict(lean=1.5)),
              ("lean 1.5, owned 3, pity 2", dict(lean=1.5, owned=3.0, pity=2))]
    for pname, sc in pools.items():
        for label, over in sweep:
            row(pname, label, run_mut(dict(SHIPPED_MUT, **over), sc, "full"))

    print("\n-- Q-141 fusion (shipped Q-140 shop: share 0.33 x1-4, explore if none new, pity 3 breaks)")
    print("starter = chase a recipe of the starter weapon A; any = any recipe between held weapons (4 slots)")
    print(f"{'pool / recipes':32} {'shop':12} | {'AB<w12':>6} | {'starter med':>11} {'<w12':>6} {'end':>6} |"
          f" {'any med':>7} {'<w12':>6} {'end':>6} | {'newFam':>6}")
    shops = [("today 13w, 6 recipes", SCALES["today"], (0.40,)),
             ("3x 40w, 18 recipes (~1 partner)", SCALES["3x"], ()),
             ("3x 40w, 40 recipes (2 partners)", SCALE_Q141, (0.40, 0.45)),
             ("30w, 14 recipes (~1 partner)", SCALE_30, ()),
             ("30w, 30 recipes (2 partners)", SCALE_30_Q141, (0.40,))]

    def fmt(ready):
        med = statistics.median(ready)
        return (f"{('w' + str(int(med))) if med < 99 else 'never':>7} {pct(sum(1 for r in ready if r <= 12) / TRIALS2):>6}"
                f" {pct(sum(1 for r in ready if r < 99) / TRIALS2):>6}")

    for sname, sc, shares in shops:
        variants = [("uniform", dict(affinity=False, explore=False, pity=0)), ("Q-140", {})]
        variants += [(f"Q-140 sh{x:.2f}", dict(share=x)) for x in shares]
        for shop, kw in variants:
            out = {}
            for pol in ("starter", "any"):
                rng = random.Random(SEED)
                out[pol] = [sim_shop2(sc, rng, policy=pol, **kw) for _ in range(TRIALS2)]
            s0 = out["starter"]
            ab12 = sum(1 for a, b, r, e in s0 if a is not None and b is not None and max(a, b) <= 11) / TRIALS2
            rd = {pol: [r + 1 if r is not None else 99 for a, b, r, e in out[pol]] for pol in out}
            print(f"{sname:32} {shop:12} | {pct(ab12):>6} | {fmt(rd['starter']):>25} | {fmt(rd['any'])} |"
                  f" {statistics.mean(x[3] for x in s0):6.2f}")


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
    section = sys.argv[sys.argv.index("--section") + 1] if "--section" in sys.argv else "all"
    if section in ("all", "1117"):
        main_1117()
    if section in ("all", "1116"):
        print("\n######## 2026-11-16 rule comparison (simplified rules, kept for the record)")
        main()
