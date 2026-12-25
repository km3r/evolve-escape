# Weapon: Cryo Grenade

Status: Proposed · Owner: combat-designer · Last updated: 2026-11-24

Units: world units (1 u = 1 m); frames at 60 fps (`combat-and-controls.md`). Numbers are proposals `(tune)`; data holds the real values (ADR-0003). Slate row #7 (`weapons.md`).

## Pitch
Arc a canister of liquid nitrogen over the barricade and drop it right in the middle of the pack.

## Identity
| Field | Value |
|---|---|
| Fire mode | aimed (right stick / RT focus / LMB held). Falls back to auto when idle |
| Targeting rule | aim **point** (direction + distance), with pad aim assist. **Fallback:** `nearest` enemy in range, on screen **and in line of sight** |
| Role | crowd control: area chill that sets up Shatter and Thermal shock |
| Tags | `mode:aimed` · `family:firearm` · `delivery:projectile` · `delivery:area` (both real: it travels, and its damaging hit is a burst; `interactions.md` §1) · `element:cryo` · `tier:1`–`tier:4` |
| Unique effects | **lob over cover**; **flash-freeze core** (extra chill at the centre) |
| Power band | flat: its value is control and reaction setup |
| Display (Q-067) | held; points where you aim |

## Behavior (aim states)
Lob: a fixed **30 f flight** at any distance, arc apex 2.5 u, **ignores cover in flight**. On landing: a burst of radius *r* that hits every enemy inside once. Cycle 66 f (≈0.9/s).

| State | Does |
|---|---|
| **Aiming** | Lands at the aim point. Pad: stick deflection 0.25 → 1.0 maps to 3 → 9 u. Aim assist (Default ±8°) snaps the landing onto the enemy nearest the aim line in the cone. KBM: the cursor point, clamped to 3–9 u. **Core bonus active** |
| **Grace** (12 f) | Same, using the last aim offset (relative to the player) |
| **Focus** (RT held) | Same, at the last offset: keeps lobbing onto a choke |
| **Fallback** | One throw every 147 f (−55% rate) at the nearest enemy's current spot (no lead). **Only targets in line of sight**, so it can't lob over cover. **No core bonus** |

**Plain shot vs hand shot** (Q-165 (b), 2026-11-24; `weapons.md`): the sight rule is data, `delivery/lob` `fallbackNeedsSight` (default true). **Not built yet:** the build's fallback lobs at the nearest enemy with no sight test, so it lobs over cover idle (Issue 23). The core is already hand-only. Live cue: the lob arc + landing ring + faint core ring.

**State changes mid-cycle** (G08, `combat-and-controls.md`): the remaining cooldown rescales by the rate ratio (fallback → by hand × 0.45; by hand → fallback ÷ 0.45), so a throw after fallback never waits out the 147 f and toggling gains nothing. A grenade already in flight lands as thrown (aimed core or not).

- **Flash-freeze core** (aimed only): enemies within the inner radius *r*core get a **stack bonus**: a conditional `statusStacks` +1 (aimed and inside *r*core), clamped to `maxStacks`. It is **not** an apply-status effect (an explicit chill apply on a Cryo hit fails the §4.3 lint).
- **Landing marker:** a dashed **owner-color** ring the size of the burst, shown for the full 30 f flight. Friendly zone language only (never the hostile hazard-stripe edge).
- Enemies don't react to the marker (no dodge AI).

## Base numbers (tier 1)
| Stat | Range | Why |
|---|---|---|
| Damage (burst) | 20–26 | single target ≈ 0.8–1.0× the SMG: the area is the payoff |
| Burst radius *r* | 2.0–2.5 u | about one Crawler clump |
| Core radius *r*core | 0.8–1.0 u | rewards a centred throw |
| Chill per hit | `statusStacks` 1, `statusEvery` 1 (data); core stack bonus +1 when aimed | |
| Rate | 0.9/s aimed (66 f); 0.41/s fallback (147 f) | |
| Range | 3–9 u (mid band) | the 3 u minimum stops it from bursting on your own feet |
| Proc coefficient | 0.5 | area hits several targets |
| Tier scaling | damage ×1.0 / 1.5 / 2.2 / 3.0 (T1–T4); rate flat; radius ×1.0 / 1.0 / 1.04 / 1.08 | shared tier curve (`weapons.md`). Radius is a count scaler: ×1.08 radius ≈ ×1.17 area, so a dense pack at T4 ≈ 3.5× T1 (≤ 3.6) |

eDPS (balance): 0.86× single, ≈ 2.2× vs 2.5 enemies aimed; fallback 0.39× single, ≈ 0.95× vs a pack. Measured **per wave** (`weapons.md` guard); control comes on top.

**Element status:** chill is implicit (`interactions.md` §4.3); fallback throws apply it too. Freeze at `freezeAt` 5 with a re-freeze lockout (§4.4).

## Upgrade hooks
- Scales with: Damage %, firearm damage, Cryo bonuses, area size (`delivery:area`), attack speed, crit (each enemy in the burst rolls on its own, assumption).
- Catches mutations on `mode:aimed`, `family:firearm`, `delivery:projectile`, `delivery:area`, `element:cryo`. Cryo strain (longer freezes, frozen +25% vulnerability) fits it.
- **Slice recipe:** Cattle Prod + Cryo Grenade → **Shatter Baton** (hybrid; aimed slam triggers Shatter in an area; `progression.md`).
- Characters: **Cryo Failure** gives +1 chill per Cryo application (native Cryo counts), so 2 stacks per hit, 3 in the core. Bulwark gathers the pack to throw into.

