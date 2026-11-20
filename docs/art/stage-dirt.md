# Stage dirt

Status: Proposed · Owner: art-director · Last updated: 2026-11-20

Playtest 2026-11-17 **G10**: the user asked for variable "dirtiness" on the stages "to make each round feel a little more unique". This note is the intent and the numbers. Code: `client/src/StageDirt.cs`, `client/src/WorldView.Dirt.cs`, `client/shaders/dirt_decal.gdshader`. Data: `content/base/presentation/dirt/*.json`.

## Intent
- Every wave of the same arena looks a little different: different amounts of grime, and a different *kind* of grime. It is a **mood** per wave (grimy, scorched, flooded, worn), not just a dirtiness slider, so the player can say "this is the burnt one".
- It is **ground layer** (style guide §3, layer 6): decoration, never information. It can be ignored.
- It is **presentation only**: the sim, its RNG streams, the golden hash and replays are untouched.

## How it works
- One dirt set per arena: the arena's presentation entry names it (`"dirtSet": "dirt/containment"`). No `dirtSet`, a missing set or a set with no kinds = a clean floor, no error. New stages add dirt by data.
- Per wave the client draws a **dirtiness** from the set's range and picks one **mood** (weighted). Both scale each kind's count.
- Seeded from **run seed + wave index + arena id** with a presentation-only splitmix64 (`DirtRng`), plus a stream per kind (adding a kind never reshuffles the others). The same run shows the same dirt every time; a new run, or the next wave, shows new dirt.
- Rebuilt only when the seed or wave index changes (at wave start), so it costs nothing per frame.
- Kinds are flat decals, one `MultiMesh` per kind, one shared shader (`dirt_decal.gdshader`; shapes are procedural, no textures). Budget: ≤ 600 decals (in practice 25–100), ≤ 8 draw calls, no depth write, drawn under everything (render priority −8, y = 0.012 u; friendly ground effects sit at 0.02, hostile at 0.03).

## Kinds (shape · place)
| Kind | Shape | Where | Look |
|---|---|---|---|
| stain | soft mottled blob, darker dried rim | floor | oil, grime |
| scorch | dark core thinning into soot rays | floor | burn marks |
| puddle | smooth blob, crisp wet edge, faint sheen | floor | water, oil |
| scuff | three thin smears, light (worn paint) | floor | foot traffic |
| skid | the same smears, dark | floor | rubber, drag marks |
| chips | small hard-edged shards, clustered 3–7 | floor | debris, rubble |
| edge | gradient along the base of walls and cover | wall bases | grime where floor meets wall |
| streak | drip hanging from the top, narrowing | camera-facing wall faces (far wall, tall obstacles) | wall stains |

Wall faces the camera can't see (side walls) get no streaks; their bases still get edge grime.

## Ranges
Counts are **per 100 m² of floor** (floor kinds) or **per 10 m of edge / wall** (edge, streak), so every arena size reads the same. Counts × dirtiness × mood weight, rounded at random so a thin kind still turns up now and then.

| | Containment (`dirt/containment`) | Yard (`dirt/yard`: freight dock, warden yard) |
|---|---|---|
| Dirtiness per wave | 0.3–1.0 (0.3 ≈ almost clean) | 0.5–1.3 |
| Moods | grimy, scorched, flooded, worn | muddy, burned, oily, rubble |
| Stain | 0.8–2.0 · 1–3 m | 1.0–2.4 · 1.2–3.4 m |
| Puddle | 0.2–0.6 · 1.4–3.2 m | 0.3–0.8 · 1.4–3.6 m |
| Scorch | 0.15–0.45 · 1.2–2.8 m | 0.2–0.55 · 1.2–3.0 m |
| Scuff / skid | 0.7–1.8 / 0.4–1.0 · 1.2–3 m long | 0.7–1.8 / 0.5–1.2 |
| Chips | 0.5–1.2 · 0.25–0.45 m, clusters of 3–6 | 0.7–1.6 · 0.25–0.5 m, clusters of 3–7 |
| Edge / streak | 0.7–1.5 / 0.5–1.4 per 10 m | 0.9–1.8 / 0.6–1.6 per 10 m |

A mood multiplies the kinds it names by 0.3–3.5 (e.g. "flooded": puddle ×3.5, scorch ×0.3). Full numbers are in the data files; this table only gives the ranges.

## Readability rules (enforced in code, so bad data can't break them)
- **Low contrast:** each decal's strength (alpha) is capped at **0.5**; the data uses 0.14–0.5 (dark smudges stronger, light scuffs weaker). Colours are within ±8 L* of the floor or darker, ≤ 25% saturation (style guide §3, layer 6): the loader caps saturation at **0.25**.
- **Never a hazard or an element:** nothing is red, pink, yellow-green or a saturated cyan/orange/purple. Puddles are dull grey-blue, never the friendly-zone tints, and have no stripes, edge line or glow (the hostile edge rule in §4 owns those).
- **Under everything:** below telegraphs, ground effects, markers, pickups, shadows of characters. Floor decals ≤ 4 m, no outline, no animation, nothing under 0.25 m (no high-frequency detail, ~7 px at max zoom).
- **Respects the kit:** floor decals aren't placed inside obstacles (so none float on walls), and the sim's obstacles, spawns and zones are unchanged.
- Same density at 1–4 players and at every zoom; it never changes with player count or difficulty.
- Debug: `-- --no-dirt` draws the clean floor (to compare screenshots). The log prints one line per build: arena, wave, mood, dirtiness, decal count.

## Not in this first pass
- Dirt that builds up during a wave (blood, scorch from fights), cleaning on a wave win, or per-boss dirt. Those would be gameplay-adjacent; ask the user first.
- Different dirt in the kit's wall *models* (they are shared GLBs); wall dirt is decals only.
- Per-biome palettes beyond the two sets above: a new biome adds a `presentation/dirt/<biome>.json` and points its arenas at it.

## Review notes
(Other agents add notes here.)
