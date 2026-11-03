# Enemies

Status: Draft (direction decided 2026-11-03) · Owner: combat-designer · Last updated: 2026-11-03

## Direction (decided)
- **All four behavior families** in the roster: swarmers and chargers, telegraphed melee, ranged shooters, support and special.
- **Medium bullet density.** Shooters with simple patterns (spreads, bursts, lobs) are a regular part of waves; bosses push further. Players have a **universal dash**, so attacks are designed to be dashed through or around.
- Every enemy has **one clear job** in a wave and is readable by silhouette alone (see `docs/art/`).

## Archetype roster (draft; lab-escape flavor)
| Family | Archetype | Job | Movement | Attack | Counterplay |
|---|---|---|---|---|---|
| Swarmers & chargers | **Crawler** | fill space, pressure | flow field chase | contact | kite, area damage |
| | **Lunger** | punish standing still | chase, then telegraphed dash | dash contact | sidestep / dash the lunge |
| | **Bloater** | area denial on death | slow chase | explodes on death or contact | kill at range, don't melee |
| Telegraphed melee | **Brute** | anchor, zone control | slow, heavy | wind-up sweep (arc) | step out of the arc, punish recovery |
| | **Slammer** | break up groups | leap to a player | ground-slam circle | dash out; separate from teammates |
| Ranged | **Guard** | basic pressure | keeps mid-range | 3-round burst | strafe, use cover |
| | **Sniper drone** | force movement | hovers at the edge | laser sight → heavy shot | break line of sight, dash on the flash |
| | **Spitter** | area denial | slow | lobbed acid that leaves a pool | keep moving, don't fight in pools |
| | **Turret** | static threat | none (spawned or placed) | rotating spread | flank, aimed shots from range |
| Support & special | **Shield projector** | protect others | follows a pack | bubble on nearby enemies | focus it first |
| | **Medic bot** | sustain the pack | stays behind | heals enemies | priority target |
| | **Splitter** | punish area builds | chase | splits into smaller ones on death | finish the splits fast |
| | **Burrower** | ambush | tunnels, surfaces near players | surface burst | watch the dirt trail |
| | **Hive node** | spawner | static | spawns crawlers until destroyed | kill fast (Lockdown-style) |

**Elite modifiers** can apply to any archetype: armored, hasted, regenerating, splitting, shielded, explosive. One trait per elite (more at higher ascension).

## Telegraph rules
- Every non-contact attack has a wind-up (in frames at 60 fps, defined per enemy), a danger shape drawn on the ground (decal), and an audio cue.
- Dash-able attacks must have a wind-up at least as long as human reaction time plus the dash startup (proposal: ≥ 24 frames at Normal).
- Bullet colors and shapes are reserved for enemies, never reused by player projectiles (with `art-director`).

## Drops (decided)
- **XP is granted to every player on each kill**; nothing to pick up.
- **Currency drops as a pickup** and goes to whoever grabs it.
- Elites have a higher chance to drop heals or rerolls (shared team pickups). Revive charges are never dropped; they're bought (`core-loop.md`).

## Waves and biomes
Each biome mixes a few archetypes plus its own flavor variants (e.g. Containment guards vs. Core elite guards). Wave composition is the difficulty-designer's job, using threat costs per archetype.

## Open / TBD
- Threat cost per archetype (with difficulty-designer).
- Can enemies hurt each other (Bloater explosions, lured hazards)? Proposal: hazards yes, enemy attacks no.
- Aggro with 4 players: nearest, random spread, or a "threat" stat for tank characters (ties into team roles in `characters.md`).

## Review notes

### 2026-11-03 whole-design review: **Revise** (full report: `docs/reviews/2026-11-03-whole-design.md`)
- Telegraph floor: Ascension 2 (−15%) takes 24 frames to ~20. Proposed: Normal ≈30 frames, absolute floor 24 no modifier can break.
- Bosses need resist flags for freeze, Shatter and Overload (owner call).
- The Director's copies of player builds must use enemy palette and bullet shapes. Enemy Turret vs player turret need different names and looks.
- Gravity-gun throws vs "enemy attacks don't hurt enemies"; does Threat also redirect enemy shooters?
- Friendly and hostile ground hazards look alike (Spitter pools vs player spore/acid patches): needs a shape/edge rule (art).
