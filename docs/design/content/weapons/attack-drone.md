# Weapon: Attack Drone

Status: Proposed · Owner: combat-designer · Last updated: 2026-11-04

Units: 1 unit = 1 m; frames at 60 fps (`combat-and-controls.md`). All numbers are proposals `(tune)`; values go in data (ADR-0003).

## Pitch
A stolen security drone that hovers at your shoulder and peels off to shoot whatever gets close, so you get a second angle of fire for free.

## Identity
| Field | Value |
|---|---|
| Fire mode | auto. The drone *is* the orbiting weapon model (Q-067); it leaves its orbit slot to engage |
| Targeting rule | `nearest` **to the drone** (on screen, in range) |
| Role | single-target coverage from a second position |
| Tags | `mode:auto` `family:tech` `delivery:summon` `tier:1`–`4` (no element: fillable) |
| Tier range | 1–4 |
| Power band | flat; grows with `family:tech` and `strain:hive` mutations |

## Behavior
| Item | Value |
|---|---|
| Count | **1 drone per weapon copy** at every tier (tier scales damage and rate, not count) |
| Summon cap | counts toward **6 `delivery:summon` per player** (§5.6). Weapon drones are kept first, so 4 slots of Attack Drone = 4 drones, leaving 2 for mutation/character summons |
| Idle | orbits the owner at 1.5 units, shoulder height |
| Engage | drifts up to 3 units toward its target, **leashed to 4 units** from the owner; move speed ~7 units/s `(assumption)` |
| Shot | one projectile every 15 frames (4/s), speed 20 units/s, stops on the first enemy |
| Durability | **untargetable, no HP** in the slice `(assumption)`; enemies ignore it; it isn't an obstacle |
| Camera | not bound by the camera wall, but the leash keeps it near the owner, so it stays in frame |

## Base numbers (tier 1)
| Stat | Range | Why |
|---|---|---|
| Damage | 5–6 (start 5; 6 ≈ 0.94× if playtests call it weak) | 20–24 DPS ≈ 0.86–0.94× the SMG; an untargetable second angle justifies ≤ 1.0 |
| Rate | 3.5–4/s | |
| Range | 8 from the drone (mid) | with the leash, effective reach ≈ 11 from the owner, like the SMG |
| Proc coefficient | **0.5** (a summon's attack is a root event, §3) | ≈ 2 weighted hits/s |
| Tier scaling | damage ×1.0 / 1.5 / 2.2 / 3.0 (T1–T4); rate flat; count flat | shared tier curve (`weapons.md`) |

**Element status:** natively none. A fill on the weapon (Cryo Failure) or a summon fill (Hive 3) gives the drone's shots that element, applied implicitly (`interactions.md` §4.3): `statusStacks` 1, `statusEvery` 1.

**Owner stats and heat (registered, §5.6):**
- Shots resolve through the owner's **live** stats at hit time: Damage %, flat damage, tech damage, crit, attack speed (incl. Overclocked's heat bonus), fills. Owner-body stats (move speed, HP, armor, dodge, pickup, Threat) never apply.
- Tag filters match the drone's own tags (`mode:auto`, `family:tech`, `delivery:summon`).
- **Each drone shot is an Overclocked attack cycle:** it builds heat, and drones stop firing during a vent.

## Upgrade hooks
- **Recipe:** Attack Drone + Security SMG → **Gunship Drone** (`progression.md`).
- Scales with tech damage, Damage %, attack speed, `delivery:summon` and `strain:hive` mutations (Hive 2: +1 summon within the cap; Hive 3: element fill on element-less drones).
- Stat inheritance and heat: see above (live owner stats; shots build heat).

## Co-op
| Players | Notes |
|---|---|
| 1 | the drone's offset angle covers your flank while you aim forward |
| 2–3 | drones pick targets independently (nearest to each drone), so they spread naturally |
| 4 | up to 24 summons on screen in a full drone team; owner-color underglow is the only owner cue, so art must keep it readable at max zoom |

