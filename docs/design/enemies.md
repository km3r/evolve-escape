# Enemies

Status: Draft · Owner: combat-designer · Last updated: 2026-11-03

Units and frames: `combat-and-controls.md`. Numbers are proposals `(tune)`; values go in data (ADR-0003).

## Direction (decided)
- **All four behavior families** (Q-030): swarmers and chargers, telegraphed melee, ranged shooters, support and special.
- **Medium bullet density.** Shooters use simple patterns (spreads, bursts, lobs), and bosses push further. Attacks are built to be dashed through or around (universal dash).
- Every enemy has **one job** in a wave and reads by silhouette alone (`docs/art/`).

## Archetype roster (draft; lab-escape flavor)
| Family | Archetype | Job | Movement | Attack | Counterplay |
|---|---|---|---|---|---|
| Swarmers & chargers | **Crawler** | chaser: fill space | flow-field chase | contact | kite, area damage |
| | **Lunger** | chaser: punish standing still | chase, then telegraphed dash | dash contact | sidestep or dash the lunge |
| | **Bloater** | area denial on death | slow chase | bursts on death or contact | kill at range, don't melee |
| Telegraphed melee | **Brute** | tank: anchor, zone control | slow, heavy | wind-up sweep (arc) | step out of the arc, punish the recovery |
| | **Slammer** | break up groups | leaps to a player | ground-slam circle | dash out; split from teammates |
| Ranged | **Guard** | ranged: basic pressure | keeps mid-range | 3-round burst | strafe, use cover |
| | **Sniper drone** | ranged: force movement | hovers at the screen edge | laser sight → heavy shot | break line of sight, dash on the flash |
| | **Spitter** | area denial | slow | lobbed acid that leaves a pool | keep moving, don't fight in pools |
| | **Sentry** (renamed from Turret) | ranged: static threat | none (spawned or placed) | rotating spread | flank it, aimed shots from range |
| Support & special | **Shield projector** | support: protect | follows a pack | bubble on nearby enemies | focus it first; Overload strips it |
| | **Medic bot** | support: sustain | stays behind | heals enemies | priority target |
| | **Splitter** | splitter: punish area builds | chase | splits into smaller ones on death | finish the splits fast |
| | **Burrower** | ambush | tunnels, surfaces near players | surface burst | watch the dirt trail |
| | **Hive node** | spawner | static | spawns Crawlers until destroyed | kill fast (Lockdown-style) |

The **Sentry** never shares a name or silhouette with the player's **Auto-Turret** (`weapons.md`). Proposal for art: Sentry = squat dome with an enemy-hue lens; Auto-Turret = tripod with owner-color trim.

**Elite modifiers** (`enemy:elite`) can go on any archetype: armored, hasted, regenerating, splitting, shielded, explosive. One trait per elite (more at higher ascension). **Hasted changes movement only, never wind-ups.** Explosive gets a 30-frame death fuse with a ring decal.

## Telegraph rules
**Timing:** `wind-up = max(24, base × difficulty mult × ascension mult)`.
- **Normal ≈ 30 frames** is the baseline for the quickest dash-able attack.
- **Absolute floor: 24 frames.** No difficulty, ascension, elite trait or boss phase can break it.
- Difficulty multipliers belong to `difficulty.md`. Example: Ascension 2 (−15%) turns 30 into 26, and anything that would drop below 24 clamps to 24.

Every non-contact attack has:
- a wind-up,
- a danger shape drawn on the ground for the whole wind-up (emissive through fog and power cuts; floods never cover it),
- an audio cue,
- a recovery of **≥ 30 frames** after heavy attacks (the punish window).

**Enemies don't start a telegraph while off screen.** An attack that's already winding up finishes. Enemy bullets fly at **6–12 units/s**. The only faster shot is the Sniper's, which is telegraphed.

| Archetype | Attack | Wind-up at Normal (frames) | Danger shape | Damage kind |
|---|---|---|---|---|
| Crawler | contact | — (low contact damage) | — | hit |
| Lunger | lunge | 36 | line, 5 units | hit |
| Bloater | death/contact burst | 30 fuse (swells) | circle, r 2.5 | hit |
| Brute | sweep | 42, then 40 recovery | 120° arc, r 3 | hit |
| Slammer | leap + slam | 45 (landing circle shown at leap start) | circle, r 3 | hit |
| Guard | 3-round burst | 30 (muzzle glow) | short aim line | hit |
| Sniper drone | heavy shot | 72 (laser 60 + flash 12) | laser line | hit |
| Spitter | lob | 30, plus a landing decal ≥ 30 frames before impact | circle r 1.5 → pool | hit, then a zone (pool lasts ~300) |
| Sentry | rotating spread | 30 spin-up; turns ≤ 60°/s | spread fan | hit |
| Splitter | splits on death | splits are harmless for their first 12 frames | — | hit |
| Burrower | surface burst | 36 (crack decal) | circle, r 2 | hit |
| Hive node | spawn batch | 30 (vent glow) | — | — |

