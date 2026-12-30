# Enemy: Brute

Status: Proposed · Owner: combat-designer · Last updated: 2026-11-04

Units: 1 u = 1 m; frames at 60 fps (`combat-and-controls.md`). Numbers are ranges; data holds the value (ADR-0003). Brute is also the art-pipeline proof asset (M1 Issue 24).

## Job
**Tank: anchor and zone control.** A slow wall that splits space with a big readable arc and opens a punish window for aimed burst.

## Behavior
- Slow flow-field chase. Standard target rule (60 f re-pick, distance ÷ Threat + crowding penalty); a high-Threat tank pulls Brutes on purpose.
- **Trigger:** target within 3.5 u and the Brute on screen (centre ≥ 1 u inside the sim's camera frame, G13, `enemies.md`). **The arc may extend past the frame edge**: the Brute and the part of the arc near the players are visible. It plants and faces the target; **facing locks on wind-up frame 0** (no turning during the wind-up).
- **Sweep:** active 6 f, hits each player overlapping the arc once, light knockback 1 u (proposal; stops at the camera wall).
- **Recovery 40 f:** idle, arm down, the punish window. Then a cooldown before the next sweep.

| Attack | Wind-up @Normal | Danger shape | Damage (kind) | Recovery | Counterplay |
|---|---|---|---|---|---|
| Sweep | **42 f** | 120° arc, r 3 from its center, facing locked; drawn shape = hit area | 20–30 (hit) + 1 u knockback | **40 f** | step behind it (240° is safe) or past 3 u; dash through (each of the 6 active frames is checked; still in the arc when the i-frames end → it hits, so dash out of the arc, G11); punish the recovery (Railgun charge, Sledge) |
| Contact | — | — | 6–10 (hit) | — | kite (≈ 37% of player speed) |

## Numbers (ranges)
| Stat | Range | Notes |
|---|---|---|
| HP | 160–260 | before co-op HP × |
| Armor | 3–8 (5 start) | 25% reduction at `armorConstant` 15 |
| Move speed | 2–2.5 u/s | |
| Radius | 0.8 u | |
| Sweep cooldown | 150–240 f | |
| Threat cost | 7–9 (was 6–10) | ≈ 35 EHP per threat; slow, so priced above HP alone (balance). Difficulty-designer sets the final value |

## Tags
None. An elite adds `enemy:elite` + one `elite-trait/<id>`. Attack data fields (`enemies.md`):

| Attack | `form` | `damageKind` | `targeted` | `heavy` |
|---|---|---|---|---|
| Sweep | `strike` | `hit` | true | **true** (40 f recovery passes the ≥ 30 f lint, G17) |
| Contact | `contact` | `hit` | true | false |

## Wave role
- Biome 1 Survive: from **W3**, 1–2 early, 2–4 by W5. Pairs with Shield projectors (bubble), Guards (pressure while you wait for the recovery), Bloaters (in front of it).
- `maxAlive` (proposal): **3 / 4 / 5 / 6** for 1–4P.

## Readability
- Heavy class (1.6–1.8×). Hunched mutant in riot plating with one oversized arm; hostile-red visor.
- Wind-up: arm raised, held for the full 42 f (VAT pose time-scaled); arc decal per style guide §7. Audio: deep grunt + rising servo whine, heavy whoosh on the sweep, exhale on recovery.

## Co-op scaling
HP × 1.0 / 1.1 / 1.2 / 1.3 (`difficulty.md`); count via spawn budget; damage and timings unchanged. Two players standing together are both in the arc, which teaches splitting up.

## Statuses
- Interrupt rule (`enemies.md`; `interactions.md` §6): freeze, stun or a forced move of **1.1 u or more** (big enemies ignore smaller pushes, Q-233) cancels the sweep; 30 f re-arm.
- Knockback, pull, throw: full (normal enemy). A thrown Brute is a great projectile: it hurts enemies, credited to the thrower.
- Corrode and Thermal shock shred its armor from the shared pool, floor 0 (`interactions.md` §5.5).

## Elite traits
Armored ✓ (5 → 13 armor = 46%; total cap 15 = 50% if base armor rolls high) · hasted ✓ (2.2 → 3.1 u/s; closes gaps faster; 42 / 40 f unchanged) · explosive ✓ (heavy-class burst, `elite-explosive.md`). Elite HP ×2.25 (range 2.0–2.5), threat cost ×3 (21–27) (`difficulty.md` G23).

## Worst case
**Armored elite Brute inside a Shield projector bubble vs a Cryo Failure team** with no native Thermal or Toxic weapons: no Overload (strip), no Thermal shock or corrode (shred). At 4P, elite HP ×2.25 × co-op 1.3, armor at the 15 cap (50%) and an 80-point bubble, the TTK balloons and the wave stalls. Guards: the armor cap 15 and the narrower elite HP range, it's slow (kite forever), freeze still interrupts it (×0.5), and focusing the projector removes the bubble. Balance: ≈ 12 s vs a 4×T1 loadout at 1P, bounded; intended "bring shred" pressure at W4+.

## Open / TBD
- Knockback on the player and its interaction with the camera wall (feel). Whether heavies need a knockback-resist stat later.
- Smallest test: 1 player, 2 Brutes at 36 / 42 / 48 f wind-up, 30 / 40 f recovery; log punish hits per recovery with Railgun vs SMG.

## Review notes

### 2026-11-03 balance-analyst (M1 batch check)
- **Plausible tank band:** TTK 11.7 s vs a lone T1 SMG, 2.8 s vs a 4×T1 loadout at 1P (3.6 s at 4P). Proposed target band for tanks: 2–4 s vs a full loadout.
- Threat 6–10 is ≈35 EHP per threat (Crawler 20). Fine because it's slow; use 7–9.
- **Armored elite Brute:** ≈1,050 raw EHP at 1P (44 s vs an SMG, 10.5 s vs 4×T1). Proposed elite HP ×2.0–2.5 and an armor cap of 15 total (see `elite-armored.md`). (report: `docs/balance/2026-11-03-m1-slice-sanity.md`)

### 2026-11-03 systems-designer (registration, `interactions.md` §1, §6)
- **Registry gap closed differently:** no `delivery:` tags on enemy attacks. Sweep = `form: strike`, `damageKind: hit`, `targeted: true`; contact = `form: contact`. Interrupt rule registered as a matrix row.

### 2026-11-03 qa-lead (M1 batch check)
- Edge: interrupt mid-wind-up; knockback at the wall (TP-m1-26, 31).
- Co-op: two players in one arc.
- Tools: telegraph overlay.

**Revision 2026-11-04:** threat cost 6–10 → 7–9 (balance); Tags section uses data fields (`form: strike` / `contact`, `hit`, targeted) and marks the sweep heavy; interrupt pointer now `enemies.md`; armored example 5 → 13 (46%), cap 15; worst case re-stated with elite HP ×2.0–2.5 (pending G23) and the 15 cap; per-type cap counts alive enemies. Still open: G13, G17.
**Revision 2026-11-04 (gaps):** applied QA gap decisions G11, G13, G17, G23: on-screen = centre ≥ 1 u inside the sim frame, arc may extend past the edge; sweep `heavy: true`; `maxAlive` name; elite HP ×2.25, ×3 threat.
