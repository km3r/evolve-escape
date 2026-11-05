# Mutation: Coolant Serum

Status: Approved (user, 2026-11-05) · Owner: systems-designer · Last updated: 2026-11-04

| Field | Value |
|---|---|
| Kind / strain | serum · `strain:cryo` |
| Tags | `mutation:serum` `strain:cryo` |
| Exclusive | — (not rolled for Cryo Failure: dead-offer filter, `economy-m2.md` §6) |
| Card text | Your auto weapons with no element become Cryo. |

## Rules
- **Fill** (`verb/fill-element` `element/cryo`, filter `mode:auto`): every element-less `mode:auto` weapon gets `element:cryo` (`progression.md` §3.3). Slice: Security SMG, Bone Saw, Attack Drone. `mode:hybrid` matches `mode:auto`, so an element-less hybrid (none in the slice) would be filled.
- Fill rank = pick order. A character fill outranks it; an earlier fill (e.g. Galvanic Serum on the Bone Saw) keeps the weapon.
- A second copy changes nothing (fills don't stack); the dead-offer filter stops it from being rolled again once every possible target is covered. It still counts for the strain if picked.

## Interactions
| With | How | Guard |
|---|---|---|
| Galvanic Serum | Bone Saw / Attack Drone take whichever was picked first | first fill wins |
| Any Shock weapon | self-Shatter across two weapons (filled SMG + Cattle Prod) | lockout, 0.5 s cd |
| Fusion | Gunship Drone inherits the fill; Rot Grinder drops it (explicit `element:toxic`) | recipe element list is authoritative |

## Worst combo
Baseline with Coolant Serum + 3 filled autos + Cattle Prod: the M1 Cryo Failure worst combo without the −damage. Limits: same lockout and cooldown; Baseline has no +1 chill or freeze bonus, so a 1-stack weapon needs 5 hits to freeze.

## Co-op
Per player. In 2–4P a Coolant player is a second Cryo Failure-lite; the global lockout keeps team freeze uptime ≤ 50%.

## Open / TBD
- TBD (balance): no −damage on a non-Cryo Failure fill. Watch Baseline + Coolant win rate vs Cryo Failure.

## Review notes