"Hit" and "zone" decide whether dash i-frames apply (`combat-and-controls.md`).

## Bosses: resist flags (`enemy:boss`, mini-bosses included)
| Effect | Normal enemy | `enemy:elite` (proposal) | `enemy:boss` |
|---|---|---|---|
| Freeze | full | duration ×0.5 | **never freezes**; capped at max chill (−30% speed) |
| Stun (Overload, shock stuns) | full | duration ×0.5 | **no stun**; at most a 6-frame flinch, never shifts attack timers |
| Shatter | needs frozen | needs frozen | triggers on **max chill** at **×0.5 damage** |
| Overload | stun + shield strip | stun ×0.5 + strip | strip + burst damage only |
| Pull / knockback / throw | full | distance ×0.5 | immune |
| Armor shred (corrode, Thermal shock) | full | full | subject to the shared armor-shred floor (systems) |

## Who hurts whom
| Source | Hurts enemies? | Kill credit |
|---|---|---|
| Enemy attacks (bullets, Bloater burst, slams) | no | — |
| Hostile enemy zones (Spitter pools) | no | — |
| Arena hazards (gas tanks, live floors, laser grids) | yes | the player who triggered the hazard; none for untriggered cyclic hazards (XP still given) |
| **Thrown or knocked enemies** (Gravity Gun, knockback lanes) | **yes**: a player effect, not an enemy attack | the thrower |

## Targeting and Threat
- Re-pick every 60 frames, and right away when the target goes out. Score = distance ÷ Threat, plus a crowding penalty. Rules: `combat-and-controls.md`.
- **Threat redirects melee and shooters alike.** Shooters only choose among players in line of sight and on screen.
- 1P: everything targets you, so Threat does nothing. 2–4P: the crowding penalty spreads pressure, and Threat pulls it toward the tank.

## The Director's build copies (final boss)
The copies keep the **behavior** of the team's top weapons (pattern, rate, range), but all their visuals use the **enemy language**: enemy hue, the reserved enemy bullet shape, no owner trails, no player element shapes. They don't apply elemental statuses to players (proposal); they deal damage only. Telegraph rules apply as normal.

## Ground hazards: friendly vs hostile (note for art-director)
Hue alone isn't enough (colorblind, 4 elements, 4 players). Proposal:
- **Hostile** zones (Spitter pools, boss floods): enemy hue, a **hard jagged or hazard-stripe edge**, slow pulse.
- **Friendly** zones (player acid and spore patches, Nitro puddles, Frostbite): element core color at lower opacity, with a **soft or dashed owner-color edge**.

The two edge styles are never shared. Art-director owns the final rule.

## Drops (decided)
- XP on every kill goes to every player, scaled per kill by player count (Q-052). There's nothing to pick up.
- Currency drops as a pickup for whoever grabs it, also scaled by player count (Q-052).
- Elites drop heals or rerolls more often (shared pickups). Revive charges never drop.

## Waves and biomes
Each biome mixes a few archetypes with its own variants. Wave composition belongs to difficulty-designer, using a threat cost per archetype.

## Open / TBD
- Threat cost per archetype (with difficulty-designer). Soft cap on enemy bullets on screen (difficulty).
- All wind-ups `(tune in prototype)`. Smallest test: 1 player, flat arena, a Lunger + Brute + Guard at 24 / 30 / 36 frames, logging dash success for 5 testers.

## Review notes

### 2026-11-03 whole-design review: **Revise** (full report: `docs/reviews/2026-11-03-whole-design.md`)
- Telegraph floor: Ascension 2 (−15%) takes 24 frames to ~20. Proposed: Normal ≈30 frames, absolute floor 24 no modifier can break.
- Bosses need resist flags for freeze, Shatter and Overload (owner call).
- The Director's copies of player builds must use enemy palette and bullet shapes. Enemy Turret vs player turret need different names and looks.
- Gravity-gun throws vs "enemy attacks don't hurt enemies"; does Threat also redirect enemy shooters?
- Friendly and hostile ground hazards look alike (Spitter pools vs player spore/acid patches): needs a shape/edge rule (art).

**Revision 2026-11-03:** resolved telegraph formula (Normal ≈30, absolute 24 floor) with per-archetype wind-ups, boss resist flags (plus elite proposal), Director copies in enemy visual language, Turret renamed Sentry, thrown enemies damage enemies, Threat redirects shooters too, hostile/friendly hazard edge proposal for art; still open: threat costs, enemy bullet soft cap, wind-up tuning, art's final hazard rule.
