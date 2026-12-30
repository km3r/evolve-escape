# Weapon: Cryo Mine Layer

Status: Proposed · Owner: combat-designer · Last updated: 2026-11-04

Units: 1 unit = 1 m; frames at 60 fps (`combat-and-controls.md`). All numbers are proposals `(tune)`; values go in data (ADR-0003).

## Pitch
A coolant-mine dispenser that seeds the path of incoming enemies, so the pack that chases you runs into a freezing burst.

## Identity
| Field | Value |
|---|---|
| Fire mode | auto. The dispenser orbits the character (Q-067) and tosses mines from its orbit slot |
| Targeting rule | `nearest` enemy in range, with a **lead point** (data `leadDistance`): the mine lands ahead of the target along its movement heading |
| Role | control (chill/freeze) + burst on chokepoints |
| Tags | `mode:auto` `family:tech` `delivery:deployable` `element:cryo` `tier:1`–`4` |
| Tier range | 1–4 |
| Power band | strong while kiting, weak while standing still against ranged enemies |

## Behavior
| Step | Frames | Detail |
|---|---|---|
| Cooldown | 90 (range 75–105) | needs an enemy in range; otherwise it waits (no idle mines) |
| Toss | 20 | lob to the lead point: target position + heading × 1.5 units. Keeps ≥1.5 units from your other mines (shifts along the heading) `(assumption)` |
| Arm | 30 | arming blink; can't trigger yet |
| Trigger | enemy within 0.8 units | players never trigger it. Mines don't mark flow-field cells, so enemies don't path around them |
| Fuse | 6 | then a burst, radius 2.0–2.5: damage + chill to every enemy inside. **Triggers once** |
| Lifetime | 900 (15 s) or wave end | then fizzles (no burst) |
| **Cap** | data `deployableCap` **4 per copy** (default rule is 2) and **8 per player** across all sources (`interactions.md` §5.6) | at either cap, the player's oldest mine runs `atCap: detonate`: it bursts in place (a root event) |

