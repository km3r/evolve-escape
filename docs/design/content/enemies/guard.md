# Enemy: Guard

Status: Proposed · Owner: combat-designer · Last updated: 2026-11-04

Units: 1 u = 1 m; frames at 60 fps (`combat-and-controls.md`). Numbers are ranges; data holds the value (ADR-0003).

## Job
**Ranged: basic pressure.** The baseline shooter. It adds a dodge layer and forces strafing without filling the screen (medium bullet density).

## Behavior
- **Keeps mid range:** steers toward a ring 6–9 u from its target, strafes slowly around it, backs off inside 4 u. It uses the flow field to regain line of sight.
- **Target:** shooters choose only among players **on screen and in line of sight**; score = distance ÷ Threat + crowding penalty; re-pick every 60 f (`enemies.md`).
- **Fires when** the target is on screen, in LOS and ≤ 10 u away, the Guard is on screen (centre ≥ 1 u inside the sim's camera frame, G13, `enemies.md`), and a free attack token is on the target (`tokensPerTarget` 3, `enemies.md`).
- **Aim:** the short aim line tracks the target during frames 0–23 and **locks for the last 6 f** (the white flash) (proposal). The burst follows the locked line.
- Bullets: orb shape, stop at obstacles, fade after 14 u.

| Attack | Wind-up @Normal | Danger shape | Damage (kind) | Recovery | Counterplay |
|---|---|---|---|---|---|
| 3-round burst | **30 f** (muzzle glow) | short aim line (2 u) from the muzzle | 5–8 per round (hit); rounds 6 f apart, ±3° spread, 8–10 u/s | 20 f | strafe (a round needs ~50 f to cross 7.5 u; walking clears it), use cover, dash through: rounds met during i-frames **pass through** (not destroyed) and can't hit you afterwards; 8 i-frames cover ≈ 2 rounds 6 f apart, so a dash "eats" only the rounds it overlaps (G11) |
| Contact | — | — | 2–4 (hit) | — | — |

## Numbers (ranges)
| Stat | Range | Notes |
|---|---|---|
| HP | 25–40 | before co-op HP × |
| Move speed | 2.5–3 u/s | |
| Radius | 0.45 u | |
| Burst cooldown | 120–180 f | ≈ 1.0–1.5 bullets/s per Guard |
| Bullet speed | 8–10 u/s | inside the 6–12 band |
| Threat cost | 2–3 | |

## Tags
None. An elite adds `enemy:elite` + one `elite-trait/<id>`. Enemy attacks carry data fields, not `delivery:` tags (`enemies.md`):

| Attack | `form` | `damageKind` | `targeted` | `heavy` |
|---|---|---|---|---|
| 3-round burst | `bullet` | `hit` | true | false |
| Contact | `contact` | `hit` | true | false |

## Wave role
- Biome 1 Survive: from **W2** (Containment's security forces). Pairs with Crawlers (dodge bullets while kiting), Brutes (pressure during the wait for the recovery), Shield projectors.
- `maxAlive` (proposal): **8 / 11 / 14 / 16** for 1–4P (Issue 9 benches 20). **Token:** `tokensPerTarget` 3, so at most 3 Guards winding up or firing on the same player at once (shared rule, `enemies.md`).
- Bullet budget: 16 Guards ≈ 20 bullets/s, ≈ 40 alive. The enemy-bullet soft cap is difficulty-designer's (TBD).

## Readability
- Mid class (1.0–1.1×). Upright humanoid in a riot helmet with a hostile-red visor slit and a rifle held forward.
- Wind-up: muzzle glow ramps over 30 f, the aim line is drawn on top; white flash on lock. Audio: charge click + whine, three crisp shots.

## Co-op scaling
HP × 1.0 / 1.1 / 1.2 / 1.3 (`difficulty.md`); count via spawn budget. Threat redirects Guards like melee enemies; crowding spreads their fire across players. Damage unchanged.

## Statuses
- Interrupt rule (`enemies.md`; `interactions.md` §6). Freeze or stun **during the burst** stops the remaining rounds (proposal); rounds already fired keep flying.
- Knockback, pull, throw: full. Corrode: DoT only (armor 0).

## Elite traits
Armored ✓ (0 → 8 armor = 35%) · hasted ✓ (2.8 → 3.9 u/s; repositions and regains LOS faster; wind-up and cooldown unchanged) · explosive ✓ (rarely relevant: it dies at range). Elite HP ×2.25 (range 2.0–2.5), threat cost ×3 (`difficulty.md` G23).

## Worst case
**16 Guards around a 4P team at max zoom plus two Sentry fans.** Crossing bursts from every side can close all escape lanes, which breaks `difficulty.md`'s "always see an escape lane". Guards: the per-type cap, the 3-per-player token, the bullet soft cap, slow bullets.

## Open / TBD
- Lock timing (track 24 f, lock 6 f) vs pure tracking `(tune in prototype)`. Ascension 7 "Hunters" (lead shots) applies the lead at lock.
- Smallest test: 1 player, flat arena with 3 pillars, 8 Guards; log hits per burst with strafing vs cover for 5 testers.

## Review notes

### 2026-11-03 balance-analyst (M1 batch check)
- **Plausible:** 32.5 HP, TTK 1.4 s / 1.8 s; ≈5.5 DPS if every round hits; threat 2–3 is fine. The 3-per-player token and caps keep bullet density medium. (report: `docs/balance/2026-11-03-m1-slice-sanity.md`)

### 2026-11-03 systems-designer (registration, `interactions.md` §1)
- **Registration changes "Tags":** `delivery:projectile` is no longer registered for enemy attacks. Bullets = data `form: bullet`, `damageKind: hit`, `targeted: true`.

### 2026-11-03 qa-lead (M1 batch check)
- Edge: bullets vs dash G11; token 3 (TP-m1-27).
- Co-op: crowding spreads fire.
- Tools: `step`.

**Revision 2026-11-04:** Tags section uses data fields (`form: bullet` / `contact`, `hit`, targeted), `delivery:projectile` removed; token (3 per player, held through the burst) now a shared rule in `enemies.md` and part of the fire condition; interrupt pointer now `enemies.md`; per-type cap counts alive enemies; elite HP ×2.0–2.5 pending G23. Still open: G11, G13.
**Revision 2026-11-04 (gaps):** applied QA gap decisions G11, G13, G17, G23: rounds pass through i-frames; on-screen = centre ≥ 1 u inside the sim frame; burst `heavy: false`; `maxAlive` / `tokensPerTarget` names; elite HP ×2.25, ×3 threat.
