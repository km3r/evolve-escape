# Levels and bosses

Status: Draft (direction decided 2026-11-03) · Owner: level-boss-designer · Last updated: 2026-11-03

## Goal
"A tad more complexity" than Brotato's single flat arena, while keeping the quick, readable feel of a wave arena. Arenas and bosses should create decisions, not just look different.

## Biomes (placeholder names, sci-fi lab escape)
| Biome | Theme | Hazard theme (draft) | Enemy flavor (draft) |
|---|---|---|---|
| 1. **Containment** | cell blocks, security checkpoints | security doors, laser grids, turrets | guards, security drones, escaped lab animals |
| 2. **Overgrown Labs** | research wings taken over by failed experiments | acid pools, spore vents, collapsing floors | mutants, swarms, plant-like growths |
| 3. **Core** | reactor and command center | power surges, moving machinery, sealed sections | elite security, war machines, the director's creations |

## Run structure (decided)
Each biome (decided, Q-037): 6 waves with mixed objectives (`core-loop.md`) and 2 fixed choice points, including:
- a **mini-boss** mid-biome, which appears inside a wave and can be a branch at a choice point;
- a **biome boss** at the end. The biome 3 boss is the **final boss**.

That's 6 boss designs per run (3 mini-bosses + 3 biome bosses).

## Arenas
- Each wave uses an arena from its biome's pool. The wave type picks a fitting layout: Hold needs a zone, Lockdown needs vents, Escape needs an exit path.
- **One screen.** The arena fits the shared camera (see `combat-and-controls.md`).
- **Feature menu** (pick 1–2 per arena, never all of them):

| Feature | Creates the decision | Aimed-weapon angle | Risk |
|---|---|---|---|
| Destructible cover / lab benches | hide vs. push out | cover blocks aimed shots | pathing |
| Cyclic hazards (laser grids, vents) | timing and positioning | — | readability under VFX |
| Lure-able hazards (gas tanks, electrified floors) | kick enemies into them | shoot to trigger | balance with `area` builds |
| Spawn vents | split up vs. group | aimed shots close vents from range | co-op scaling |
| Security doors that open/close between waves | re-plan each wave | — | test-matrix size |
| Narrow corridors | hold a line vs. get surrounded | piercing aimed weapons shine | safe corners |
| Power cut / darkness modifier | stay near light | muzzle flash reveals | readability |

## Boss principles
**Styles chosen:** arena changers, co-op mechanics, pattern dancing. Weak points are not a focus; aimed weapons are rewarded through burst and unique effects instead (`weapons.md`).

- **Arena changers:** the boss reshapes the fight. Doors seal, floor sections go live, walls move, the room floods.
- **Co-op mechanics:** split targets, tethers, "one player holds the switch", shared threats. Every one has a solo fallback and scales from 1 to 4 players.
- **Pattern dancing:** learnable attack sequences with **medium bullet density** (bosses are the showpiece; see `enemies.md`). Patterns are designed around the universal dash.
- Phases go teach → test → twist, with clear transition cues (sound, visuals, a short breather).
- Every attack has a wind-up in frames at 60 fps, a danger shape, counterplay and an audio cue.
- Bosses check builds without walling them off: every reasonable build has a way through.

## Boss concept seeds (for reaction only)
| Boss | Slot | Style | Idea |
|---|---|---|---|
| **Warden Unit** | Biome 1 mini-boss | pattern | Security mech: sweeping laser, turret deploys, dash-able charge. Teaches the dash. |
| **Lockdown AI** | Biome 1 boss | arena changer | A disembodied AI. Doors seal sections each phase; players split across rooms to hit terminals. |
| **The Brood** | Biome 2 mini-boss | co-op | Two linked mutants share a health bar; kill them close together or the survivor enrages. |
| **Specimen Zero** | Biome 2 boss | pattern + arena | Giant failed experiment. Phase 2 floods the floor with acid, leaving islands. Spits bullet patterns. |
| **Twin Overseers** | Biome 3 mini-boss | co-op | A tether beam between them damages anyone crossing it; solo, the beam rotates. |
| **The Director** | Final boss | all three | Rewrites the arena each phase. Uses mutated copies of the players' own builds (reads the team's top weapon types). |

## Open / TBD
- Arena pool size per biome.
- Does height matter for gameplay (ramps, ledges blocking shots), or is it only visual?
- How the camera handles bosses bigger than one screen (if any).

## Review notes

### 2026-11-03 whole-design review: **Revise** (full report: `docs/reviews/2026-11-03-whole-design.md`)
- Mini-boss "can be a branch" contradicts Q-037's fixed slot (and makes it skippable).
- Lockdown AI splitting players across rooms and Escape sealing conflict with one shared screen (Q-059).
- Co-op boss mechanics (hold a switch, kill both close together) break when players are out; boss resist flags.
- Mid-fight hazards (floods, live floors) must not cover telegraph decals; arena changers need dynamic obstacles in the flow field; decide whether height matters (cover vs lob).