## Base numbers (tier 1)
| Stat | Range | Why |
|---|---|---|
| Burst damage | 12–16 | ≈ 8–10 DPS per enemy if every mine triggers; ×2–4 enemies per burst ≈ SMG-level per-wave eDPS, plus control |
| Status per burst | **2 chill stacks** (`statusStacks` 2, `statusEvery` 1) | with `freezeAt` 5, 3 mines freeze a Crawler line alone, 2 with Cryo Failure |
| Rate | 0.57–0.8 mines/s | |
| Range | 7 (mid), for placement | |
| Proc coefficient | **0.8** per burst hit (a deployable's own attack is a root event, §3) | rare, chunky hits |
| Tier scaling | damage ×1.0 / 1.5 / 2.2 / 3.0 (T1–T4); cadence flat; burst radius ×1.0 / 1.0 / 1.04 / 1.08 | shared tier curve (`weapons.md`). Radius is a count scaler: ≈ ×1.17 area at T4, so a dense pack ≈ 3.5× T1. Cap stays 4 at every tier |

**Element status:** chill is implicit (`interactions.md` §4.3), carried from the weapon. Freeze at `freezeAt` 5 with the global re-freeze lockout (§4.4).

**Owner stats and heat (§5.6):** bursts resolve through the owner's **live** stats at hit time; tag filters match this weapon's tags. Each mine **placed** is an Overclocked attack cycle (builds heat, no placements during a vent); bursts, including cap detonations, add none.

## Upgrade hooks
- **Recipe (Q-210, batch 2):** Frost Harpoon + Cryo Mine Layer → **Trapline**.
- **Recipe:** Flare Pistol + Cryo Mine Layer (draft, progression.md).
- Scales with tech damage, Damage %, attack speed (cooldown), area stats (burst radius), Cryo and `strain:cryo` (freeze +30% duration at 2; frozen take +25% at 3, vulnerability pool).
- Cryo Failure adds +1 chill stack per application (3 per burst) and +30% freeze.

## Co-op
| Players | Notes |
|---|---|
| 1 | kite in loops through your own minefield |
| 2 | mines freeze lines for an ally's Shock (Tesla, Cattle Prod) → Shatter, credited to the Shock player; the chill stacks keep the Mine Layer owner as applier |
| 3 | chill from several players shares one chill slot (per-stack owner); freeze is reached faster |
| 4 | 4 Mine Layers would allow 16, but the **per-player cap of 8** holds, so ≤ 32 mines on screen at 4P |

- **Credit:** burst kills credit the mine's owner (§5.7), also while the owner is out.
- **Owner out (§5.6):** placed mines stay armed, keep working and keep crediting until their lifetime or wave end; no new mines.
- **Wave end:** mines despawn with no burst.
- **Camera:** mines that leave the frame (closer zoom, team moves) **stay armed and work**; at max zoom the whole arena is in frame anyway (level rule). No edge indicator.
- **Friendly fire (Ascension 7):** TBD whether mines join FF (`difficulty.md`).

## Feel
- No hit-stop. Burst: trauma **0.05** per burst (well inside the 0.3 player cap), a sharp icy crack, a 2-frame flash on hit enemies.
- Toss: soft "clunk"; arming: two quiet beeps (rate-limited when many mines arm).

## Readability
- Mine: flat disc topped by a **long crystal shard** (cryo shape), cryo core; the **trigger radius drawn as a dashed owner-color ring**. Arming = blinking owner color; armed = steady.
- Burst: shard-spray, cryo color; frozen enemies get the freeze status look (art).
- Mines are never drawn with the hostile jagged edge.

## Worst combo
- **Cryo Failure + Cryo Mine Layer + Tesla Coil (or a Shock teammate):** 3 chill stacks per burst freezes a line in 2 mines (or 1 mine plus 2 cryo-filled hits), and the coil Shatters every frozen enemy each pulse.
- **Limits:** the global re-freeze lockout (§4.4: uptime ≤ 50%, no Shatter during lockout), `freezeAt` 5, 30-frame arm time, single trigger, caps 4 per weapon / 8 per player, Shatter consumes chill, 0.5 s Shatter cooldown, elites ×0.5 freeze, bosses never freeze (Frosted).
- 4P readability: four full Mine Layer builds carpeting the floor; the per-player cap limits it.

## Open / TBD
- Dropping the weapon (G24): live mines **persist**, credited by owner + weapon ID (`interactions.md` §5.6); they still count toward the per-player cap of 8.
- Cryoflare Beacon (M2): mark-triggered detonations at most once per 0.5 s per weapon (balance proposal), in its recipe review.

## Review notes

### 2026-11-03 balance-analyst (M1 batch check)
- **Plausible:** ≈0.3× single, ≈0.9–1.2× per wave when mines trigger, plus control. Cap 4 per copy and 8 per player: agreed.
- 2 chill per burst (3 with Cryo Failure) freezes a line in 2 mines at threshold 4–5. Freeze-lock is handled by the lockout, not by this weapon.
- Cryoflare Beacon (M2) needs its own recipe review: tag budget at the limit, mark-triggered detonations on demand, Thermal shock shred × mark on bosses. Proposal: mark-triggered detonations at most once per 0.5 s per weapon. (report: `docs/balance/2026-11-03-m1-slice-sanity.md`)

### 2026-11-03 systems-designer (registration, `interactions.md` §5.6, §4.4)
- **Registered as proposed:** data `deployableCap` 4 (default 2), per-player cap 8, `atCap: detonate` (a root event); placed mines persist and credit while the owner is out; despawn at wave end. `weapons.md` asked to align its "max 2 per weapon" row.
- Freeze threshold: `freezeAt` 5 (range 4–5), so a 2-stack burst freezes in 3 mines alone, 2 with Cryo Failure. Global re-freeze lockout applies.

### 2026-11-03 qa-lead (M1 batch check)
- Edge: cap detonation; wave-end despawn (TP-m1-59, 79).
- Co-op: credits while owner out.
- Tools: deployable-count overlay.

**Revision 2026-11-04:** tier ×1.0/1.5/2.1/2.8 → shared ×1.0/1.5/2.2/3.0; radius +0.15/tier → ×1.0/1.0/1.04/1.08; freeze assumption 4 → `freezeAt` 5 (3 mines to freeze, 2 with Cryo Failure) + lockout; caps registered (4 per weapon, 8 per player, `atCap: detonate`), owner-out persistence and wave-end despawn applied; live owner stats; placement = Overclocked heat cycle; element status implicit (§4.3), "pending" removed; answered Opens closed. Left open: G24.
**Revision 2026-11-04 (gaps):** applied QA gap decision G24: mines persist after a drop, credited by owner + weapon ID.
