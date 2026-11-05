"""M1 Issue 25 balance model (docs/balance/2026-11-04-m1-playtest.md).

Python 3 standard library only. Deterministic: SEED below. Run from anywhere:
    python docs/balance/tools/m1_playtest_model.py
Numbers are copied from game/content/base (content B827B8E5FBD2AD43, main @ f944f65); edit the
constants if the data changes. Sections: aim vs fallback, fallback target lock (Monte Carlo),
weapon eDPS, TTK, dash escapes, Overclocked heat.
"""
import math
import random

SEED = 20261104
TICK = 60

# ---------------------------------------------------------------- data (copied from content)
FALLBACK = 0.45            # registries/combat.json aimFallbackRate
SMG = 4 * 6                # T1 reference auto: 24 paper DPS
TIER = [1.0, 1.5, 2.2, 3.0]  # combat.json tierDamage (no weapon overrides it)
BURN_FRAC, BURN_CAP, BURN_DUR = 0.10, 5, 3.0
COR_FRAC, COR_CAP, COR_DUR = 0.04, 5, 4.0
MARK = 0.20
ARMOR_K = 15.0


def armor_factor(a):
    return 1.0 if a <= 0 else 1.0 - a / (a + ARMOR_K)


def dot_stacks(hits_per_s, dur, cap):
    return min(cap, hits_per_s * dur)


# ---------------------------------------------------------------- 1. aimed: by hand vs fallback
def aimed_rows():
    rows = []
    # name, by-hand eDPS(h), fallback eDPS
    def railgun(h):
        return 45 * 1.05 * h
    def flare(h):
        rate = 2 * h
        return (15 * rate + dot_stacks(rate, BURN_DUR, BURN_CAP) * 1.5) * (1 + MARK)
    def grenade(h):
        return 23 * 0.9 * h
    def incin(h):
        rate = 10 * h
        return 2.7 * rate + dot_stacks(rate, BURN_DUR, BURN_CAP) * 0.27
    def acid(h, pools=0.0):
        rate = 10 * h
        return 2.7 * rate + dot_stacks(rate, COR_DUR, COR_CAP) * 0.108 + pools
    fb = {
        "Railgun": 45 * 1 * FALLBACK,
        "Flare Pistol": 15 * 2 * FALLBACK + dot_stacks(2 * FALLBACK, BURN_DUR, BURN_CAP) * 1.5,
        "Cryo Grenade": 23 * 0.9 * FALLBACK,
        "Incinerator": 2.7 * 10 * FALLBACK + dot_stacks(10 * FALLBACK, BURN_DUR, BURN_CAP) * 0.27,
        "Acid Sprayer": 2.7 * 10 * FALLBACK + dot_stacks(10 * FALLBACK, COR_DUR, COR_CAP) * 0.108,
    }
    fns = {"Railgun": railgun, "Flare Pistol": flare, "Cryo Grenade": grenade,
           "Incinerator": incin, "Acid Sprayer": acid}
    for n, f in fns.items():
        lo, med, hi = f(0.40), f(0.65), f(0.90)
        # break-even h: by hand == fallback (bisection)
        a, b = 0.0, 1.0
        for _ in range(60):
            m = (a + b) / 2
            a, b = (m, b) if f(m) < fb[n] else (a, m)
        rows.append((n, f(1.0) / SMG, lo / SMG, med / SMG, hi / SMG, fb[n] / SMG, a))
    return rows


