# Biome 3 look: the abandoned warehouse

Status: Proposed · Owner: art-director · Last updated: 2026-12-27

User, 2026-12-27 (Q-199): "Should be industrial abandoned warehouse vibes." This is the look of The Long Lift (`../design/content/biomes/long-lift.md`). It replaces the Core row in `style-guide.md` §13. First pass, in the game: the lift deck and the loading dock.

## The idea
The lift is a freight platform climbing past dead warehouse floors. Nobody has worked here for years: rust, dry wood, cracked concrete, paint worn off the floor, a hole in the roof with daylight in it.

| Biome | Reads as | Ground | Solid things | Light |
|---|---|---|---|---|
| 1 Containment | clean lab | cool blue-grey panels | cream panels, teal trim | flat white |
| 2 Overgrown Labs | overtaken lab | dark moss | pale growths | violet spots |
| **3 The Long Lift** | **abandoned warehouse** | **warm grey plates or cracked concrete** | **dry wood, dull steel, rust trim** | **cold daylight through a roof window, warm lamps at the landings** |

## Palette (`tools/assetgen/data/palettes/master.json`)
| Swatch | Hex | Use |
|---|---|---|
| `galv` | `#A2A6A1` | steel: walls, rail, wheel, lids |
| `wood` / `wood-dark` | `#B5A488` / `#75654F` | crates, pallets |
| `concrete` | `#93918A` | column feet |
| `machine` | `#6C7F74` | old machine paint: engine, drums |
| `rust`, `umber`, `grey-dark` | as before | trims only |
| floors | plates `#3B3D3C`, concrete `#424341` | L* about 23–36 in play (style guide §3: 15–35) |

**Kept out on purpose:** yellow and black hazard stripes and yellow paint (gold is pickups, Shock is yellow, and stripes will mean "a girder is coming"), orange lamps (Thermal, P2), red warning lights (hostile). Floor paint is a pale, worn khaki.

## What is built
- **Two floors** (`stage_floor.gdshader`): riveted plates with rust at the seams (the lift), cracked slabs (the warehouse), and grating walkways set into either. All get darker toward the edges, so the middle stays the clearest.
- **Daylight and lamps are painted into the floor**, not cast: no real lamps.
- **Kit** (22 models, `art-src/stage-kit/warehouse-kit.json`): corrugated wall, three tall factory walls (plain, windows, pipes), guard rail, catwalk, column, crates, crate stack, drums, pallets, rack, roller door, boiler, site office, fan, engine, guide post, sheave, counterweight.
- **Dirt** (`dirt/warehouse`): oily, dusty, leaking or wreckage, a different one each wave.

### Rooms (user, 2026-12-27: "can make certain rooms not a box")
A room loses its corners to obstacles: `"look": "gap"` (no floor, a rail round it, shots cross it) or a solid piece (`boiler`, `office`).

| Room | Shape | What makes it itself |
|---|---|---|
| Lift deck | a cross: four corners cut out for the guide columns | the engines, the shaft |
| Worn deck | a crooked S: two big corners gone | grating bridge between two falling sections |
| Loading dock | an L: the site office fills a corner | five painted bays, the shaft past the north rail |
| Service tunnel | pinched at both ends by boilers and open drops | one long grating lane, pipes, a catwalk below |
| Engine bay | corners filled by boilers, office and a pit | three engine stands, turning wall fans |
| Top of the shaft | a cross, wider | warm light, one big broken roof |

### The lift moves
- The shaft is cut open at deck height: **gap, wall top, darkness**. Ledges, lamps, the far wall and a counterweight slide down through the gap at the lift's speed; the sheaves turn with it.
- A lamp going by lifts the light along the deck's sides for a moment. Steady with reduced motion.
- **Boarding:** the wall opens on a lit warehouse floor, the gate on that side drops, warm light falls on the deck (dim enough that spawn markers still show in greyscale). Then the floor sinks, the wall closes over it and the gate comes up.
- **Engine stopped:** a jolt, everything outside stands still, the deck's lamps go dim. A smaller jolt when it starts again.

### Outside the walls
Nothing out there ends in a hard edge: inside a building the same floor and stock carry on past the walls and fade into the dark (`dusk.gdshader`); round the lift there is solid ground behind the shaft's wall.

## Rules
- Props never stand inside the play area unless they are arena obstacles (the lint checks it). Tall walls only on the far side; the camera's side is low.
- Dressing is data: `dressing` in `presentation/arenas/*.json` (edges, props, paint, grates, lamp pools, skylight, pits, light, outside) and `light` and `floor.style` in `presentation/kits/*.json`. Any biome can use it.
- Same at 1-4 players. At 1 player the camera shows little of the shaft; the light on the deck, the gate and the passing lamps are the cues that always show.

## Not done yet
- The hazards' own look: passing girder, crane load. The rails are only a look so far; nothing can be pushed over them.
- The Escape front is still Biome 1's green gas (the spec says smoke).
- Light that gets warmer and brighter slot by slot (only the top of the shaft has its own). Bosses, the new enemies.
- A colour-blind check of these floors, together with the softened warnings of Q-198.

## Review notes
(Other agents add notes here.)
