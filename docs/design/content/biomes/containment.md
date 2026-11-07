# Biome: Containment (Biome 1)

Status: Proposed · Owner: level-boss-designer · Last updated: 2026-11-06

Cell blocks and security checkpoints; the first biome of the run (`levels-and-bosses.md`). Units: 1 u = 1 m, frames at 60 fps. Arena coordinates are centred on (0, 0), x to the east, y to the north. **Spawn budgets, soft and hard limits, wave timings, pool weights and elite chances are TBD (difficulty)**: `docs/design/content/waves/m3-wave-types.md`. Biome time budget: ~11.7 min (`difficulty.md`).

## Purpose
Teach the game's language one piece at a time, then test it all at the boss:
| What the biome teaches | Where | Tested by the Lockdown AI |
|---|---|---|
| Kite and kill (autos do the work) | W1 Survive, W2 Purge | adds in every zone |
| Shoot objectives from range | W3 / W5 Lockdown | terminals across doors |
| Burst a marked target | W3 / W5 Hunt | the core window |
| Dash across lines, through rings; kill turrets | Warden Unit | Sweep laser, Purge ring, Turret deploy |
| Hold a position under pressure, split or stack | W4 Hold | sync across zones, live floor |
| Move as a team under a closing arena | W5 Escape | door seals, segment drops |

Hazard theme: security doors, turrets, quarantine gas. **Laser grids are left out of M3** (one more variable in every arena; candidate for a later modifier).

## Slots
`W1  W2  [CHOICE 1]  W3  MINI-BOSS  W4  [CHOICE 2]  W5  BOSS`, shop after every fight (`core-loop.md`).

| Slot | Fixed / choice | Wave type | Arena (layout) | Enemy pool (new in **bold**) | Budget, limits, timing |
|---|---|---|---|---|---|
| W1 | fixed | Survive | cellblock-a (vents) | **Crawler, Guard, Lunger** | TBD (difficulty) |
| W2 | fixed | Purge | cellblock-a (vents) | Crawler, Guard, Lunger, **Bloater** | TBD (difficulty) |
| Choice 1 | vote in the break after W2 | — | — | — | — |
| W3 | branch | Hunt / Lockdown / Survive | see Choice 1 | see Choice 1 | TBD (difficulty) |
| Mini-boss | fixed (never a branch) | Mini-boss | warden-yard | Warden Unit + **Sentry** (its deploys), Crawler, Guard | TBD (difficulty); `warden-unit.md` |
| W4 | fixed | Hold (2 zones) | checkpoint (hold) | Crawler, Guard, Lunger, Bloater, Brute, **Sniper drone**, Shield projector, Sentry | TBD (difficulty) |
| Choice 2 | vote in the break after W4 | — | — | — | — |
| W5 | branch | Escape / Lockdown (hardened) / Hunt | see Choice 2 | see Choice 2 | TBD (difficulty) |
| Boss | fixed | Biome boss | lockdown-core | Lockdown AI + adds per phase | `lockdown-ai.md` |

W4 is a fixed Hold because it's the only type that practises "split or stack in zones" before the boss. **Every type is reachable** (Survive W1, Purge W2, Hunt C1/C2, Lockdown C1/C2, Hold W4, Escape C2), but one run plays five of the six (open question 1).

## Choice points
Each branch = wave type + reward. Vote rules: `core-loop.md`. Reward sizes: systems-designer / balance-analyst. A wave that hits its hard limit loses its branch reward (`difficulty.md`).

**Choice 1 (picks W3): 3 branches**
| Branch | Wave | Reward | Enemy pool | Why this pairing |
|---|---|---|---|---|
| A | **Hunt**: 1 marked elite target (cellblock-a, hunt) | **Bonus item** | target: elite **Brute** (or elite Guard if the Brute cap is hit); escorts: Crawler, Lunger, Guard, **Shield projector** (bubbles the target: kill it first) | risky burst wave, concrete prize |
| B | **Lockdown**: 4 vents (checkpoint, lockdown-4) | **Extra money** | from vents: Crawler, Lunger, Guard, Bloater | many vent kills; teaches range for the boss |
| C | **Survive** (cellblock-a, vents) | **Normal** | Crawler, Lunger, Guard, Bloater, **Brute** | the safe pick for a team that's behind |