# ---------------------------------------------------------------- 2. fallback target lock (Monte Carlo)
ENEMIES = [  # weight, hp (armor folded in), speed, radius, keep-range (min, max) or None
    (10, 20, 3.0, 0.40, None),          # crawler
    (3, 36, 3.5, 0.45, None),           # lunger
    (3, 32, 2.7, 0.45, (5.0, 8.5)),     # guard
    (2, 50, 2.1, 0.60, None),           # bloater
    (1, 200 / armor_factor(5), 2.2, 0.80, None),  # brute
]
WEAPONS = {  # dmg, fallback rate, range, kind, projectile speed, burst radius
    "Flare (proj 18 u/s)": (15, 2 * FALLBACK, 12, "proj", 18, 0),
    "Railgun (beam)": (45, 1 * FALLBACK, 15, "beam", 0, 0),
    "Cryo Grenade (lob 14 u/s)": (23, 0.9 * FALLBACK, 9, "lob", 14, 2.2),
}
PLAYER_R, ALIVE, SECONDS, RUNS = 0.5, 10, 60, 12


def mc_fallback(weapon, policy, still, rng):
    dmg, rate, rng_w, kind, spd, burst = WEAPONS[weapon]
    wsum = sum(e[0] for e in ENEMIES)

    def spawn(px, py):
        r = rng.random() * wsum
        for t in ENEMIES:
            r -= t[0]
            if r <= 0:
                break
        a = rng.random() * math.tau
        d = 9 + rng.random() * 3
        return {"x": px + math.cos(a) * d, "y": py + math.sin(a) * d, "hp": t[1], "t": t, "cd": 0.0}

    px = py = 0.0
    ang = 0.0
    if not still:
        px = 5.0
    foes = [spawn(px, py) for _ in range(ALIVE)]
    shots = []  # projectiles / lobs
    cool = 0.0
    target = None
    last_dir = None
    m = {"fired": 0.0, "useful": 0.0, "kills": 0, "contacts": 0, "turn": 0.0, "nshots": 0, "switch": 0}
    dt = 1.0 / TICK
    for tick in range(SECONDS * TICK):
        if not still:  # strafe a circle of radius 5 at 6 u/s
            ang += 6 / 5 * dt
            px, py = 5 * math.cos(ang), 5 * math.sin(ang)
        for e in foes:
            dx, dy = px - e["x"], py - e["y"]
            d = math.hypot(dx, dy) or 1e-6
            kr = e["t"][4]
            stop = e["t"][3] + PLAYER_R
            want = 1 if kr is None or d > kr[1] else (-1 if d < kr[0] else 0)
            if kr is None and d <= stop:
                want = 0
                e["cd"] -= dt
                if e["cd"] <= 0:
                    m["contacts"] += 1
                    e["cd"] = 0.5
            step = e["t"][2] * dt * want
            e["x"] += dx / d * step
            e["y"] += dy / d * step
        # weapon
        cool -= 1
        if cool <= 0:
            live = [e for e in foes if e["hp"] > 0 and math.hypot(e["x"] - px, e["y"] - py) <= rng_w]
            if live:
                nearest = min(live, key=lambda e: math.hypot(e["x"] - px, e["y"] - py))
                if policy == "nearest" or target is None or target not in live:
                    pick = nearest
                else:
                    pick = target
                if target is not None and pick is not target:
                    m["switch"] += 1
                target = pick
                tx, ty = pick["x"], pick["y"]
                if policy == "lock+lead" and kind != "beam":
                    # lead: intercept against the target's current chase velocity
                    dx, dy = px - pick["x"], py - pick["y"]
                    d = math.hypot(dx, dy) or 1e-6
                    v = pick["t"][2] if pick["t"][4] is None else 0
                    tflight = math.hypot(tx - px, ty - py) / spd
                    for _ in range(3):
                        tx = pick["x"] + dx / d * v * tflight
                        ty = pick["y"] + dy / d * v * tflight
                        tflight = math.hypot(tx - px, ty - py) / spd
                ddx, ddy = tx - px, ty - py
                dd = math.hypot(ddx, ddy) or 1e-6
                ux, uy = ddx / dd, ddy / dd
                if last_dir is not None:
                    c = max(-1, min(1, ux * last_dir[0] + uy * last_dir[1]))
                    m["turn"] += math.degrees(math.acos(c))
                last_dir = (ux, uy)
                m["nshots"] += 1
                m["fired"] += dmg
                if kind == "beam":
                    # first enemy on the line (width 0.4)
                    best, bt = None, 1e9
                    for e in foes:
                        if e["hp"] <= 0:
                            continue
                        ex, ey = e["x"] - px, e["y"] - py
                        along = ex * ux + ey * uy
                        if 0 < along <= rng_w and abs(ex * uy - ey * ux) <= 0.2 + e["t"][3] and along < bt:
                            best, bt = e, along
                    if best:
                        hit(best, dmg, m)
                elif kind == "proj":
                    shots.append({"x": px, "y": py, "vx": ux * spd, "vy": uy * spd, "life": rng_w / spd})
                else:
                    shots.append({"tx": tx, "ty": ty, "t": dd / spd, "lob": True})
                cool += TICK / rate
            else:
                cool = 0
        # projectiles
        for s in shots:
            if s.get("lob"):
                s["t"] -= dt
                if s["t"] <= 0:
                    for e in foes:
                        if e["hp"] > 0 and math.hypot(e["x"] - s["tx"], e["y"] - s["ty"]) <= burst + e["t"][3]:
                            hit(e, dmg, m)
                    s["dead"] = True
                continue
            s["x"] += s["vx"] * dt
            s["y"] += s["vy"] * dt
            s["life"] -= dt
            for e in foes:
                if e["hp"] > 0 and math.hypot(e["x"] - s["x"], e["y"] - s["y"]) <= e["t"][3] + 0.15:
                    hit(e, dmg, m)
                    s["dead"] = True
                    break
            if s["life"] <= 0:
                s["dead"] = True
        shots = [s for s in shots if not s.get("dead")]
        for i, e in enumerate(foes):
            if e["hp"] <= 0:
                m["kills"] += 1
                foes[i] = spawn(px, py)
    return m


