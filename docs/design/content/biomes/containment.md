# Biome: Containment (Biome 1)

Status: Approved (user, 2026-11-07); **checkpoint revision Proposed 2026-11-13** (playtest C12 / F20) · Owner: level-boss-designer · Last updated: 2026-11-13

Cell blocks and security checkpoints; the first biome of the run (`levels-and-bosses.md`). Units: 1 u = 1 m, frames at 60 fps. Arena coordinates are centred on (0, 0), x to the east, y to the north. **Spawn budgets, soft and hard limits, wave timings, pool weights, elite chances and per-type counts (targets, vents) are set by difficulty** in `docs/design/content/waves/m3-wave-types.md`; this spec owns the slots, branches, arenas and layouts (digest C4). Biome time budget: ~11.7 min (`difficulty.md`).

## Purpose
Teach the game's language one piece at a time, then test it all at the boss:
| What the biome teaches | Where | Tested by the Lockdown AI |
|---|---|---|
| Kite and kill (autos do the work) | W1 Survive, W2 Purge | adds in every sector |
| Shoot objectives from range | W3 / W5 Lockdown | terminals across doors |
| Burst a marked target | W3 / W5 Hunt | the core window |
| Dash across lines, through rings; kill turrets | Warden Unit | Sweep laser, Purge ring, Turret deploy |
| Hold a position under pressure, split or stack | W4 Hold | sync across sectors, live floor |
| Move as a team under a closing arena | W5 Escape | door seals, segment drops |

Hazard theme: security doors, turrets, quarantine gas. **Laser grids are left out of M3** (one more variable in every arena; candidate for a later modifier).

## Slots
`W1  W2  [CHOICE 1]  W3  MINI-BOSS  W4  [CHOICE 2]  W5  BOSS`, shop after every fight (`core-loop.md`).

| Slot | Fixed / choice | Wave type | Arena (layout) | Enemy pool (new in **bold**) | Budget, limits, timing |
|---|---|---|---|---|---|
| W1 | fixed | Survive | cellblock-a (vents) | **Crawler, Guard, Lunger** | difficulty |
| W2 | fixed | Purge | cellblock-a (vents) | Crawler, Guard, Lunger, **Bloater** | difficulty |
| Choice 1 | vote in the break after W2 | — | — | — | — |
| W3 | branch | Hunt / Lockdown / Survive | see Choice 1 | see Choice 1 | difficulty |
| Mini-boss | fixed (never a branch) | Mini-boss | warden-yard | Warden Unit + **Sentry** (its deploys), Crawler, Guard | `warden-unit.md` (hard limit ~150 s, withdraw) |
| W4 | fixed | Hold (2 Hold zones) | checkpoint (hold) | Crawler, Guard, Lunger, Bloater, Brute, **Sniper drone**, Shield projector, Sentry | difficulty |
| Choice 2 | vote in the break after W4 | — | — | — | — |
| W5 | branch | Escape / Lockdown (hardened) / Hunt | see Choice 2 | see Choice 2 | difficulty |
| Boss | fixed | Biome boss | lockdown-core | Lockdown AI + adds per phase | `lockdown-ai.md` (hard limit 240 s, withdraw) |

W4 is a fixed Hold because it's the only type that practises "split or stack" before the boss. **Every type is reachable** (Survive W1, Purge W2, Hunt C1/C2, Lockdown C1/C2, Hold W4, Escape C2); one run plays five of the six (decided, Q-096). The M3 playtest sees all six with two runs or force-branch (qa plan: Run A Hunt + Escape, Run B Lockdown + Lockdown hardened).

**Failing a fight** (Q-092): only survival is needed to move on. A fight that hits its hard limit loses its reward (branch reward, a Hunt target's reward, or a boss's clear reward); earned XP and currency and the floor pull-in are kept, and the shop opens as usual. **The Exchange still opens after a failed wave** (Q-093).

## Choice points
Each branch = wave type + reward. Vote rules: `core-loop.md`. Reward sizes: systems-designer / balance-analyst.

