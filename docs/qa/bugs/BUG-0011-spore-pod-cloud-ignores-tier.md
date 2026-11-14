# BUG-0011: Spore Pod clouds deal T1 damage at every tier

Severity: S2 (a T2-T4 Spore Pod is a wasted purchase: the main damage source doesn't scale)
Status: Fixed 2026-11-13, verified by `Bug0011Tests.SporePodClouds_ScaleWithTheWeaponTier`
Found: 2026-11-13 (balance pass, docs/balance/2026-11-13-playtest-numbers.md) · Build/version: worktree playtest-2-3-notes · Frequency: always

## Setup
Players: any · Weapon: Spore Pod at T2+ (or two Spore Pods) · Wave: any

## Repro steps
1. Hold a Spore Pod at T3 (`give weapon spore-pod 1 3`).
2. Let it lob a cloud onto an enemy; read the cloud's damage per tick (F3 overlay or the sim's `Zones`).

## Expected
Cloud damage per tick × the tier curve (weapons.md; combat.json `tierDamage`), like every other hit.

## Actual
The same per-tick damage as T1. Also, every copy's cloud was filed under loadout slot 0, so two Spore Pods shared one cloud cap and one tick timer.

## Cause and fix
`World.UpdateLobs` passed `Landing.CloudDamagePerTick` and slot 0 to `AddWeaponZone`. It now passes `CloudDamagePerTick × TierDamage(owner, slot)` and the lob's own slot.

## Also checked (not reproduced)
The same pass reported that Hydra Gland and Cryo-Lattice never fire from Cryo Grenade shots. On the current build both do: Hydra Gland makes 3 grenade lobs per hand-aimed shot, and Cryo-Lattice adds frost bursts on hand-aimed grenade hits (it used to need a crit, which the 2026-11-13 implant pass removed). Regression tests: `Bug0011Tests.HydraGland_CopiesHandAimedCryoGrenades`, `Bug0011Tests.CryoLattice_BurstsFromHandAimedCryoGrenadeHits`.