def hit(e, dmg, m):
    m["useful"] += min(dmg, e["hp"])
    e["hp"] -= dmg


def lock_table():
    out = []
    for w in WEAPONS:
        for still in (False, True):
            res = {}
            for pol in ("nearest", "lock", "lock+lead"):
                if pol == "lock+lead" and WEAPONS[w][3] == "beam":
                    continue
                rng = random.Random(SEED)
                acc = {}
                for _ in range(RUNS):
                    r = mc_fallback(w, pol, still, rng)
                    for k, v in r.items():
                        acc[k] = acc.get(k, 0) + v
                res[pol] = acc
            base = res["nearest"]["useful"]
            for pol, a in res.items():
                out.append((w, "still" if still else "strafe", pol,
                            a["useful"] / a["fired"], a["useful"] / base,
                            a["kills"] / (RUNS * SECONDS), a["contacts"] / (RUNS * SECONDS),
                            a["turn"] / max(1, a["nshots"]), a["switch"] / max(1, a["nshots"])))
    return out


# ---------------------------------------------------------------- 3. weapon eDPS at T1 (x SMG)
def weapon_rows():
    burn = lambda d, rate: dot_stacks(rate, BURN_DUR, BURN_CAP) * d * BURN_FRAC
    cor = lambda d, rate: dot_stacks(rate, COR_DUR, COR_CAP) * d * COR_FRAC
    # name, mode, single paper DPS (hand-aimed where aimed, h=1), pack DPS (assumption in note), note
    rows = [
        ("Security SMG", "auto", 24, 24, "single target"),
        ("Attack Drone", "auto", 5 * 3.75, 5 * 3.75, "single target"),
        ("Cattle Prod", "auto", 11 * 2.2, 11 * 2.2 * 1.4, "jolt chain 40% x1 jump"),
        ("Bone Saw", "auto", 8 * 2, 8 * 2 * 3, "3 enemies in the band"),
        ("Tesla Coil", "auto", 6 * 2, 6 * 2 * 3, "3 arcs"),
        ("Spore Pod (spec: 1 cloud ticks)", "auto", 4.5 * 0.7 + 9, 4.5 * 0.7 + 3 * 9, "3 foes, 1 cloud each"),
        ("Spore Pod (code: clouds stack)", "auto", 4.5 * 0.7 + 2.59 * 9, 4.5 * 0.7 + 3 * 2.0 * 9, "static foe in 2.6 clouds; pack 3 x 2"),
        ("Cryo Mine Layer", "auto", 14 * 0.7, 14 * 0.7 * 2, "2 per burst r 1.6"),
        ("Railgun", "aimed", 45 * 1.05, 45 * 1.05 * 3, "charged lane of 3"),
        ("Flare Pistol", "aimed", (30 + burn(15, 2)) * 1.2, (30 + burn(15, 2)) * 1.2, "mark x1.2 + burn"),
        ("Cryo Grenade", "aimed", 23 * 0.9, 23 * 0.9 * 3, "3 in r 2.2"),
        ("Incinerator", "aimed", 27 + burn(2.7, 10), 3 * (27 + burn(2.7, 10)), "3 targets"),
        ("Acid Sprayer", "aimed", 27 + cor(2.7, 10), 2 * (27 + cor(2.7, 10)) + 2 * 5 * 0.5, "2 targets + 1 pool (spec) half-uptime"),
    ]
    return rows