**Choice 1 (picks W3): 3 branches**
| Branch | Wave | Reward | Enemy pool | Why this pairing |
|---|---|---|---|---|
| A | **Hunt**: **2** marked elite targets (**3 at 3P+**, Q-097; was 1 / 2 until the 2026-12-22 playtest), one after the other (cellblock-a, hunt) | **Bonus item** | targets from the wave's `targetPool`: elite **Brute**, then elite **Lunger**, then (3P+) elite Guard; escorts: Crawler, Lunger, Guard, **Shield projector** (bubbles the target: kill it first) | risky burst wave, concrete prize |
| B | **Lockdown**: **3 vents (4 at 3P+)** (checkpoint, `lockdown-4`) | **Extra money** | from vents: Crawler, Lunger, Guard, Bloater | many vent kills; teaches range for the boss |
| C | **Survive** (cellblock-a, vents) | **Normal** | Crawler, Lunger, Guard, Bloater, **Brute** | the safe pick for a team that's behind |

**Choice 2 (picks W5, the last wave before the boss): 3 branches, 2 in solo**
| Branch | Wave | Reward | Enemy pool | Valid when |
|---|---|---|---|---|
| A | **Escape** (freight-dock) | **Extra XP** | pursuers: Crawler, Lunger, Bloater; Guards from the band vents | always |
| B | **Lockdown (hardened)**: **4 vents (5 at 3P+)**; "hardened" = the tougher mix and a higher elite chance, not extra vents (checkpoint, `lockdown-5`) | **Special shop** | Crawler, Lunger, Guard, Bloater, Brute, Shield projector, Sentry, Sniper drone | always |
| C | **Hunt**: **2** marked elite targets (**3 at 3P+**), **staggered** (first at 4 s, then every ~12 s or when the previous dies, `m3-wave-types.md`) (cellblock-a, hunt) | **Exchange** | targets from the wave's `targetPool` (elite Brute, elite Guard, then the pool, qa G11); escorts: the full pool | **2+ players only** (hidden in solo, story 61) |

The Special shop lands right before the boss (the strongest prep, paid for with the hardest wave). Pairings follow `core-loop.md` except Extra money (with Lockdown, not Purge, since W2 is the fixed Purge) and Extra XP (with Escape, since wave modifiers are out of M3).

## Arenas
**Pool: 3 wave arenas + 1 per boss = 5** (decided, Q-096). A wave arena has **layouts**: named overlays (vent sockets, Hold zones, Hunt sockets, gas steps, pad) the wave type picks, so new wave types reuse geometry as data. All fit F (46 × 33; playable ≤ 41 × 26). Waves use the dynamic camera (≥ 60% of the arena on screen); boss slots use the fixed arena-fit camera.

| Wave type | Arena | Layout | Layout rule (`levels-and-bosses.md`) |
|---|---|---|---|
| Survive, Purge | cellblock-a | `vents` | spawns only through vents inside F |
| Hunt | cellblock-a | `hunt` | targets spawn visibly inside F; escorts from vents |
| Hold | checkpoint | `hold` | 2 Hold zones ≤ 0.6 F apart, never on hazard cells |
| Lockdown | checkpoint | `lockdown-4` / `lockdown-5` | 4 / 5 vent sockets inside F; the wave picks how many are live; ≥ 1 live vent only by aimed range or a short walk past cover |
| Escape | freight-dock | `escape` | gas steps toward an exit pad inside F |
| Mini-boss | warden-yard | — | `warden-unit.md` |
| Boss | lockdown-core | — | `lockdown-ai.md` |

**Vent spawn rule** (all wave arenas, digest C9): a vent is its own telegraph (30 f grille flash). A vent with a player within **4 u** passes its spawns to the other open vents. Non-vent spawn markers (Hunt targets) keep their own distances.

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
| Vents V1–V6: (−20.5, 8), (−20.5, −8), (20.5, 8), (20.5, −8), (−6, 13), (6, −13) | vent spawn rule (4 u) | spawn here | — | no |
| Hunt sockets H1–H3: (0, 4), (−13, −1), (13, 1) | each target spawns at a **free** socket farthest from the team centroid that is **≥ 10 u** from every player (C9), with a 60 f marker ring; no free socket ≥ 10 u → the farthest free one, marker held until it's 10 u clear or 3 s pass | escorts from vents | — | per wave |

