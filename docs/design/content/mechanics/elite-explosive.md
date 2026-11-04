# Mechanic: Elite trait: explosive

Status: Proposed · Owner: combat-designer · Last updated: 2026-11-04

Units and frames: `combat-and-controls.md`. Numbers are ranges; data holds the value (`elite-traits/`). Registry entry `elite-trait/explosive` in the `elite-traits` registry (not a tag; the elite carries `enemy:elite`). Elite base package (HP ×2.25, range 2.0–2.5; ×3 threat cost): `elite-armored.md`. Elite chance (4% base in Biome 1): `difficulty.md` (G23).

## Problem it solves
Killing an elite becomes a positioning question (where will it die?). It rewards range and punishes careless point-blank melee without adding a new enemy (pillars 1 and 2).

## Rules
- **On death** (any cause, any killer) the body becomes an **inert husk**: untargetable, not solid, doesn't block shots.
- **Fuse: 30 f**, fixed. A **ring decal** (hostile circle, edge at full strength on frame 0, fill to impact, white flash on the last 6 f) is drawn for the whole fuse.
- **Burst:** 12–20 damage (15 start), data `form: area`, `damageKind: hit` (dash i-frames work), `targeted: false` (Threat DR doesn't reduce it), to each player overlapping the circle. Radius **2.5 u** for swarm/mid class, **3.0 u** for heavy class (Brute) (proposal).
- **Players only:** never enemies, so explosive elites **can't chain each other**. It's an enemy action outside the player cascade queue (no depth, no 2,000/tick budget).
- **Committed:** freeze, stun and knockback don't affect a husk. **Killed while frozen, by Shatter, or by any reaction → the same 30 f fuse** (the ice shell cracks off as the ring appears). One rule, no exceptions.
- **Off screen at death → fizzles** (no burst): if the elite's **centre is not ≥ 1 u inside the sim's camera frame** when the fuse would start, it fizzles (shared on-screen test and fizzle rule, `enemies.md`, G13). A running fuse finishes even if the camera moves.
- **Husks mid-fuse don't count** toward the alive cap or `maxAlive` (dying, untargetable; `difficulty.md` G23).
- **Dash:** a burst checked on an i-frame is spent for that player (G11).
- **Wave end during a fuse:** the husk despawns with no burst (wave-end order: enemies despawn first).
- **Burst grace** (shared rule, `enemies.md`): a player hit by any death/fuse burst ignores further such bursts for **30 f** (was 12 f; balance, G15).
- Kill credit, XP and drops happen at **death**, not at the burst.
- **Not on Bloaters** (they already burst; two bursts on one death are unreadable): reroll.

## Player-facing explanation
"Explosive elites blow up a moment after they die. Get out of the red ring."

## Interactions
| Interacts with | How | Guard / cap |
|---|---|---|
| Mass deaths (Combust, Conduct, Pyro/Toxin on-death spreads) | many rings at once, staggered by DoT ticks (every 6 f) | burst grace 30 f (≤ 2 bursts per player per mass-death event); overlapping rings drawn as one merged outline (art) |
| Freeze / Shatter kills | normal fuse | — |
| Melee-range builds (Bone Saw, Cattle Prod) | they kill inside the ring | ring + 30 f + dash |
| Thrown enemies | a thrown explosive elite hurts enemies on impact (player effect); its burst still hurts players only | — |
| Revive channel | a burst on a reviver pauses progress 30 f | it's a hit, not a zone; the marker doesn't move |
| Out players | can't be hit | — |
| Ascension 1 second trait | armored + explosive = long fight, then a ring | — |

## Co-op
Elite chance × 1.0 / 1.15 / 1.3 / 1.45 for 1–4P (`difficulty.md`). With 2–4P an ally's kill can drop a ring on you: the ring is the warning, the grace caps the damage. Damage doesn't scale with player count.

## Readability
Pulsing hostile-red core that pulses faster as its HP drops (style guide §8), so you can see it coming before it dies. Audio: accelerating beeps over the fuse, distinct from the Bloater's gurgle.

## Worst case
**An explosive elite Brute killed point-blank by a Bulwark holding a choke against the hard camera wall** while a Combust spread pops nearby explosive Crawlers: a 3 u ring with the wall behind cuts off half the escape, and five rings fill the screen. Guards: the 30 f grace, the merged ring outline, the 30 f fuse (dash clears 3 u), elite chance caps.

## Cost
Content S · code M (husk entity, fuse, grace, off-screen fizzle) · UI none · art S (reuses circle decal + core overlay) · test M (timing property test: ring always 30 f before burst).

## Smallest test
1 player, 60 Crawlers with 30% explosive elites; Bone Saw vs Railgun; log burst damage taken. Then 4 bots + Combust to stress ring count and the squint test.

## Alternatives considered
- **Defuse on freeze** (frozen kills don't explode): rewards Cryo, but adds an exception and hard-counters the trait for Cryo Failure. Kept as an option for review.
- Bursts that hurt enemies too: rejected; uncontrolled chains and kill-credit confusion.

## Open / TBD
- Burst grace (30 f), the on-screen test and off-screen fizzle now live in `enemies.md`. Burst damage vs difficulty (difficulty-designer).

## Review notes

### 2026-11-03 balance-analyst (M1 batch check)
- **Plausible:** a 15-damage dashable burst, players only, no chaining.
- **Adjust burst grace 12 f → 30 f.** DoT ticks every 6 f stagger mass deaths across ticks, so 12 f allows a burst every 12 f (up to 5/s × 15–20 = 75–100 DPS). 30 f caps it at ≤2/s (≈30–40). (report: `docs/balance/2026-11-03-m1-slice-sanity.md`)

### 2026-11-03 systems-designer (registration, `interactions.md` §3, §6)
- **Registered:** `elite-trait/explosive` (registry ID). Death bursts are enemy actions **outside** the player cascade queue (§3, new row), as the spec says. Burst grace recorded as 12–30 f pending your call on balance's 30 f.

### 2026-11-03 qa-lead (M1 batch check)
- Edge: reaction kill; wave-end fuse (TP-m1-64, 85).
- Co-op: C6.
- Tools: `spawn … offscreen`.

**Revision 2026-11-04:** burst grace 12 f → 30 f (balance, G15); grace and off-screen fizzle moved to `enemies.md` shared rules; burst uses data fields (`form: area`, `hit`, not targeted); `elite-trait/explosive` registry entry; elite HP ×2.0–2.5 pending G23. Still open: G13, G23 (husks vs alive cap), burst damage per difficulty.
**Revision 2026-11-04 (gaps):** applied QA gap decisions G11, G13, G23: fizzle test = centre not ≥ 1 u inside the sim frame; bursts spent on an i-frame; husks don't count toward caps; elite HP ×2.25, ×3 threat, 4% base chance.