**Choice 2 (picks W5, the last wave before the boss): 3 branches, 2 in solo**
| Branch | Wave | Reward | Enemy pool | Valid when |
|---|---|---|---|---|
| A | **Escape** (freight-dock) | **Extra XP** | pursuers: Crawler, Lunger, Bloater; Guards from the band vents | always |
| B | **Lockdown (hardened)**: 5 vents, higher elite chance (checkpoint, lockdown-5) | **Special shop** | Crawler, Lunger, Guard, Bloater, Brute, Shield projector, Sentry, Sniper drone | always |
| C | **Hunt**: 2 marked elite targets at once (cellblock-a, hunt) | **Exchange** | targets: elite Brute + elite Guard; escorts: the full pool | **2+ players only** (hidden in solo, story 61) |

The Special shop lands right before the boss (the strongest prep, paid for with the hardest wave). Pairings follow `core-loop.md` except Extra money (with Lockdown, not Purge, since W2 is the fixed Purge) and Extra XP (with Escape, since wave modifiers are out of M3).

## Arenas
**Pool: 3 wave arenas + 1 per boss = 5** (resolves the `levels-and-bosses.md` TBD; open question 2). A wave arena has **layouts**: named overlays (vent sockets, zones, targets, gas steps, pad) the wave type picks, so new wave types reuse geometry as data. All fit F (46 × 33; playable ≤ 41 × 26). Waves use the dynamic camera (≥ 60% of the arena on screen); boss slots use the fixed arena-fit camera.

| Wave type | Arena | Layout | Layout rule (`levels-and-bosses.md`) |
|---|---|---|---|
| Survive, Purge | cellblock-a | `vents` | spawns only through vents inside F |
| Hunt | cellblock-a | `hunt` | targets spawn visibly inside F; escorts from vents |
| Hold | checkpoint | `hold` | 2 zones ≤ 0.6 F apart, never on hazard cells |
| Lockdown | checkpoint | `lockdown-4` / `lockdown-5` | 3–5 vents inside F; one only by aimed range or a short walk past cover |
| Escape | freight-dock | `escape` | gas steps toward an exit pad inside F |
| Mini-boss | warden-yard | — | `warden-unit.md` |
| Boss | lockdown-core | — | `lockdown-ai.md` |

### cellblock-a (exists: `game/content/base/arenas/cellblock-a.json`, 41 × 26)
Purpose: the open fighting floor. Cover breaks Guard lines; each pocket behind a wall has a vent next to it.
```
+-----V5----------------------------------------+   P  = pillar 2x2, cover (blocks shots)
|            =====W1=====                       |   W1 = wall (0, 8) 10x1, cover
V1                                    ===W3=== V3   W2 = wall (-14, -7) 6x1, W3 = wall (14, 7) 6x1
|         P        H1                           |   R  = railing (0, -8) 4x1: blocks movement, not shots
|   H2                              H3          |   V  = spawn vents (inside F)
|                            P                  |   H  = Hunt target sockets
V2  ===W2===            --R--                  V4
+-----------------------------------V6----------+
```
| Feature | Players | Enemies | Blocks aimed shots? | Changes between waves? |
|---|---|---|---|---|
| Pillars, walls (cover) | hide from Guards | path around | yes (lobs arc over) | no |
| Railing | blocks movement | blocks movement | no | no |
| Vents V1–V6: (−20.5, 8), (−20.5, −8), (20.5, 8), (20.5, −8), (−6, 13), (6, −13) | 30 f spawn marker, ≥ 8 u from players | spawn here | — | no |
| Hunt sockets H1–H3: (0, 4), (−13, −1), (13, 1) | the target spawns at the socket farthest from the team centroid that is ≥ 8 u from every player, with a 60 f marker ring | escorts from vents | — | per wave |

Pathing: the pockets north of W1, south of W2 and north of W3 each have a vent within ~6 u (V5, V2, V3), so they're never quiet. Corners are reachable from two vents and in Guard lines. Watch: Crawlers bunching on the railing's ends (flow-field test).

### checkpoint (new, 41 × 26)
Purpose: a security checkpoint. Hold zones with a bench on one side (cover against Sniper drones while you stand in the zone); a walled pocket in the SE hides the far vent.
```
+---------------------V2--------------------------+   A, B = Hold zones r 3: A (-9, 1), B (8, 4); 17.3 u apart
|                                  ==bB==   V5*   |   bA = bench (-9, -3) 4x1, bB = bench (8, 8.5) 4x1 (cover)
V1                                 ( B )           |   K  = pocket wall y = -5, x 8 to 20.5 (cover)
|        ( A )                                     |   V1 (-20.5, 9), V2 (2, 13), V3 (-10, -13),
|        ==bA==                                    |   V4 (20.5, -9.5) in the pocket, V5* (20.5, 6) lockdown-5 only
|                              KKKKKKKKKKKKKKKKKKKK|
|                              (mouth)        V4   |
+-------------V3-----------------------------------+
```
| Feature | Players | Enemies | Blocks aimed shots? | Changes between waves? |
|---|---|---|---|---|
| Benches bA, bB (cover) | break Sniper and Guard lines next to a zone | path around | yes | no |
| Pocket wall K (cover) | hides V4 | path around | yes | no |
| Hold zones A, B (`hold`) | charge while a player who isn't out stands inside; **both must fill**; each needs half the wave's charge, so a solo player alternates without a longer wave | target the zones (spawns aimed at zones) | — | Hold only |
| Vents as Lockdown targets (`lockdown-4`: V1–V4; `lockdown-5`: + V5) | shoot shut; aimed and auto weapons (auto at low priority) | spawn until shut | — | Lockdown only |

