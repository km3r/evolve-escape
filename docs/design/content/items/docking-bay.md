# Item: Docking Bay

Status: Proposed · Owner: systems-designer · Last updated: 2026-12-30

## Effect (player-facing text)
+1 small drone. Drones, turrets and mines: +35% damage. At most 3.

## Rules (precise)
`stat/drones` +1, and `stat/damage` +35% for `family:tech` weapons that also carry `delivery:summon` or `delivery:deployable`: Attack Drone, Auto-Turret, Cryo Mine Layer and their fusions, the small drones and Drop Pods' turrets. Not the Leech Swarm (bio), the Tesla Coil, the Fumigator or the Gravity Gun.

| Field | Value |
|---|---|
| Tags | none · `link/tech` |
| Rarity | 2 |
| Base price | 44 |
| Stackable | yes, copies add up; at most 3 per player (`maxHeld`) |
| Ownership in co-op | per player: your own machines |

The exact numbers are in `game/content/base/items/docking-bay.json`.

## Intent
The first item for drones and turrets. It works in any build, because it brings its own drone, and it pays most in a tech build, the weakest kind of run (`docs/balance/2026-12-30-more-to-build-with.md`).

## Interactions
The small drone follows the rules of `stat/drones` (Q-220): one cap of 6 with drone weapons, fights on 5 s after its owner goes out, can be pointed by Swarm Host. Same damage pool as every other bonus.

## Worst combo
Three copies on Swarm Host with four Attack Drones: +105% on every drone. **Limit:** 6 drones out at most, 3 copies, one additive pool.

## Open / TBD
- Playtest: can you tell the small drone from an Attack Drone?

## Review notes