Three sockets cover every Hunt count: targets stagger, so at most 3 are alive at once (Choice 2 Hunt at 3P+), each on its own socket.

Pathing: the pockets north of W1, south of W2 and north of W3 each have a vent within ~6 u (V5, V2, V3), so they're never quiet. Corners are reachable from two vents and in Guard lines. Watch: Crawlers bunching on the railing's ends (flow-field test).

### checkpoint (41 × 26; revised 2026-11-13, Proposed)
Purpose: a security checkpoint. Hold zones with a bench at the edge (cover against Sniper drones while you stand in the zone); a walled pocket in the SE hides the far vent.
```
y=13 +-----------------V2------------------------+   A, B = Hold zones: A (-9, 1), B (8, 4); 17.3 u apart
     |                           ==bB==          |   bA = bench (-14.5, -3) 4x1  (was -9, -3)
     V1                                     V5*  |   bB = bench (8, 8.5) 4x1   (unchanged)
     |          ( A )            ( B )           |   K  = pocket wall y = -5, x 11.5 to 20.5 (was x 8 to 20.5)
     |                                           |   V1 (-20.5, 9), V2 (-3, 13) (was 2, 13), V3 (-10, -13),
     |   ==bA==                                  |   V4 (20.5, -9.5) in the pocket, V5* (20.5, 6) lockdown-5 only
     |                                KKKKKKKKKKK|   (data sockets sit 1 u inside the wall: V1 (-19.5, 9), etc.)
     |                  start       (mouth)   V4 |
y=-13+---------V3--------------------------------+
```
**Why it changed (F20: "pillars were nice but sometimes made some vents very hard").** Three cover pieces sat on vent lines: bA stood 9 u straight north of V3 (its shadow covered zone A and the NW floor, ~11% of the arena) and shadowed V1 from the start; bB stood 7 u from V2 (its shadow covered the east floor between B and the pocket, ~9%); the long pocket wall made V4 a trek into the pocket for autos. The cover stays; only its placement against vents moves.

**Cover-vs-vent rule (all arenas with shoot-objectives, `levels-and-bosses.md`):** a free-standing cover piece (long side ≤ 4 u) stands ≥ 2.5 × its long side from every live socket (4 u bench → ≥ 10 u; 2 u pillar → ≥ 5 u), and no cover sits on the line from a socket to a **hub** (arena centre r 4, each Hold zone, the player start). Longer walls (the pocket wall K) are layout walls: only the line-of-sight share test applies. After the change: bA is 10.1 u from V3 and 13.0 u from V1; bB is 11.5 u from V2 and 11.8 u from V5. Estimated shadows after the change (the property test confirms):

| Vent | Shadowed by | Shadow area (est.) | Clear line of sight from |
|---|---|---|---|
| V1 | bA: a strip SSE of it toward V3 | ~5% | ~93%, every hub |
| V2 | bB: a strip along the east wall, y 2–7 | ~4% | ~94%, every hub |
| V3 | bA: a wedge into the NW corner | ~7% | ~92%, every hub (zone A now clear) |
| V4 (far) | K, by design | ~50% | ~50%: the south-west half; aimed range (≤ 15 u) from the mouth area, auto range (≤ 11 u) from x ≥ 8.5 **outside** the pocket |
| V5 | bB: a thin strip along the north wall | ~2% | ~97%, every hub |
| Feature | Players | Enemies | Blocks aimed shots? | Changes between waves? |
|---|---|---|---|---|
| Benches bA, bB (cover) | break Sniper and Guard lines at a zone's edge (bA at A's SW rim, bB north of B) | path around | yes | no |
| Pocket wall K (cover) | hides V4 | path around | yes | no |
| Hold zones A, B (`hold`) | see **Hold rule** below; radius by N (`m3-wave-types.md` multi-zone, 2.5–3.25 u) | target the zones (spawns aimed at zones) | — | Hold only |
| Lockdown vents | shoot shut; aimed and auto weapons (auto at low priority). Live sets below | spawn until shut | — | Lockdown only |

