# Enemies

Status: Draft (Biome 2 roster and the three Biome 1 additions: Proposed 2026-12-23) · Owner: combat-designer · Last updated: 2026-12-23

Units and frames: `combat-and-controls.md`. Numbers are proposals `(tune)`; values go in data (ADR-0003).

## Direction (decided)
- **All four behavior families** (Q-030): swarmers and chargers, telegraphed melee, ranged shooters, support and special.
- **Medium bullet density.** Shooters use simple patterns (spreads, bursts, lobs), and bosses push further. Attacks are built to be dashed through or around (universal dash).
- Every enemy has **one job** in a wave and reads by silhouette alone (`docs/art/`).

## Archetype roster (draft; lab-escape flavor)
| Family | Archetype | Job | Movement | Attack | Counterplay |
|---|---|---|---|---|---|
| Swarmers & chargers | **Crawler** | chaser: fill space | flow-field chase | contact | kite, area damage |
| | **Stalker** (new) | flanker: check your sides | circles to your side or back | short telegraphed rush | turn toward it, or let autos cover your back |
| | **Lunger** | chaser: punish standing still | chase, then telegraphed dash | dash contact | sidestep or dash the lunge |
| | **Bloater** | area denial on death | slow chase | bursts on death or contact | kill at range, don't melee |
| Telegraphed melee | **Brute** | tank: anchor, zone control | slow, heavy | wind-up sweep (arc) | step out of the arc, punish the recovery |
| | **Slammer** | break up groups | waits at mid range, leaps to where you stood | ground-slam circle | keep moving or dash out; split from teammates; push it out of the air |
| Ranged | **Guard** | ranged: basic pressure | keeps mid-range | 3-round burst | strafe, use cover |
| | **Sniper drone** | ranged: force movement | hovers at the screen edge | laser sight → heavy shot | break line of sight, dash on the flash |
| | **Spitter** | area denial | keeps 7–10 u away, slow | lobbed acid that leaves a pool | keep moving, or go and get it: it can't lob inside 3 u |
| | **Sentry** (renamed from Turret) | ranged: static threat | none (spawned or placed) | rotating spread | flank it, aimed shots from range |
| Support & special | **Shield projector** | support: protect | follows a pack | bubble on nearby enemies | focus it first; Overload strips it |
| | **Mender** (was Medic bot) | support: sustain | stays 8–11 u back | heal cord to one enemy | priority target; the cord points at it |
| | **Splitter** | make where you kill matter | slow chase | three Splitlings on death | kill it inside your reach, or far away |
| | **Burrower** | ambush | tunnels (can't be hit), surfaces under players | surface burst, then 100 f exposed | watch the dirt trail, step off the crack |
| | **Hive Node** | spawner | static | 2 Crawlers every 240 f, 4 alive at most | push out and kill it |
| | **Snare Vine** (new) | trap: a floor to respect | static | lash, then a 90 f leash (you can still move, aim and shoot) | dash breaks it; so does killing the Vine |

One spec each in `content/enemies/`. Biome 2 additions: Burrower, Splitter, Hive Node, Mender, Snare Vine. Carried over from Biome 1: Crawler, Stalker, Lunger, Brute, Spitter, Slammer.

The **Sentry** never shares a name or silhouette with the player's **Auto-Turret** (`weapons.md`). Proposal for art: Sentry = squat dome with an enemy-hue lens; Auto-Turret = tripod with owner-color trim.

**Elite modifiers.** An elite carries the tag `enemy:elite` plus one trait from the **`elite-traits` registry** (`elite-trait/<id>`; traits are registry IDs, not tags, so new ones are data). One trait per elite (Ascension 1 adds a second). Invalid rolls reroll; each enemy spec lists its exclusions.
- **Slice traits (M1):** `armored` (`elite-armored.md`: +6–10 armor, total cap 15), `hasted` (`elite-hasted.md`: movement only, never wind-ups; in the enemy speed pool, ≤ 5.4 u/s) and `explosive` (`elite-explosive.md`: 30 f committed death fuse with a ring decal).
- **Biome 2 trait (Proposed 2026-12-23):** `regenerating` (`elite-regenerating.md`: heals 5% a second after 90 f without damage; any hit or damage-over-time tick stops it).
- **Later candidate:** splitting. Shielded was cut for the slice (Q-071).
- **Elite exclusions, new enemies:** hasted not on Hive Node, Snare Vine; regenerating not on Crawler, Stalker, Bloater, Burrower, Hive Node, Snare Vine, Sentry, Mender; Splitlings and a Node's Crawlers are never elites.
- **Base package** (`elite-armored.md`): HP **×2.25** (range 2.0–2.5, `difficulty.md` G23), 1.2× size (attack shapes never scale), resists per the table below.
- **Spawning** (`difficulty.md` G23): base elite chance **4%** per spawned enemy in Biome 1 (range 2–6%); an elite costs **×3 threat** (`eliteThreatMult`, range 2–4), so elites replace pressure instead of adding it.

## Telegraph rules
**Timing:** `wind-up = max(24, base × difficulty mult × ascension mult)`.
- **Normal ≈ 30 frames** is the baseline for the quickest dash-able attack.
- **Absolute floor: 24 frames.** No difficulty, ascension, elite trait or boss phase can break it.
- Difficulty multipliers belong to `difficulty.md`. Example: Ascension 2 (−15%) turns 30 into 26, and anything that would drop below 24 clamps to 24.

Every non-contact attack has:
- a wind-up,
- a danger shape drawn on the ground for the whole wind-up (emissive through fog and power cuts; floods never cover it),
- an audio cue,
- a recovery of **≥ 30 frames** after heavy attacks (the punish window). Attack data field **`heavy`** (bool, default false); lint: `heavy: true` ⇒ recovery ≥ `heavyRecoveryMinFrames` 30 (G17, `combat-and-controls.md`). The table below marks the slice's heavy attacks.

**Enemies don't start a telegraph while off screen** (shared rule below). An attack that's already winding up finishes. Enemy bullets fly at **6–12 units/s**. The only faster shot is the Sniper's, which is telegraphed. Enemy bullets **pass through** a dashing player's i-frames (never destroyed) and can't hit that player afterwards (G11, shared rules below).

**Attack data, not tags** (registered, `interactions.md` §1). Enemies carry no `delivery:` or `effect:` tags (no `effect:support` either; it's player-side only). Each attack entry has:
- `form`, from a registry: `contact`, `bullet`, `beam`, `area` or `strike`.
- `damageKind`: `hit` or `zone`. This decides whether dash i-frames apply (`combat-and-controls.md`).
- `targeted` (bool): only targeted attacks are reduced by Threat DR (Bulwark).

| Archetype | Attack | Wind-up at Normal (frames) | Danger shape | `form` | `damageKind` | `targeted` | `heavy` |
|---|---|---|---|---|---|---|---|
| Crawler | contact | — (low contact damage) | — | contact | hit | yes | false |
| Lunger | lunge | 36, then 30 recovery | line, 5 units | strike | hit | yes | **true** |
| Bloater | death/contact burst | 30 fuse (swells) | circle, r 2.5 | area | hit | no | false |
| Brute | sweep | 42, then 40 recovery | 120° arc, r 3 | strike | hit | yes | **true** |
| Stalker | rush | 30, then 30 recovery | line, 5 × 0.8 units | strike | hit | yes | false |
| Slammer | leap + slam | 45 (crouch 15 + air 30; landing circle from frame 0), then 50 recovery | circle, r 3 | area | hit | yes | **true** |
| Guard | 3-round burst | 30 (muzzle glow) | short aim line | bullet | hit | yes | false |
| Sniper drone | heavy shot | 72 (laser 60 + flash 12), then 60 recovery | laser line (sight only) | bullet | hit | yes | **true** |
| Spitter | lob | 30, then a landing circle for the 40 f flight (never under 30) | circle r 1.5 → pool | area | hit, then a zone (pool lasts 240) | no (it hits a spot) | false |
| Sentry | rotating spread | 30 spin-up; turns ≤ 60°/s | spread fan | bullet | hit | yes | false |
| Splitter | splits on death | splits are harmless for their first 12 frames | — | contact | hit | yes | false |
| Burrower | surface burst | 42 (crack decal; can't be interrupted, so it's longer), then 100 exposed | circle, r 2 | area | hit | yes | **true** |
| Hive Node | brood | 30 (vent glow), then 30 f spawn markers | — | — | — | — | — |
| Mender | heal cord | 45 (glow, dotted line) | — (not a danger shape) | — | — | — | — |
| Snare Vine | lash, then leash 90 | 36, then 40 recovery | line, 5 × 0.9 units | strike | hit | yes | **true** |

### Telegraph vs hit: three layers (M3 F19; Proposed, combat side)
F19: "attack indicators and the attacks should be clearly visually distinct." In the M3 build the brightest moment of an attack is the **telegraph's** last-6-frame white flash; then the decal vanishes and the hit itself draws nothing (only Sentry and Sniper show a firing state). So the warning looks like the hit, and the hit looks like nothing. Combat rule: every telegraphed attack shows **three layers that never share a style**, switching on exact frames. Art-director owns the looks; these are the timings and the contract.

| Layer | Frames | Shape and style (contract) |
|---|---|---|
| **Warning** (telegraph) | wind-up start → impact − 1 | **Flat on the ground**, the exact hit area. Edge at full strength from frame 0; fill ≤ 35% opacity grows toward the impact. **Last 6 f: the edge pulses white, the fill doesn't** (recommendation to art: today the whole shape flashes white, style guide §7). Never drawn on the impact frame |
| **Hit** (active) | impact → impact + the attack's active frames (table below); one-tick hits show for 6 f | **Raised and solid** (0.3–1.0 u above the ground, α ≥ 0.85), white-hot core + hostile red, ≥ 2× the warning fill's brightness. It moves the way the attack does (a blade sweeping, a ring expanding, a body streaking). Same footprint as the warning, never bigger |
| **Spent** | 8 f after the hit | the outline only, desaturated grey, α 0.4 → 0. Never filled, never hostile red: "it already happened" |
| **Cancelled** (interrupt rule) | 6 f | break fade + fizzle cue (shared rule below); no hit layer |

| Attack | Hit layer | Frames |
|---|---|---|
| Brute sweep | a solid blade arc sweeping across the 120° arc, edge to edge | 6 |
| Lunger lunge | body streak + afterimage along the path | the dash: 5 u ÷ 25 u/s = 12 |
| Stalker rush | as Lunger, thinner | 5 u ÷ 18 u/s = 17 |
| Snare Vine lash | the arm snaps out along the line, then the cord stays | 6 |
| Bloater / explosive elite burst | shockwave ring, r 0 → 2.5 | 6 |
| Slammer slam | shockwave ring r 0 → 3, plus dust | 6 |
| Burrower burst | debris burst, r 0 → 2 | 6 |
| Spitter lob | impact splash r 1.5, then the hostile pool (zone style) | 6 |
| Sniper shot | thick hard beam (style guide §6) | 4 |
| Guard burst, Sentry fan | muzzle flash per round; the bullets are the hit. Sentry's decal ends at the first volley (M1 C6) | 3 per round |
| Bosses, mini-bosses, arena hazards | the same three layers (level-boss-designer applies it per pattern) | per spec |

- **Audio** (note for audio-designer): the warning cue plays at wind-up start (built); add a separate **impact** cue at the hit frame (a short thud or crack, not the rising warning tone), priority just under the warning cue, max 4 voices.
- **Sim contract:** one new event when a telegraph reaches its impact tick (landed) or is removed before it (cancelled), so the client and audio don't guess (build list).
- **Co-op:** unchanged; every player sees every layer. Players' own hit VFX never use the raised white-hot + hostile red style.
- Smallest test: 1 player, flat arena, a Brute + Lunger + Bloater on loop; ask "warning or hit?" on 20 paused frames (pass ≥ 19/20), then the dash-success log from "Open / TBD".

## Shared enemy rules (G14)
These used to live only in content specs. They apply to every enemy unless a spec says otherwise; values are data (`(tune in prototype)`).

**Interrupt rule** (registered as an `interactions.md` §6 row; the source of truth). A shown telegraph either lands exactly as shown or visibly breaks. It never shortens.

| Event during a wind-up | Result |
|---|---|
| Freeze or stun starts | **Cancelled**: the shape breaks (6 f fade, no white flash) with a fizzle cue. No recovery. After the control ends, a **30 f re-arm**, then any new wind-up starts from frame 0 |
| Forced move ≥ 0.5 u (knockback, pull, throw) | Same as freeze/stun |
| Forced move < 0.5 u | Continues; the shape stays attached to the body, direction unchanged |
| Chill, haste, any speed change | Never alters a shown wind-up (movement only) |
| Target goes out | Finishes on the locked direction (no retarget mid-telegraph) |
| Death | Cancelled. Committed fuses (Bloater, explosive husk) are the only exception |
| During active frames | Freeze/stun stops the attack in place; a forced move ends it |

Elites are still interrupted (control durations ×0.5). Bosses never are (§ resist table). Displace-immune enemies (Sentry) are only interrupted by freeze/stun.

| Rule | Value | Notes |
|---|---|---|
| **Committed fuses** | Bloater and explosive-elite fuses (30 f) ignore freeze, stun, knockback and death once started; the husk is untargetable, not solid, doesn't block shots | frozen, Shatter and reaction kills use the same fuse |
| **Burst grace** | A player hit by any death/fuse burst ignores further death/fuse bursts for **30 f** (was 12 f). Other damage is unaffected | covers DoT-staggered mass deaths (ticks every 6 f): ≤ 2 bursts per player per mass-death event (QA C6, G15) |
| **"On screen"** (G13) | An enemy is on screen when its **centre is ≥ 1 u inside the sim's camera frame** this tick (`onScreenInset` 1.0, data; the frame the hard wall uses). One test for telegraph start, fuse start and a shooter's own on-screen check (Sniper included). The **danger shape may extend past the frame** (a Brute arc at the edge) | `combat-and-controls.md` Enemy damage rules; tech-architect confirms the rendered camera never lags the sim frame by more than the inset |
| **Off-screen fizzle** | No telegraph or fuse **starts** unless the enemy is on screen (above). A fuse that would start when the centre is not ≥ 1 u inside the sim frame fizzles (puff, no burst). One already running finishes, even if the camera moves | |
| **Attack tokens** | Attack data **`tokensPerTarget`**: **Lunger 2**, **Guard 3**, **Sniper laser 1** per target player. A wind-up needs a free token on its target, held until the active frames end or the attack is cancelled. Without one, the enemy keeps moving and retries (proposal: every 10 f); it never attacks early | enemy data, not wave data (`difficulty.md` G23); per player, so counts don't change with player count; 1P gets the tightest limit |
| **Shared token group `pin`** (Proposed 2026-12-23) | Slammer, Burrower and Snare Vine share **1** token per player: only one of the three attacks a player at a time, and a leash keeps the token until it ends. Needs a `tokenGroup` field in behaviour data | a leash never overlaps a big circle aimed at the same player (`snare-vine.md`) |
| **Children** (Proposed 2026-12-23) | Splitlings and a Hive Node's Crawlers: no XP, no currency, no elite roll, not counted for Purge quotas; they do count for the alive cap and set off on-kill effects | nobody farms a spawner |
| **Per-type caps** | Enemy data **`maxAlive`** per run player count; counts **alive** enemies of the type. Waves may lower a type cap, never raise it. A purchase that would break it picks another affordable type, else waits (`difficulty.md` G23) | values below |
| **Alive cap** | Every live enemy counts, **including rising Sentries** and bubbled enemies; husks mid-fuse, enemy bullets and player summons/deployables don't. At the cap, spending **pauses** (no banking). Spawns ≥ 8 u from every alive player (`minPlayerDistance`, range 6–10) | `difficulty.md` G23; cap proposal 120 / 160 / 200 / 240 for 1–4P (art's squint test sets it) |
| **Elites** | HP **×2.25** (2.0–2.5); cost **×3 threat**; base chance 4% (Biome 1) | `difficulty.md` G23 |
| **Enemy move speed** | One additive pool (chill, haste, difficulty mods; `interactions.md` §5.1), ≥ 0.5 × base, ≤ 5.4 u/s; freeze/stun → 0. Movement only, never wind-ups, attack timers or bullet speed | bosses: chill part ≥ −30% |
| **Frozen enemies don't block players** | Frozen bodies are not solid to players (registered, §6) | stops a Cryo build walling its team in at the camera wall |
| **Enemy actions vs the cascade** | Enemy attacks and death bursts are outside the player cascade queue and never hurt enemies (`interactions.md` §3) | thrown enemies are a player effect (see "Who hurts whom") |
| **Contact damage** (G12) | Repeat delay **per enemy, shared across players**: after touching anyone, an enemy deals no contact damage to anyone for `contactCooldownSeconds` (default 0.5 s = 30 f, enemy data); one player per contact (first in slot order it overlaps). **Player-side grace:** after a contact hit, further contact hits on that player are ignored for `contactGraceFrames` **10** (6–12); contact only, and ignored contacts don't consume the enemy's delay | caps a pinned player at one contact hit per 10 f however many enemies overlap (`combat-and-controls.md`) |
| **Dash i-frames** (G11) | One-shot hits (bullets, Sniper shot, bursts): an ignored bullet **passes through** (not destroyed) and can never hit that player afterwards; a burst checked on an i-frame is spent for that player. Multi-frame hits (Brute sweep, Lunger dash body, contact) are checked every active frame: still overlapping after the i-frames → it hits then; each attack instance hits a player at most once | `combat-and-controls.md` I-frames vs enemy attacks. Bullets never become a shield |
| **Heavy attacks** (G17) | `heavy: true` ⇒ recovery ≥ 30 f (lint). Slice: Brute sweep, Lunger lunge, Sniper shot. Not heavy: Guard burst, Sentry fan, contact, death bursts | `heavyRecoveryMinFrames` in data |

**Slice per-type caps and threat costs** (proposals; difficulty-designer sets final values):

| Archetype | `maxAlive` 1P / 2P / 3P / 4P | Threat cost (elite ×3) |
|---|---|---|
| Crawler | none (alive cap only) | 1 |
| Lunger | 8 / 12 / 16 / 20 | 2–3 |
| Bloater | 6 / 8 / 10 / 12 | 3–4 |
| Brute | 3 / 4 / 5 / 6 | 7–9 |
| Guard | 8 / 11 / 14 / 16 | 2–3 |
| Sniper drone | 2 / 3 / 3 / 4 | 3–5 |
| Shield projector | 2 / 2 / 3 / 3 | 5–7 (4 bubble targets) |
| Sentry | 2 / 3 / 3 / 4 | 5–7 |
| Stalker | 5 / 8 / 11 / 14 | 2 |
| Spitter | 3 / 4 / 5 / 6 | 3–4 |
| Slammer | 2 / 3 / 4 / 5 | 4–7 (start 6) |
| *Biome 2:* Burrower | 3 / 5 / 6 / 8 | 3–4 |
| Splitter (Splitlings: 0) | 5 / 7 / 9 / 11 | 4–6 (start 5, children included) |
| Hive Node (its Crawlers: 0) | 1 / 2 / 2 / 3 | 7–9 (start 8, brood included) |
| Mender | 2 / 2 / 3 / 3 | 3–5 (start 4) |
| Snare Vine | 2 / 3 / 4 / 5 | 3 |

## Resist flags: elites and bosses (`enemy:boss` includes mini-bosses)
Mirror of `interactions.md` §5.8, which is the source of truth (`resist.*` data fields). Per-boss data may tune values, but not the "never freezes / no stun" lines, without a review.

| Effect | Normal enemy | `enemy:elite` | `enemy:boss` |
|---|---|---|---|
| Freeze | full (§4.4: 5 chill stacks, 60 f base, re-freeze lockout) | duration ×0.5; lockout as normal | **never freezes**. At the freeze threshold it becomes **Frosted**: chill slow held at max (movement only, chill part ≥ −30%) for 60–120 f (90), counts as frozen for Shatter, then the re-freeze lockout |
| Stun (Overload, shock stuns) | full | duration ×0.5 | **none**: at most a 6 f flinch visual, never shifts attack timers |
| Shatter | needs frozen | needs frozen | needs **Frosted**; damage **×0.5**; per-boss Shatter cooldown **2 s** (instead of the shared 0.5 s) |
| Overload | stun + full shield strip | stun ×0.5 + full strip | no stun; burst damage; strips **25–50% (50)** of the boss's own shield; adds' bubbles strip fully |
| Knockback / pull / throw | full (Sentry: `resist.displace: immune`) | distance ×0.5 | immune |
| Wind-up interrupt | yes | yes | **never** |
| Armor shred (corrode, Thermal shock) | full, floor 0 | full, floor 0 | full, floor 0 |

Shield projectors never bubble `enemy:boss`.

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
Each biome mixes a few archetypes with its own variants. Wave composition belongs to difficulty-designer, using the threat costs in "Shared enemy rules" (slice proposals).

### Not everything walks at you (Proposed 2026-12-23, playtest H4)
**Rule from Biome 2 on: at most half of a wave's threat walks straight at the player**, and at most **8 enemy types** in one wave (readability). Straight walkers: Crawler, Lunger, Bloater, Brute, Splitter, and half of a Hive Node's cost (its brood).

- **Biome 2 wave mix:** the wave table in `content/biomes/overgrown-labs.md` (25–45% straight walkers by threat). It counts the Slammer as one; since 2026-12-23 it keeps range instead.
- **Check head count too.** H4's 71–84% was measured by spawn weight, and Crawlers are cheap: 40% of the threat can still be half the bodies on screen.
- Nest waves (Lockdown): Hive Nodes are the vents, with their own brood off, and none are bought from the budget. Hold: Spitter `maxAlive` 2 / 3 / 3 / 4, no Snare Vine within 4 u of a zone.

## Open / TBD
- Final threat costs (difficulty-designer; slice proposals above). Soft cap on enemy bullets on screen (difficulty).
- Alive cap final value (art squint test, `difficulty.md`).
- Token retry interval (10 f proposal) `(tune in prototype)`.
- All wind-ups `(tune in prototype)`. Smallest test: 1 player, flat arena, a Lunger + Brute + Guard at 24 / 30 / 36 frames, logging dash success for 5 testers.
- Burst grace smallest test: 1 player with a Bone Saw, 40 Crawlers + 8 Bloaters, Combust kills; log bursts taken per mass-death event (pass ≤ 2).

## Review notes

**Revision 2026-12-23 (playtest H4 + Biome 2):** Stalker, Spitter and Slammer specs (Biome 1); Burrower, Splitter, Hive Node, Mender and Snare Vine specs (Biome 2); `elite-trait/regenerating`; roster, telegraph, cap and cost tables; the `pin` token group, the "children" rule and the "at most half walks at you" rule. Asks: **systems-designer** registers the leash (first enemy effect on player movement), children, enemy healing, `pin` and the new trait in `interactions.md`; **level-boss-designer** keeps static enemies off hazards and collapsing cells, and spore vents flat so they don't read as Hive Nodes; **difficulty-designer** owns the mix and biome HP multiplier; **balance-analyst** checks on-kill items against Splitlings and broods; **art-director** picks the Mender cord colour.

**Revision 2026-11-13 (M3 playtest F19 / C11, combat side):** new "Telegraph vs hit: three layers" section: warning (flat, edge-only white pulse in the last 6 f), hit (raised, solid, white-hot, per-attack active frames), spent (grey outline, 8 f), cancelled (as before); impact cue note for audio-designer; a landed/cancelled telegraph event for the sim. For art-director: this asks you to change style guide §7 "the last 6 frames flash white" to an edge-only pulse; the looks are yours.

### 2026-11-03 whole-design review: **Revise** (full report: `docs/reviews/2026-11-03-whole-design.md`)
- Telegraph floor: Ascension 2 (−15%) takes 24 frames to ~20. Proposed: Normal ≈30 frames, absolute floor 24 no modifier can break.
- Bosses need resist flags for freeze, Shatter and Overload (owner call).
- The Director's copies of player builds must use enemy palette and bullet shapes. Enemy Turret vs player turret need different names and looks.
- Gravity-gun throws vs "enemy attacks don't hurt enemies"; does Threat also redirect enemy shooters?
- Friendly and hostile ground hazards look alike (Spitter pools vs player spore/acid patches): needs a shape/edge rule (art).

**Revision 2026-11-03:** resolved telegraph formula (Normal ≈30, absolute 24 floor) with per-archetype wind-ups, boss resist flags (plus elite proposal), Director copies in enemy visual language, Turret renamed Sentry, thrown enemies damage enemies, Threat redirects shooters too, hostile/friendly hazard edge proposal for art; still open: threat costs, enemy bullet soft cap, wind-up tuning, art's final hazard rule.

### 2026-11-03 systems-designer (M1 Issue 1, registration; `interactions.md` §1, §4.4, §5.1, §5.8, §6)
- **Resist table:** `interactions.md` §5.8 now holds one aligned table. It adopts your elite column (freeze/stun ×0.5, knockback ×0.5) and "boss never freezes, chill ≥ −30%"; adds **Frosted** (boss at the freeze threshold counts as frozen for Shatter, from `levels-and-bosses.md`) instead of "Shatter on max chill", and a 2 s per-boss Shatter cooldown. Please align the "Bosses: resist flags" table (combat-designer).
- **Enemy attacks carry no `delivery:` tags.** Data fields instead: `form` (registry: `contact`, `bullet`, `beam`, `area`, `strike`), `damageKind` (`hit` | `zone`), `targeted` (bool, for Threat DR). The "Damage kind" column maps to `damageKind`.
- **Elite traits** are an `elite-traits` registry (`elite-trait/<id>`), not tags; `enemy:elite` stays.
- **Registered from the specs:** the interrupt rule (`lunger.md`; freeze, stun or forced move ≥ 0.5 u cancels, 30 f re-arm), burst grace 12 f and off-screen fizzle (Bloater, explosive), frozen enemies don't block players (`crawler.md`), `resist.displace: immune` (Sentry), one enemy move-speed pool (chill + haste + difficulty, ≥ 0.5 × base, ≤ 5.4 u/s). Suggest moving the interrupt rule and burst grace into this doc's body.

### 2026-11-03 qa-lead (M1 QA plan, `docs/qa/test-plans/m1-combat-feel.md`)
- **G13 "on screen" (decision):** for telegraph start and fizzle, is it the centre (Bloater), the whole body, or ≥ 1 u inside the frame (Sniper)? And what about a Brute arc that reaches past the frame edge? Issue 7's property test needs one definition.
- **G14 (alignment):** burst grace, off-screen fizzle, attack tokens (Lunger 2, Guard 3, 1 laser per player) and per-type on-screen caps live only in content specs; the interrupt rule is now an `interactions.md` §6 row. The "Bosses: resist flags" table still shows the old values (§5.8 now has Frosted, no boss stun, and a 25–50% boss shield strip).
- **G15:** burst grace is 12–30 f in data (balance wants 30). QA checks ≤ 2 bursts per player per mass-death event.
- **G17:** "recovery ≥ 30 f after heavy attacks" can't be linted without a per-attack `heavy` field (or a list).

**Revision 2026-11-04:** new "Shared enemy rules" section (G14): interrupt rule table (pointer to §6), committed fuses, burst grace 30 f (G15), off-screen fizzle, attack tokens (Lunger 2, Guard 3, 1 laser per player), per-type caps (now counting alive enemies) with slice threat costs, enemy speed pool, frozen-don't-block, contact. Attacks use `form` / `damageKind` / `targeted` data fields plus a Heavy column, with no `delivery:` or `effect:support` on enemies. Resist table aligned with §5.8 (Frosted, no boss stun, ×0.5 boss Shatter with a 2 s cooldown, 25–50% boss shield strip, interrupt row). Elite paragraph points to the `elite-traits` registry and the 3 slice traits. Still open: G11, G12, G13, G17 (heavy flag proposed as a bool), G23.
**Revision 2026-11-04 (gaps):** applied QA gap decisions G11, G12, G13, G17, G23: bullets pass through i-frames; shared contact delay + 10 f grace; on-screen = centre ≥ 1 u inside the sim frame; `heavy` field + lint (Lunger lunge now heavy); `maxAlive` / `tokensPerTarget` data names; alive-cap rules (rising Sentries count); elite HP ×2.25, ×3 threat, 4% chance.