**The far vent (V4):** from the main floor it has clear line of sight only through the pocket mouth (x ≈ 8, y −5.5 to −13), **12.5–15 u away: aimed range** (Railgun 15). Autos (~11 u) need a **1.5–4 u walk into the pocket mouth**, past the wall's end where Guards have a crossfire. Verify in the greybox by measuring line of sight and distance from every main-floor cell (property test).

Pathing: the pocket (12.5 × 7.5) opens only to the west through a 7.5 u mouth: wide enough that it's not a chokepoint, and V4 sits inside it. After V4 is shut (Lockdown) the pocket corner is in Guard lines from the mouth; nothing in the pocket helps an objective, so camping it gains nothing. Zones A and B never touch the pocket.

### freight-dock (new, 41 × 24)
Purpose: Escape. Quarantine gas pushes the team east to the freight lift.
```
x:  -20.5     -11      -3       5        14   20.5
    +-V3-------|--------|--V5----|--------|------+
    V1  [c1]   |        |  [c3]  |        | +--+ |   S1..S4 = gas steps (the cells west of each line seal)
    |    S1    |   S2   |   S3   |   S4   | |XX| |   XX = exit pad (17.5, 0), 5x5; ring r 3.5
    V2         | [c2]   |        |  [c4]  | +--+ |   c1..c4 = crate stacks 2x2, destructible cover
    +-V4-------|--------|--V6----|--------|------+   V1 (-20.5, 6), V2 (-20.5, -6), V3 (-7, 12),
                                                     V4 (-7, -12), V5 (6, 12), V6 (6, -12)
```
| Feature | Players | Enemies | Blocks aimed shots? | Changes |
|---|---|---|---|---|
| Gas steps S1–S4: seal x < −11, < −3, < 5, < 14 | each step's cells get an animated striped decal **90 f** before sealing; sealed cells are gas: heavy `zone` damage per tick | pursuers take the same damage (untyped, no kill credit); high flow cost | no | 4 steps per wave; S4 reaches the pad's ring = soft limit (timing TBD, difficulty) |
| Exit pad | opens after S3; stepping on it = **exited**: locked on the pad, invulnerable, untargetable, still firing | ignore exited players | — | — |
| Crates c1–c4 (−15, 5), (−7, −5), (1, 6), (9, −6) | one per band, alternating sides: break Guard lines while retreating | path around; break under fire | yes (lobs arc over) | broken crates stay broken for the wave |
| Vents | pursuers spawn **only from vents at or behind the next front** (sealed or warned cells), so they come out of the gas | lure them through the gas | — | moves with the front |

Players start at (−14, 0). The wave ends when every player who isn't out has exited (out players come along). Pathing: no walls move, so nothing gets crushed or stuck; enemies inside gas path out across it (no route around). Revive markers snap out of gas (`levels-and-bosses.md`). After S4 only the pad strip (x 14–20.5) is open; its corners are pointless once the pad is open.

### warden-yard and lockdown-core
Specs in `warden-unit.md` (36 × 24, 4 breakable pillars, 4 gates) and `lockdown-ai.md` (40 × 26, 8 door segments, 4 terminals, core).

## Readability (with art-director)
| Element | Rule |
|---|---|
| Gas warning | animated diagonal stripes on the cells about to seal, enemy hue, for the full 90 f |
| Sealed gas | low drifting fog + **hard hazard-stripe edge** (hostile edge rule, `enemies.md`); never the soft friendly edge |
| Hold zones | owner-neutral ring + fill meter; must never read as a hazard (no stripes) |
| Lockdown vents | lit grille + damage cracks; shut = dark, steam puff |
| Exit pad | bright beacon light (shape cue, not only colour); "open" adds a rising light column |
| Force doors, live floor | `lockdown-ai.md` |
Colourblind check: every hazard has a shape cue (stripes, jagged edge) in addition to hue. Test with 4 players' VFX on screen (squint test).