# ---------------------------------------------------------------- 4. TTK (s) vs each character's T1 start weapon
FOES = [  # name, hp, armor
    ("Crawler", 20, 0), ("Sniper drone", 30, 0), ("Guard", 32, 0), ("Lunger", 36, 0),
    ("Bloater", 50, 0), ("Shield projector", 60, 0), ("Sentry", 100, 5), ("Brute", 200, 5)]


def ttk_shots(hp, armor, dmg, interval, p_hit, rng, burn_frac=0.0, mark=0.0, trials=400):
    """Mean seconds from the first shot to the kill; each shot lands with p_hit. Burn: snapshot stacks."""
    af = armor_factor(armor)
    total = 0.0
    for _ in range(trials):
        h = hp
        t = 0.0
        stacks = []  # expiry times
        marked = False
        next_shot = 0.0
        while h > 0:
            # advance to next event at 0.1 s burn ticks or next shot
            if burn_frac > 0 and stacks:
                nt = min(next_shot, math.floor(t * 10 + 1e-9) / 10 + 0.1)
            else:
                nt = next_shot
            if burn_frac > 0 and stacks and nt < next_shot - 1e-9:
                t = nt
                stacks = [s for s in stacks if s > t]
                h -= len(stacks) * dmg * burn_frac * 0.1 * af * (1 + (mark if marked else 0))
                continue
            t = next_shot
            next_shot += interval
            if rng.random() < p_hit:
                h -= dmg * af * (1 + (mark if marked else 0))
                if mark:
                    marked = True
                if burn_frac > 0:
                    stacks = [s for s in stacks if s > t]
                    if len(stacks) >= BURN_CAP:
                        stacks.pop(0)
                    stacks.append(t + BURN_DUR)
        total += t
    return total / trials


def ttk_table(rng, hp_mult=1.0, armor_add=0.0, armor_cap=None):
    rows = []
    for n, hp, a in FOES:
        hp2 = hp * hp_mult
        a2 = a + armor_add
        if armor_cap is not None:
            a2 = min(a2, armor_cap)
        r = [n]
        r.append(ttk_shots(hp2, a2, 4, 1 / 6, 1.0, rng))                 # Baseline SMG
        r.append(ttk_shots(hp2, a2, 8, 0.5, 1.0, rng))                   # Bulwark Bone Saw (in band)
        r.append(ttk_shots(hp2, a2, 4 * 0.88, 1 / 6, 1.0, rng))          # Cryo Failure SMG -12%
        r.append(ttk_shots(hp2, a2, 15, 0.5, 0.65, rng, BURN_FRAC, MARK))  # Overclocked Flare h 0.65, heat 0
        r.append(ttk_shots(hp2, a2, 15, 1 / 0.9, 1.0, rng, BURN_FRAC, 0.0))  # Flare fallback
        rows.append(r)
    return rows