- **Credit:** drone kills credit the owner (§5.7); `trigger:on-kill` fires for the owner with the drone's coefficient.
- **Owner out:** the drone keeps fighting for a **300-frame (5 s) grace**, then goes **dormant** (hidden, inactive, untargetable). It returns at the owner's side on revive or at wave end.
- **Revive marker:** the drone doesn't channel revives and doesn't count as a player.
- **Weapon dropped or sold** (G24, `interactions.md` §5.6): the drone **despawns at once** (no grace), like a replaced implant's summons. Its bullets in flight finish their flight.

## Feel
- No hit-stop, no shake. Tiny 0.02-unit kick on the drone body per shot.
- Audio: a quiet hover hum (one per player, ducked under combat), a light "tik" per shot, mixed below player weapons.

## Readability
- Bullets: **slim capsule** (neutral) with an owner-color trail; take the element shape when filled.
- Drone body: small rotor shape (not ● ▲ ■ ◆) with an **owner-color underglow ring**.
- Must not look like an enemy Sniper drone: player drones are small, owner-trimmed and never use the enemy hue or laser sight.

## Worst combo
- **Cryo Failure + 4 Attack Drones (+2 from Hive, 6 total), all Cryo-filled:** six independent chill sources at +1 stack each freeze anything near the owner; add a Tesla Coil on a teammate and every freeze Shatters.
- **Limits:** the 6-summon cap, `freezeAt` 5, the global re-freeze lockout (§4.4: uptime ≤ 50%, no Shatter during lockout), Shatter consuming chill, the 0.5 s Shatter cooldown, coefficient 0.5, elites ×0.5 freeze, bosses never freeze (Frosted). Cryo Failure's −damage pays for it. Sim test S-2 variant (§8).
- Overclocked + drones: closed, since drone shots build heat and stop during a vent (§5.6).

## Open / TBD
- What Hive 2's "+1 summon" actually spawns isn't specified (progression.md).
- Drone durability (targetable / HP) for later biomes.

## Review notes

### 2026-11-03 balance-analyst (M1 batch check)
- **Plausible-low:** 20.6 ≈0.86×. An untargetable second angle justifies ≤1.0. Go to 6 dmg (≈0.94×) if playtests call it weak. Drop the +5% rate per tier (shared curve only).
- **Conflict:** Overclocked rule 1 counts "a drone shot" as a heat cycle; this spec says drones don't heat. If drones get the rate bonus without heat, 1 heat weapon + 3 drones gets +40–60% on 4 weapons and dash-hovers forever. **Recommend drones build heat.**
- Summon cap 6 is fine for balance (24 drones at 4P is a readability question for art). (report: `docs/balance/2026-11-03-m1-slice-sanity.md`)

### 2026-11-03 systems-designer (registration, `interactions.md` §5.6)
- **Registration changes this spec: drone shots build Overclocked heat and stop during a vent** (`overclocked.md` rule 1; the Open proposal is rejected, same as balance).
- **Stat inheritance:** the owner's **live** stats (Damage %, flat, tech damage, crit, attack speed incl. heat bonus, fills); tag filters match the drone's own tags (`mode:auto`, `family:tech`, `delivery:summon`); owner-body stats (move speed, HP, armor, dodge) never apply.

### 2026-11-03 qa-lead (M1 batch check)
- Edge: cap 6 overflow; vent stops drones (TP-m1-57, 94, 68).
- Co-op: owner out → 300 f grace → dormant (G20).
- Tools: `player out`, fixture summon.

**Revision 2026-11-04:** tier ×1.0/1.5/2.1/2.8 + 5% rate/tier → shared ×1.0/1.5/2.2/3.0, rate flat; damage note (5 → 6 if weak); registered rules applied: live owner stats, drone shots build Overclocked heat and stop during a vent (my "no heat" proposal withdrawn); element status implicit (§4.3), "pending" removed; Worst combo uses `freezeAt` 5 + lockout. Left open: G24, Hive 2 spawn, drone durability.
**Revision 2026-11-04 (gaps):** applied QA gap decision G24: dropping the weapon despawns the drone at once.