## Co-op 1/2/3/4
| Topic | 1 | 2 | 3 | 4 |
|---|---|---|---|---|
| Choice 2 branches shown | 2 (Exchange hidden) | 3 | 3 | 3 |
| Hold zones | 2 (alternate) | 2 (split or rotate) | 2 | 2 |
| Charge rate, vent HP, quotas, Hunt HP, budgets | TBD (difficulty; scaled by N) | | | |
| Escape | the wave ends when every player who isn't out has exited | | | |
| Camera | waves dynamic, bosses fixed arena-fit | | | |

## Expected failure modes
- **Lockdown twice in a run** (C1 then C2 hardened): accepted for M3; the hardened version has 5 vents and a tougher mix. Revisit after the playtest.
- **V4 too easy or impossible for autos:** depends on weapon ranges; the line-of-sight property test guards it.
- **Escape stragglers:** a slow player on a 4P team gets gassed while three sit on the pad. Exited players keep firing to cover them; test that pursuers don't swarm the last player unfairly.
- **Hold solo** feels long with 2 zones: per-zone charge is half the total, so the wave length holds; check in the bot sim.
- **Biome runs long** with the Special shop + hardened Lockdown + a long boss; check the median biome time against ~11.7 min.

## Smallest prototype
The biome as data: the 8 slots with placeholder waves in cellblock-a, both choice points with their branches and the solo validity rule, then swap in one new arena at a time (checkpoint, freight-dock). Bot runs at 1P and 4P walk every branch (force-branch) with no stalls; log time per slot.

## Open questions (for the user)
1. **One run plays 5 of the 6 wave types.** The PRD says the slice uses all six types, and the M3 playtest wants every type. (a) Accept it: every type is in a pool, and the playtest uses force-branch or two runs. (b) Make W5 a fixed Escape and vote only on the reward: all six every run, but Choice 2 stops being a wave choice. (c) Add a sixth normal wave: breaks the 6-slot biome (Q-037). **Recommendation: (a).** Variety between runs is the point of choice points.
2. **Arena pool size: 3 wave arenas + 1 per boss (5 for Containment)**, with wave types picking layouts inside an arena. (a) 5 arenas with layouts (this spec). (b) One arena per wave type (8): more variety, about 1.6× the art and test matrix. **Recommendation: (a)** for the slice.

## Needs registration (for systems-designer; `interactions.md`)
- **Biome data kind:** slots (fixed wave / choice / mini-boss / boss); a choice slot's branches = wave + reward + **validity predicate** (`minPlayers`; plus an `available` flag so Exchange can stay hidden until M5).
- **Arena layouts:** named overlays per arena (vent sockets, hold zones, hunt sockets, gas steps, exit pad) picked by the wave.
- **Lockdown vent** as an objective target (Issue 7): damage shuts it, auto low priority, aimed reach.
- **Hold multi-zone:** all zones must fill; per-zone charge = wave charge ÷ zones; only players who aren't out charge.
- **Hunt target socket choice** (farthest from the team centroid, ≥ 8 u) and the 60 f target marker.
- **Escape:** gas cells (hostile hazard floor, `zone`, untyped, hurts enemies, high flow cost, no kill credit), the 90 f step warning, vents gated by the front, the **exited** state (locked, invulnerable, untargetable, firing).
- **Railing** (`blocksShots: false`, blocks movement) is already in `cellblock-a.json`; register it as an obstacle kind next to `cover`.

## Review notes

### 2026-11-06 game-director (M3 specs digest: `docs/reviews/2026-11-06-m3-specs-digest.md`): **Revise** (light)
- This spec owns the slot types; `m3-wave-types.md` §7 follows it (digest C4).
- Vent counts come from `m3-wave-types.md`: W3 Lockdown = 3 vents (4 at 3P+) on `lockdown-4`; W5 hardened = 4 (5 at 3P+) on `lockdown-5`; "hardened" = mix and elite chance (C3c).
- Choice 2 Hunt: targets stagger (wave-types), not "at once"; Hunt spawn distance 10 u; pad radius by N (C9).
- Two-zone Hold → Q-098 (rec: this spec's per-zone meters). Open questions 1 and 2 → Q-096.

### 2026-11-06 qa-lead (M3 QA plan, `docs/qa/test-plans/m3-run-structure.md`)
- **G11:** Choice 2 Hunt names 2 bodies (elite Brute + elite Guard); with Q-097 (a) at 3P+ there's a third target. Proposal: drawn from the wave's `targetPool`.
- Playtest steering (wave-types §7 asks): Run A votes Hunt + Escape, Run B votes Lockdown + Lockdown (hardened), so two solo runs see all six types (checklist in the plan).
