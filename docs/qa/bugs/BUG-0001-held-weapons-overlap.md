# BUG-0001: Two or more held (aimed) weapons draw on top of each other

Severity: S4 cosmetic
Status: Closed 2027-01-01: fixed. Characters hold the first two weapons in their hands and further ones get their own spot; screenshots with 2 and 4 aimed weapons on today's build
Found: 2026-11-04 · Build/version: M1 playtest export (content B827B8E5FBD2AD43, main @ f944f65) · Frequency: always (with 2+ aimed weapons)

## Setup
Players: 1 · Devices: any · Characters: any · Build/items: 2+ `mode:aimed` weapons (e.g. Railgun + Flare Pistol) · Wave/arena: any · Seed/replay: any

## Repro steps
1. `Evolve.exe -- --character character/baseline --weapon weapon/railgun --weapon weapon/flare-pistol`
2. Join and start; aim with the right stick or mouse.
3. Look at the character's held weapons.

## Expected
Each held weapon has its own visible spot (e.g. left/right hand, or stacked offsets), so the loadout reads at a glance.

## Actual
Every held weapon is drawn at the same point (0.75 u along the aim direction), so they overlap into one shape. Playtest note: "Railgun still too high poly, and weapons are overlapping."

## Notes
- Suspected system: client weapon placement, `game/client/src/WorldView.cs` (held branch: `pos = centre + dir * 0.75f`, no per-slot offset). Orbiting auto weapons are already spread around the orbit.
- Owner of the fix: art-director decides the hold layout (style guide), client code implements it. Ties in with debrief finding F05/F06.
