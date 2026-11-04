# Enemy: Sniper drone

Status: Proposed · Owner: combat-designer · Last updated: 2026-11-04

Units: 1 u = 1 m; frames at 60 fps (`combat-and-controls.md`). Numbers are ranges; data holds the value (ADR-0003). Camera frame (`camera.json`): ~29 × 21 u solo, ~46 × 33 u at max zoom.

## Job
**Ranged: force movement.** A slow, very loud threat from far away that makes a player break line of sight or relocate.

## Behavior
- **Hovers in the edge band:** 1.5–3 u **inside** the current camera frame, 8–18 u from its target. It flies (ignores ground pathing), but obstacles still block its line of sight.
- **Reconciling "screen edge" with the rules** (proposal):
  - It only **starts** a laser when it is **on screen** by the shared test: centre ≥ 1 u inside the sim's camera frame (G13, `enemies.md`; this spec's old ≥ 1 u rule became the shared rule). So the source is always visible. If the frame shrinks (players regroup), it flies back in first.
  - It also needs the target's laser token free (`tokensPerTarget` 1, `enemies.md`).
  - It stays inside the frame and is hittable, including at max zoom, where the frame edge is the hard wall: it hovers just inside it, so players can always reach it.
  - If the camera pans it off screen mid-laser, the laser finishes (`enemies.md` rule); the line is still drawn across the screen to the target.
- **Target:** on-screen players in LOS; score = distance ÷ Threat + crowding; re-pick every 60 f, never during a laser.
- **Laser, frames 0–59:** a thin line from the drone through the target to 24 u, tracking at ≤ 90°/s (proposal). **Frames 60–71:** locks, thickens and flashes white (12 f flash, longer than the usual 6). **Frame 72:** fires.
- **LOS:** a wall breaks it during frames 0–59 → the laser cancels (line stops at the wall, fizzle cue), with a 30 f re-aim delay and a full 72 f restart. During the flash the shot fires on the locked line anyway and hits the wall.
- **Shot:** pill bullet at 24–36 u/s, the only enemy bullet above 12 u/s. It hits the first player on the line and stops at obstacles.

| Attack | Wind-up @Normal | Danger shape | Damage (kind) | Recovery | Counterplay |
|---|---|---|---|---|---|
| Heavy shot | **72 f** (laser 60 + flash 12) | laser line, locked for the last 12 f | 20–30 (hit) | 60 f, then relocates | break LOS during the laser; step off the line during the flash (walking moves ~3.5 u before impact); dash on the flash: the dash moves you off the line, and a shot met during i-frames **passes through** and can't hit you afterwards (it can still hit an ally behind you, G11) |

## Numbers (ranges)
| Stat | Range | Notes |
|---|---|---|
| HP | 25–35 | fragile; before co-op HP × |
| Move speed | 3.5–5 u/s | relocation only |
| Radius | 0.5 u | hovers ~1.5 u up; hit as if on the ground plane (proposal) |
| Shot interval | 240–360 f | incl. relocation |
| Threat cost | 3–5 (was 4–6) | ≈ 6–10 HP per threat; the forced movement is the price (balance). Difficulty-designer sets the final value |

## Tags
None. An elite adds `enemy:elite` + one `elite-trait/<id>`. Enemy attacks carry data fields, not `delivery:` tags (`enemies.md`):

| Attack | `form` | `damageKind` | `targeted` | `heavy` |
|---|---|---|---|---|
| Laser sight | — (sight only, no damage, no attack entry) | — | — | — |
| Heavy shot | `bullet` | `hit` | true | **true** (60 f recovery passes the ≥ 30 f lint; re-aim ≥ 30 f before the next laser, G17) |

## Wave role
- Biome 1 Survive: from **W4** (Containment's security drones). Pairs with Crawler swarms (you must move through them) and Brutes (the arc pushes you into the line).
- `maxAlive` (proposal): **2 / 3 / 3 / 4** for 1–4P. **At most one laser on any player at once** (`tokensPerTarget` 1, shared rule in `enemies.md`).

## Readability
- Mid class (1.0×). Flat quad-rotor disc with a long lens barrel and a hostile-red lens; blob shadow shows it hovers.
- Laser: thin hostile line drawn on top, through fog and power cuts. Audio: a hum rising over 60 f, a sharp ping at lock, a crack on the shot. The ping is the "dash now" cue.

## Co-op scaling
HP × 1.0 / 1.1 / 1.2 / 1.3 (`difficulty.md`); count via spawn budget. With 2–4P, crowding sends different drones at different players, and the one-laser-per-player rule keeps each player's job clear.

## Statuses
- Interrupt rule (`enemies.md`; `interactions.md` §6): freeze, stun or a forced move ≥ 0.5 u cancels the laser, including during the flash; it frees the laser token.
- Knockback, pull, throw: full (it's light). A pulled drone leaves the edge band; it re-hovers before it can aim.

## Elite traits
Armored ✓ (0 → 8 armor = 35%; it lives long enough to matter) · hasted ✓ (4 → 5.4 u/s, at the pool cap; relocates faster; 72 f unchanged) · explosive ✓ (its burst is near the edge and rarely hits). Elite HP ×2.25 (range 2.0–2.5), threat cost ×3 (`difficulty.md` G23).

## Worst case
**A laser locks on a player boxed in by Crawlers against the hard camera wall** right after they spent the dash on a Lunger: no LOS break, sidestep blocked. Guards: the long 72 f wind-up spans most of the 90 f dash cooldown, one laser per player, sidestep along the wall still works.

## Open / TBD
- Laser tracking speed and the 12 f lock `(tune)`. Ascension 7 "Hunters": lead applied at lock.
- Smallest test: 1 player, arena with 2 walls, 2 drones + 30 Crawlers; log LOS breaks, sidesteps, dashes and hits taken.

## Review notes

### 2026-11-03 balance-analyst (M1 batch check)
- **Plausible:** TTK ≈1.2 s. 25 dmg = 25% of a base player (29% for Overclocked). One laser per player is good.
- Threat 4–6 for 30 HP is the lowest HP per threat point (≈6). The price is the forced movement; suggest **3–5**. (report: `docs/balance/2026-11-03-m1-slice-sanity.md`)

### 2026-11-03 systems-designer (registration, `interactions.md` §1)
- **Registration changes "Tags":** no `delivery:` tags on enemy attacks. Laser = sight only (no attack entry); shot = `form: bullet`, `damageKind: hit`, `targeted: true`.

### 2026-11-03 qa-lead (M1 batch check)
- Edge: LOS break in 0–59 vs flash (TP-m1-28).
- Co-op: 1 laser per player.
- Tools: `camera zoom max`.

**Revision 2026-11-04:** threat cost 4–6 → 3–5 (balance); Tags section uses data fields (laser = sight only; shot `form: bullet`, `hit`, targeted, heavy); one laser per player is now the shared token rule in `enemies.md`; interrupt pointer now `enemies.md` (adds forced move ≥ 0.5 u, per §6); ≥ 1 u laser-start rule kept as Sniper-specific; elite HP ×2.0–2.5 pending G23. Still open: G11, G13, G17.
**Revision 2026-11-04 (gaps):** applied QA gap decisions G11, G13, G17, G23: laser start uses the shared on-screen test (centre ≥ 1 u inside the sim frame); shot passes through i-frames; shot `heavy: true`; `maxAlive` / `tokensPerTarget` names; elite HP ×2.25, ×3 threat.