**Hold rule (decided, Q-098):** **one meter per Hold zone, all must fill.** Each meter needs half the wave's charge. A zone's rate is `base × (0.5 + 0.5 × k/A)` with k = players who aren't out inside it (0 when empty; an empty meter holds, no decay). Splitting is fastest, stacking still works, solo alternates:
| Team | How it plays | Time vs. one full charge |
|---|---|---|
| 1P | fill A, walk, fill B (each at 100%) | 1.0 + the walk |
| 2P split 1 + 1 | both at 75% in parallel | ~0.67 |
| 2P stacked | one zone at 100%, then the other | 1.0 + the walk |
| 4P split 2 + 2 | both at 75% | ~0.67 |
| 4P split 3 + 1 | 88% and 63%; the 1-player zone sets the pace unless someone moves | ~0.8 |

**Lockdown live vents (digest C3c; count from `m3-wave-types.md`, sockets from the layout):**
| Layout | 1–2P | 3–4P (Q-097) |
|---|---|---|
| `lockdown-4` (W3) | 3: V1, V2, **V4** | 4: + V3 |
| `lockdown-5` (W5 hardened) | 4: V1–V4 | 5: + V5 |
V4 (the far vent) is live in every set. Lint: never more live vents than the layout has sockets.

**The far vent (V4)** (revised 2026-11-13): with K shortened to x 11.5–20.5, V4 has line of sight from the south-west half of the floor (every cell with y < 0.25 − 0.5x west of the mouth), including the start and zone A. It's **19–22 u from the start: aimed range after a ~4–7 u walk east** (Railgun 15). Autos (~11 u) need a **walk to the mouth** (x 8.5–11.5, y −6 to −12), not into the pocket; Guards there still have a crossfire. It stays the layout's "short walk past cover" vent (`levels-and-bosses.md` Lockdown rule).

**Property test (build):** on a 0.5 u grid of walkable cells, for each live socket of `lockdown-4` and `lockdown-5`: clear line-of-sight share ≥ **75%** (far vent ≥ **40%**); every hub has line of sight to every non-far live vent; the far vent has ≥ 1 cell **outside the pocket** within 11 u with line of sight. Run it on Hold spawn points too (a Hold vent behind cover is fine, but log it).

Pathing: the pocket (now 9 × 7.5) opens only to the west through a 7.5 u mouth: wide enough that it's not a chokepoint, and V4 sits inside it. After V4 is shut (Lockdown) the pocket corner is in Guard lines from the mouth; nothing in the pocket helps an objective, so camping it gains nothing. Hold zones A and B never touch the pocket (B's rim is ≥ 5.75 u from K). bA now leaves a 4 u lane to the west wall: no trap, both V1 and V3 reach it; its east end (x −12.5) sits 0.75–1 u off zone A's rim, so it's cover at the zone's SW edge.

### freight-dock (new, 41 × 24)
Purpose: Escape. Quarantine gas pushes the team east to the freight lift.
```
x:  -20.5     -11      -3       5        14   20.5
    +-V3-------|--------|--V5----|--------|------+
    V1  [c1]   |        |  [c3]  |        | +--+ |   S1..S4 = gas steps (the cells west of each line seal)
    |    S1    |   S2   |   S3   |   S4   | |XX| |   XX = exit pad (17.5, 0), 5x5 base; ring r 2.0–3.5 by N
    V2         | [c2]   |        |  [c4]  | +--+ |   c1..c4 = crate stacks 2x2, destructible cover
    +-V4-------|--------|--V6----|--------|------+   V1 (-20.5, 6), V2 (-20.5, -6), V3 (-7, 12),
                                                     V4 (-7, -12), V5 (6, 12), V6 (6, -12)
```
| Feature | Players | Enemies | Blocks aimed shots? | Changes |
|---|---|---|---|---|
| Gas steps S1–S4: seal x < −11, < −3, < 5, < 14 | each step's cells get an animated striped decal **90 f** before sealing; sealed cells are gas: heavy `zone` damage per tick | pursuers take the same damage (untyped); **gas kills credit nobody and drop nothing** (C6); high flow cost | no | 4 steps per wave; S4 reaches the pad's ring = soft limit (timing: difficulty) |
| Exit pad | opens after S3; ring radius **2.0 / 2.5 / 3.0 / 3.5 u** by N (C9); stepping inside = **exited**: locked on the pad, invulnerable, untargetable, still firing | ignore exited players | — | — |
| Crates c1–c4 (−15, 5), (−7, −5), (1, 6), (9, −6) | one per band, alternating sides: break Guard lines while retreating | path around; break under fire | yes (lobs arc over) | broken crates stay broken for the wave |
| Vents | pursuers spawn **only from vents at or behind the next front** (sealed or warned cells), so they come out of the gas | lure them through the gas | — | moves with the front |