# ---------------------------------------------------------------- 5. dash escapes
def dash_rows():
    react = 15  # frames, visual reaction (assumption, ~250 ms)
    walk = 6.0 / TICK  # u per frame
    threats = [  # name, worst-case exit distance (u), frames from cue to hit
        ("Brute sweep (r 3, 120 deg)", 1.89, 42),
        ("Lunger lunge (5 x 0.9)", 0.95, 36),
        ("Bloater burst r 2.5 (from contact 1.2)", 1.80, 30),
        ("Bloater burst r 2.5 (dies point-blank 1.1)", 1.90, 30),
        ("Explosive elite r 2.5/3.0 (point-blank)", 2.04, 30),
        ("Explosive elite r 3.0, enemy dies on you (0.5)", 3.00, 30),
        ("Sniper shot, after lock (12 f)", 0.675, 12),
        ("Sniper shot, lock 20 f", 0.675, 20),
        ("Sniper shot, lock 24 f", 0.675, 24),
    ]
    dashes = [("3 u/10 f", 3.0, 10), ("3.5 u/9 f", 3.5, 9), ("4 u/8 f", 4.0, 8), ("4.5 u/8 f", 4.5, 8)]
    rows = []
    for n, need, window in threats:
        walk_slack = window - react - need / walk
        r = [n, need, window, walk_slack]
        for _, dist, frames in dashes:
            slack = window - react - need / (dist / frames)
            r.append((dist - need, slack))
        rows.append(r)
    return dashes, rows


# ---------------------------------------------------------------- 6. Overclocked heat
HEAT = dict(per_ws=0.03, bonus=0.5, full=0.9, warn=0.8, warn_min=30, vent=42, after=0.3, lock=300, cap=0.9, shed=0.06)


def heat_sim(n_weapons, rate_scale=1.0, dash_every=None, seconds=45):
    """Continuous fire from heat 0. Returns (first vent s, vent share, mean rate multiplier vs Baseline)."""
    g, latched, warn_start, active, lockout = 0.0, False, -1, 0, 0
    first = None
    last_dash = -10 ** 9
    vent_ticks = 0
    rate_sum = 0.0
    for t in range(seconds * TICK):
        if active > 0:
            active -= 1
            vent_ticks += 1
            if active == 0:
                g, lockout, latched, warn_start = HEAT["after"], HEAT["lock"], False, -1
            continue
        if lockout > 0:
            lockout -= 1
        b = HEAT["bonus"] * min(1.0, g / HEAT["full"])
        rate_sum += 1 + b
        g += n_weapons * HEAT["per_ws"] * rate_scale * (1 + b) / TICK
        if dash_every and t - last_dash >= dash_every and g >= 0.85:
            g = max(0.0, g - HEAT["shed"])
            last_dash = t
        g = min(g, HEAT["cap"] if lockout > 0 else 1.0)
        if not latched and g >= 1.0:
            latched = True
        if (latched or g >= HEAT["warn"]) and warn_start < 0:
            warn_start = t
        elif not (latched or g >= HEAT["warn"]):
            warn_start = -1
        if latched and t - warn_start >= HEAT["warn_min"]:
            active = HEAT["vent"]
            if first is None:
                first = t / TICK
    total = seconds * TICK
    return first, vent_ticks / total, rate_sum / total


