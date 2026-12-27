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
- **Two floors** (`stage_floor.gdshader`): riveted plates with rust at the seams (the lift), cracked slabs (the warehouse). Both get darker toward the edges, so the middle stays the clearest.
- **Daylight and lamps are painted into the floor**, not cast: no real lamps, nothing moves.
- **Kit** (12 models, `art-src/stage-kit/warehouse-kit.json`): corrugated wall, low pallets, steel column, crate, big crate, crate stack, oil drums, guard rail, roller door, storage rack, lift guide post, engine.
- **The engine** is an old winch: flywheel, two pumping pistons, lamps for its health as before.
- **The shaft:** dark beams slide down past the deck at the lift's speed, and stop when it stops.
- **Landings:** the side enemies come from is a warehouse floor level with the deck, with racks, crates and a door; its warm light falls on the deck, dim enough that spawn markers still show in it in greyscale. It drops away below when the call ends. This replaces the pale strips.
- **Dirt** (`dirt/warehouse`): oily, dusty, leaking or wreckage, a different one each wave.

## Rules
- Props never stand inside the play area unless they are arena obstacles (the lint checks it).
- Dressing is data: `dressing` in `presentation/arenas/*.json` (edges, props, paint, lamp pools, skylight, outside) and `light` and `floor.style` in `presentation/kits/*.json`. Any biome can use it.
- Same at 1–4 players. At 1 player the camera shows little of the shaft; the light on the deck is the cue that always shows.

## Not done yet
- The hazards' own look: passing girder, open edge, broken deck. The rail is only a look so far; nothing can be pushed over it.
- Light that gets warmer and brighter slot by slot. Bosses, the new enemies, the service tunnel, foreman bay and lift top.
- A colour-blind check of this floor, together with the softened warnings of Q-198.

## Review notes
(Other agents add notes here.)