Players start at (−14, 0). The wave ends when every player who isn't out has exited (out players come along). Pathing: no walls move, so nothing gets crushed or stuck; enemies inside gas path out across it (no route around). Revive markers snap out of gas (`levels-and-bosses.md`). After S4 only the pad strip (x 14–20.5) is open; its corners are pointless once the pad is open. At 4P the r 3.5 ring holds four bodies with room to shuffle (check in the greybox).

### warden-yard and lockdown-core
Specs in `warden-unit.md` (36 × 24, 4 breakable pillars, 4 gates) and `lockdown-ai.md` (40 × 26, 8 door segments in 1 / 2 / 4 sectors, 4 terminals, core).

## Readability (with art-director)
| Element | Rule |
|---|---|
| Gas warning | animated diagonal stripes on the cells about to seal, enemy hue, for the full 90 f |
| Sealed gas | low drifting fog + **hard hazard-stripe edge** (hostile edge rule, `enemies.md`); never the soft friendly edge |
| Hold zones | owner-neutral ring + **one fill meter per zone**; must never read as a hazard (no stripes) |
| Lockdown vents | lit grille + damage cracks; shut = dark, steam puff; non-live sockets are plain dark grilles from wave start |
| Exit pad | bright beacon light (shape cue, not only colour); "open" adds a rising light column |
| Force doors, live floor | `lockdown-ai.md` |
Colourblind check: every hazard has a shape cue (stripes, jagged edge) in addition to hue. Test with 4 players' VFX on screen (squint test).

## Co-op 1/2/3/4
Count-based objectives add things at 3P+ instead of only adding HP (Q-097); total HP and budgets still scale by N (difficulty).
| Topic | 1 | 2 | 3 | 4 |
|---|---|---|---|---|
| Choice 2 branches shown | 2 (Exchange hidden) | 3 | 3 | 3 |
| Hunt targets: Choice 1 / Choice 2 (staggered) | 2 / — | 2 / 2 | **3 / 3** | **3 / 3** |
| Lockdown live vents: W3 / W5 hardened | 3 / 4 | 3 / 4 | **4 / 5** | **4 / 5** |
| Hold zones (one meter each, all must fill) | 2 (alternate) | 2 (split or stack) | 2 | 2 |
| Hold zone radius, pad radius | by N (`m3-wave-types.md`) | | | |
| Charge rate, vent HP, Hunt HP, budgets | difficulty (scaled by N; vent HP split across the vents) | | | |
| Escape | the wave ends when every player who isn't out has exited | | | |
| Camera | waves dynamic, bosses fixed arena-fit | | | |