## Co-op
| Players | Notes |
|---|---|
| 1 | Self-setup: chill a pack, then finish it with autos. Shatter needs a Shock weapon |
| 2 | The classic cross-player combo: you chill, the partner's Cattle Prod or Tesla Coil Shatters. The triggering player gets the credit and `on-reaction` |
| 3 | Thermal teammates (Flare Pistol, Incinerator) consume your chill with Thermal shock, which competes with Shatter for the same stacks. Talk it over |
| 4 | Up to 4 landing rings in a melee crowd. Owner color tells them apart. Overlapping bursts all add chill to the same shared slot |

- **Kill credit:** the burst's owner. A grenade in flight when its owner goes out still lands and credits them.
- **Out:** no new throws. Grenades already in flight resolve.
- **Camera:** at the hard wall a grenade can land off screen (projectiles aren't wall-bound). Fallback picks on-screen targets only. The KBM cursor is clamped to the screen.
- **Friendly fire (Ascension 7 only):** the burst hits allies inside *r* (assumption: damage share only, no chill on players).

## Feel
- No hit-stop (area hit; hit-stop is kept for heavy single aimed hits and reactions). Shake 0.05 trauma per burst. Recoil 0.05 u.
- A thunk on throw, a glass-crack "hiss" burst on landing, and frost settling on the hit meshes (chill status look: art).

## Readability
- Canister in flight: a **long crystal shard** silhouette in cryo core color with an owner-color trail. Burst: radiating shards.
- Landing marker: dashed owner-color ring (friendly). The core is shown as a faint inner ring.

## Worst combo
**Cryo Failure + aimed core + a Shock partner.** 1 base + 1 core + 1 Cryo Failure = **3 chill stacks per throw** on the core, so two throws reach `freezeAt` 5 (without Cryo Failure: 3 core throws, 5 edge throws). A partner's Tesla Coil then Shatters the area. Add a Cryo Mine Layer and you can chill a whole lane.
- **Limits:** the global re-freeze lockout (§4.4) caps freeze uptime ≤ 50% and blocks Shatter during lockout; stack cap 5; Shatter consumes; 0.5 s per-type cooldown per target; about 1 throw per second; elites freeze for ×0.5; bosses never freeze (Frosted).
- **Area mutations:** with `delivery:area`, radius bonuses scale the burst quadratically in packs. Balance suggests a radius-bonus cap of about +50% (assumption; systems/progression own the cap).

## Open / TBD
- `(prototype)` Stick magnitude → distance vs fixed max distance with aim-assist snap. Smallest test: aim bench with a wall, Crawler packs behind it, both mappings, 5 testers.
- Relative vs world-anchored focus offset `(prototype)`.

## Review notes

### 2026-11-03 balance-analyst (M1 batch check)
- **Plausible:** 0.86× single, ≈2.2× vs 2.5 enemies aimed; fallback 0.39× single / ≈0.95× vs a pack. Control on top.
- Freeze threshold: recommend **5** (= stack cap), not 4. Without Cryo Failure the core then needs 3 throws; with it, 2 either way. So the character's +1 is a bonus, not the whole plan.
- With `delivery:area` added, area mutations scale the burst quadratically in packs. Suggest a radius-bonus cap around +50% (assumption). (report: `docs/balance/2026-11-03-m1-slice-sanity.md`)

### 2026-11-03 systems-designer (registration, `interactions.md` §1, §4.4, §9)
- **Registration: Cryo Grenade gets `delivery:area`** (second delivery allowed on base weapons when both are real: it travels and its damaging hit is a burst). Combat to update slate row #7.
- **Core +1 is a conditional `statusStacks` +1** (aimed and inside *r*core), not an explicit `verb/apply-status`: an explicit chill apply on a Cryo hit fails the §4.3 lint.
- Freeze threshold set in §4.4: `freezeAt` 5 (range 4–5), plus a global re-freeze lockout (the "missing guard" in Worst combo).

### 2026-11-03 qa-lead (M1 batch check)
- Edge: core stack clamp (TP-m1-88); lands off screen at the wall.
- Co-op: Thermal shock vs Shatter compete for chill (G01).
- Tools: `spawn … at`.

**Revision 2026-11-04:** `delivery:area` confirmed (slate row #7 updated); core +1 is a conditional `statusStacks` stack bonus, not an apply-status; tier ×1.5–1.7/2.2–2.6/3.2–3.8 → shared ×1.0/1.5/2.2/3.0, rate flat; radius +0.15 u/tier → ×1.0/1.0/1.04/1.08 (+0.15/tier gave ≈4.3× T1 in a dense pack at T4); eDPS replaced with balance's numbers; freeze assumption 4 → `freezeAt` 5 + lockout (§4.4); "pending" removed; radius-bonus cap noted for systems. Left open: G08.
**Revision 2026-11-04 (gaps):** applied QA gap decision G08: cooldown rescale on aim-state changes.
