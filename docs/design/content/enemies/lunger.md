# Enemy: Lunger

Status: Proposed · Owner: combat-designer · Last updated: 2026-11-04

Units: 1 u = 1 m; frames at 60 fps (`combat-and-controls.md`). Numbers are ranges; data holds the value (ADR-0003). Player base speed 6 u/s, dash ~3 u / 10 f, 8 i-frames.

## Job
**Chaser: punish standing still.** The first enemy that teaches "read the shape, then move" (M1 Issue 7).

## Behavior
- Flow-field chase toward its target. Target rule: re-pick every 60 f and at once when the target goes out; score = distance ÷ Threat + crowding penalty. Out players are never targets.
- **Trigger:** target within trigger range, Lunger on screen (centre ≥ 1 u inside the sim's camera frame, G13, `enemies.md`), the 5 u path free of obstacles, and a free attack token on the target (`tokensPerTarget` 2, `enemies.md`). It stops and winds up.
- **Direction locks on wind-up frame 0** toward the target's position. No tracking, no leading (Ascension 7 "Hunters" is ranged-only, assumption).
- **Active:** dashes the full line in ~12 f, stops early at obstacles. It passes through players and hits each overlapping player once.
- Then a recovery (stands still, exposed), then a cooldown during which it chases normally.

| Attack | Wind-up @Normal | Danger shape | Damage (kind) | Recovery | Counterplay |
|---|---|---|---|---|---|
| Lunge | **36 f** | line 5 u long × body width (0.9 u), from the body; the drawn shape is the true hit area | 10–15 (hit) | 30 f | sidestep (walking clears 0.9 u in ≤ 9 f of the 36), or dash on the white flash (the dash body is checked every active frame; i-frames skip frames, so dash across the line, not along it, G11) |
| Contact | — | — | 4–6 (hit) | — | as Crawler |

## Numbers (ranges)
| Stat | Range | Notes |
|---|---|---|
| HP | 30–45 | before co-op HP × |
| Move speed | 3–4 u/s | lunge itself ~25 u/s (attack, not movement) |
| Radius | 0.45 u | |
| Armor | 0 | |
| Trigger range | 4–5 u | |
| Lunge cooldown | 120–180 f | from end of recovery |
| Threat cost | 2–3 | difficulty-designer sets the final value |

## Tags
None. An elite adds `enemy:elite` + one `elite-trait/<id>`. Attack data fields (`enemies.md`):

| Attack | `form` | `damageKind` | `targeted` | `heavy` |
|---|---|---|---|---|
| Lunge | `strike` | `hit` | true | **true** (30 f recovery passes the ≥ 30 f lint, G17) |
| Contact | `contact` | `hit` | true | false |

## Interrupt rule
Moved to `enemies.md` § Shared enemy rules (registered as an `interactions.md` §6 row). For the Lunger: freeze, stun or a forced move ≥ 0.5 u during the 36 f wind-up cancels the lunge (6 f fizzle, no recovery, 30 f re-arm, restart from frame 0). During the ~12 f dash, freeze/stun stop it in place and a forced move ends it. Elites (×0.5 durations, `interactions.md` §5.8) are still interrupted.

## Wave role
- Biome 1 Survive: from **W1**, mixed into Crawler swarms so standing still in the swarm is punished. Pairs with Crawlers and Brutes (lunge lines + arcs force the dash).
- `maxAlive` (proposal): **8 / 12 / 16 / 20** for 1–4P. **Attack token:** `tokensPerTarget` 2, so at most 2 Lungers winding up on the same player at once (shared rule, `enemies.md`).

## Readability
- Swarm–mid size (0.9×), long low quadruped "lab hound" with a forward-thrust head and a hostile-red eye stripe.
- Wind-up: crouch pose held for the full telegraph; line decal per style guide §7 (hard edge on frame 0, fill to impact, white flash last 6 f).
- Audio (audio-designer): sharp inhale/hiss at frame 0, claw scrape on the dash.

## Co-op scaling
| | 1P | 2P | 3P | 4P |
|---|---|---|---|---|
| HP × (`difficulty.md`) | 1.0 | 1.1 | 1.2 | 1.3 |
| Count | spawn budget × `playerMult` | | | |
| Damage, timings | unchanged | | | |
Crowding spreads lunges across players; a high-Threat player draws more.

## Statuses
Interrupt rule above (`enemies.md`). Chill slows the chase (fewer lunges) through the enemy move-speed pool (`interactions.md` §5.1). Corrode: DoT only (armor 0). Thrown Lungers hurt enemies (player effect).

## Elite traits
Armored ✓ (0 → 8 armor = 35%) · hasted ✓ (chase only, 3.5 → 4.9 u/s, under the 5.4 u/s cap; 36 f, dash speed and length unchanged) · explosive ✓. Elite HP ×2.25 (range 2.0–2.5), threat cost ×3 (`difficulty.md` G23).

## Worst case
**Hasted elite Lungers inside a 4P Crawler mass**, chasing at the haste cap, so kiting fails and lunges arrive back to back; with two from opposite sides plus a Brute arc there is no sidestep, only the dash (90 f cooldown). Guards: the token cap (2 per player), the haste speed cap, the 24 f floor.

## Open / TBD
- Token cap now lives in `enemies.md`; difficulty-designer to confirm it against wave budgets. Telegraph tuning: 24 / 30 / 36 f test from `enemies.md`.
- Smallest test: 1 player, flat arena, 6 Lungers at 30 / 36 / 42 f; log dash vs sidestep success for 5 testers.

## Review notes

### 2026-11-03 balance-analyst (M1 batch check)
- **Plausible:** TTK 1.6 s / 2.0 s vs a T1 SMG. 10–15 per lunge over a ≈3.8 s cycle ≈3.3 DPS sustained, plus contact. Threat 2–3 fits.
- Hasted (4.9 u/s) stays under the 5.4 cap, but that cap is above Bulwark's speed at −10% or more (see `bulwark.md`). (report: `docs/balance/2026-11-03-m1-slice-sanity.md`)

### 2026-11-03 systems-designer (registration, `interactions.md` §6)
- **Interrupt rule registered** as a matrix row as written (freeze, stun, forced move ≥ 0.5 u cancel; 30 f re-arm; committed fuses exempt; bosses never). Lunge = data `form: strike`, `damageKind: hit`, `targeted: true`. Bulwark narrowed to −5 to −8% speed so hasted Lungers don't outrun it.

### 2026-11-03 qa-lead (M1 batch check)
- Edge: line = hit path; unplug mid-wind-up (TP-m1-24, R18).
- Co-op: token 2 per player.
- Tools: telegraph overlay.

**Revision 2026-11-04:** interrupt table moved to `enemies.md` (shared rules; §6 row) with a Lunger summary here; added Tags section with data fields (`form: strike` / `contact`, `hit`, targeted); token now a shared rule and part of the trigger; per-type cap counts alive enemies; elite HP ×2.0–2.5 pending G23. Still open: G13 on-screen definition.
**Revision 2026-11-04 (gaps):** applied QA gap decisions G11, G13, G17, G23: on-screen = centre ≥ 1 u inside the sim frame; lunge `heavy: true`; dash body checked every active frame; `maxAlive` / `tokensPerTarget` names; elite HP ×2.25, ×3 threat.