## Expected failure modes
- **Lockdown twice in a run** (C1 then C2 hardened): accepted for M3; the hardened version has a tougher mix and more elites. Revisit after the playtest.
- **V4 too easy or impossible for autos:** depends on weapon ranges; the line-of-sight property test guards it. After the 2026-11-13 move, watch the opposite risk: if V4 now dies first in most runs, move K's end back to x 10 (one step at a time).
- **Cover blocking vents** (F20): the cover-vs-vent rule and the property test guard it. Next playtest metric: time to break each vent and how often cover blocked the shot (debrief "Metrics").
- **Escape stragglers:** a slow player on a 4P team gets gassed while three sit on the pad. Exited players keep firing to cover them; test that pursuers don't swarm the last player unfairly.
- **Hold solo** alternates zones: the walk (~17 u, ~3 s) adds a little time; check in the bot sim. **Hold 3 + 1 split** at 4P: the lone player's zone sets the pace; a nudge to rebalance is the intended lesson.
- **Hunt socket crowding** at 3P+: three targets on three sockets; if the team stands between sockets, the 10 u rule may hold a marker. Bot-sim check: no target waits more than 3 s.
- **Exchange branch is fail-proof** (Q-093), so Choice 2 Hunt costs nothing to fail. Balance watches its vote share.
- **Biome runs long** with the Special shop + hardened Lockdown + a long boss; check the median biome time against ~11.7 min. Run length and frequency get tuned later (Q-096).

## Smallest prototype
The biome as data: the 8 slots with placeholder waves in cellblock-a, both choice points with their branches and the solo validity rule, then swap in one new arena at a time (checkpoint, freight-dock). Bot runs at 1P and 4P walk every branch (force-branch) with no stalls; log time per slot, live vents and Hunt targets per player count, and Hold time split vs. stacked.

## Decisions (user, 2026-11-06)
- **Q-096:** 5 of 6 wave types per run and the 5-arena pool accepted; length and frequency tuned later.
- **Q-097:** +1 Hunt target and +1 live vent at 3P+.
- **Q-098:** Hold uses `0.5 + 0.5 × k/A` per zone, one meter per zone, all must fill.
- **Q-092 / Q-093:** a failed wave loses only its reward; the Exchange still opens.

## Needs registration (for systems-designer; `interactions.md`)
- **Biome data kind:** slots (fixed wave / choice / mini-boss / boss); a choice slot's branches = wave + reward + **validity predicate** (`minPlayers`; plus an `available` flag so Exchange can stay hidden until M5).
- **Arena layouts:** named overlays per arena (vent sockets, Hold zones, Hunt sockets, gas steps, exit pad) picked by the wave; a Lockdown layout lists its live-vent sets by player count.
- **Lockdown vent** as an objective target (Issue 7): damage shuts it, auto low priority, aimed reach; 4 u camped-vent rule.
- **Hold multi-zone:** one meter per Hold zone, all must fill; per-zone charge = wave charge ÷ zones; rate `0.5 + 0.5 × k/A` per zone; only players who aren't out charge.
- **Hunt target socket choice** (free socket farthest from the team centroid, ≥ 10 u) and the 60 f target marker; targets stagger and draw from `targetPool`.
- **Escape:** gas cells (hostile hazard floor, `zone`, untyped, hurts enemies, high flow cost, no kill credit, no drops), the 90 f step warning, vents gated by the front, pad radius by N, the **exited** state (locked, invulnerable, untargetable, firing).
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

### 2026-11-13 level-boss-designer: checkpoint revised for playtest F20 (C12, user-approved direction) — **Proposed**
- bA (−9, −3) → (−14.5, −3); V2 (2, 13) → (−3, 13) (data (2, 12) → (−3, 12)); pocket wall K x 8–20.5 → 11.5–20.5. Cover kept, sizes unchanged.
- New cover-vs-vent rule (≥ 2.5 × long side from live sockets, never on a socket-to-hub line) and a line-of-sight property test.
- Hold layout unchanged except V2's spawn point moving with the socket.

### 2026-11-06 level-boss-designer: revised for Q-092, Q-093, Q-096, Q-097, Q-098 and the digest
- Changed: vent counts follow wave-types with live-vent sets per layout (V4 always live; +1 at 3P+); Hunt targets stagger, +1 at 3P+, drawn from `targetPool` (G11), 10 u socket rule; pad radius by N; vents use the 4 u rule (C9); gas kills drop nothing (C6); Hold = one meter per zone at `0.5 + 0.5 × k/A`, all must fill (with a timing table); failed fights lose only their reward and the Exchange still opens; boss hard limits noted in the slot table; door regions called sectors; open questions replaced by a Decisions section.
