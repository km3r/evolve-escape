# Item: Autopilot

Status: Proposed · Owner: systems-designer · Last updated: 2026-12-30

## Effect (player-facing text)
Auto weapons: +25% damage while you don't aim. At most 3.

## Rules (precise)
`stat/damage` +25% for `mode:auto` weapons (hybrids at half strength) with the new condition `when: { handsOff: true }`: on while the player's aim is idle, so not while aiming, in the short grace after letting go, or holding focus. It reads the player, not the hit: an automatic weapon's hits are never "aimed", so Trigger Grip's `aimed` condition can't say this.

| Field | Value |
|---|---|
| Tags | none |
| Rarity | 1 |
| Base price | 30 |
| Stackable | yes, copies add up; at most 3 per player (`maxHeld`) |
| Ownership in co-op | per player |

The exact numbers are in `game/content/base/items/autopilot.json`.

## Intent
The mirror of Trigger Grip: it pays the player who leaves the second stick alone and thinks about where to stand. Relay Sight is the other way to run automatic guns: aim one weapon, and the rest hit harder. Together they pull against each other on purpose.

## Interactions
Swarm Host points drones with the same stick, so for Swarm Host it is a choice: point, or +25%. Small drones are no weapon and carry no mode, so they get nothing.

## Worst combo
Three copies, Feedback Loop and three Auto-Loaders on four automatic guns. **Limit:** 3 copies, one additive pool, and no aiming.

## Open / TBD
- Playtest: do players notice when it switches off?
- Bots holding only automatic weapons stop aiming when they own it; without that they would have been measured with it half off.

## Review notes