# ---------------------------------------------------------------- print
def main():
    print(f"seed {SEED}\n")
    print("## Aimed: by hand vs fallback (x SMG 24 DPS, single target)")
    print("| Weapon | h=1 | h=.40 | h=.65 | h=.90 | Fallback | Break-even h |")
    print("|---|---|---|---|---|---|---|")
    for r in aimed_rows():
        print(f"| {r[0]} | {r[1]:.2f} | {r[2]:.2f} | {r[3]:.2f} | {r[4]:.2f} | {r[5]:.2f} | {r[6]:.2f} |")

    print("\n## Fallback target lock (Monte Carlo)")
    print("| Weapon | Player | Policy | Useful dmg per shot dmg | Useful vs nearest | Kills/s | Contacts/s | Aim jump deg/shot | Switch/shot |")
    print("|---|---|---|---|---|---|---|---|---|")
    for r in lock_table():
        print(f"| {r[0]} | {r[1]} | {r[2]} | {r[3]:.2f} | {r[4]:.2f} | {r[5]:.2f} | {r[6]:.2f} | {r[7]:.0f} | {r[8]:.2f} |")

    print("\n## T1 weapon eDPS (x SMG)")
    print("| Weapon | Mode | Single | Pack | Pack note | T4 single (shared curve) |")
    print("|---|---|---|---|---|---|")
    for n, mode, s, p, note in weapon_rows():
        print(f"| {n} | {mode} | {s / SMG:.2f} | {p / SMG:.2f} | {note} | {s * TIER[3] / SMG:.2f} |")

    rng = random.Random(SEED)
    for label, kw in (("1P", {}), ("4P (HP x1.3)", {"hp_mult": 1.3}),
                      ("Elite 1P (HP x2.25)", {"hp_mult": 2.25}),
                      ("Armored elite 1P (HP x2.25, +8 armor cap 15)", {"hp_mult": 2.25, "armor_add": 8, "armor_cap": 15})):
        print(f"\n## TTK s, {label}")
        print("| Enemy | Baseline SMG | Bulwark Saw | Cryo F. SMG | Overcl. Flare h.65 | Flare fallback |")
        print("|---|---|---|---|---|---|")
        for r in ttk_table(rng, **kw):
            print("| " + r[0] + " | " + " | ".join(f"{x:.1f}" for x in r[1:]) + " |")

    dashes, rows = dash_rows()
    print("\n## Dash escapes: walk = slack frames after a 15 f reaction; dash = spare distance u / slack frames")
    print("| Threat | Exit u | Window f | Walk | " + " | ".join(d[0] for d in dashes) + " |")
    print("|---|---|---|---|" + "---|" * len(dashes))
    for r in rows:
        cells = [f"{m:+.1f} u / {sl:.0f} f" for m, sl in r[4:]]
        print(f"| {r[0]} | {r[1]:.2f} | {r[2]} | {r[3]:.0f} | " + " | ".join(cells) + " |")

    print("\n## Overclocked heat, 45 s of continuous fire from 0")
    print("| Case | First vent s | Vent share | Mean rate x Baseline |")
    print("|---|---|---|---|")
    for label, n, scale, dash in (("1 weapon", 1, 1.0, None), ("1 weapon + dash at heat >= 85%", 1, 1.0, 90),
                                  ("Flare on fallback only", 1, FALLBACK, None),
                                  ("2 weapons", 2, 1.0, None), ("2 weapons + dash at heat >= 85%", 2, 1.0, 90),
                                  ("4 weapons", 4, 1.0, None), ("4 weapons + dash at heat >= 85%", 4, 1.0, 90)):
        f, v, m = heat_sim(n, scale, dash)
        print(f"| {label} | {'none' if f is None else f'{f:.1f}'} | {v * 100:.0f}% | {m:.2f} |")
    # steady state (long run)
    print("\nSteady state (600 s):")
    for label, n, dash in (("1 weapon", 1, None), ("2 weapons", 2, None), ("4 weapons", 4, None), ("1 weapon + dash at heat >= 85%", 1, 90)):
        f, v, m = heat_sim(n, 1.0, dash, seconds=600)
        print(f"- {label}: vent share {v * 100:.1f}%, mean rate x{m:.2f}")


if __name__ == "__main__":
    main()
