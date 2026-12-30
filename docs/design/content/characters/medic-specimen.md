# Character: Medic Specimen

Status: Proposed · Owner: systems-designer · Last updated: 2026-12-29

## Pitch
Built to patch up the others: follow the loot, keep the team standing.

## Identity
| Field | Value |
|---|---|
| Archetype | `role/support` |
| Playstyle push | a pickup route is a healing route |
| Tags favored | `effect:support`; offers lean to `strain:cardio` |
| Difficulty to play | easy |
| Unlock condition | none: a starter (Q-119), the support every fresh roster lacked |

## Starting kit
Security SMG. Longer pickup range, slightly less damage. Numbers: `game/content/base/characters/medic-specimen.json`.

## Unique rules
1. **Every 8th currency pickup sends out a heal**: 4 HP for you, 8 for allies within 6 m, raised by Support power. A mint ring shows its reach. The count starts again each wave; currency pulled in at wave end does not count.

Different from Triage: Triage heals by standing still next to people, this one by moving through the loot.

## Growth
Cardio 2 and Plasma Serum cover the quiet moments. Exclusive implant: **Stim Drip** (Arms).

## Co-op role
| Players | Notes |
|---|---|
| 1 | Half strength on yourself: a steady trickle while you clean up |
| 2–4 | Heals everyone near the pickup route; the more kills the team makes, the more it heals |
| Out | No pickups, no heals |

Camera: none.

## Visual / audio identity
A white padded coat that flares like a bell, a thick wine-coloured scarf, one big round disc on the forehead like an old head mirror. Never a red cross. Model accepted by the user (2026-12-29); brief: `art-src/character/medic-specimen/brief.json`.

## Worst combo
Donor Serum ×3 and Magnet Glove in a dense wave. Limits: one heal per 8 pickups, and pickups follow kills.

## Open / TBD
- TBD (user): does it feel like healing, or do you not notice?

## Review notes

### 2026-12-29 ability review (user: abilities should be unique, useful, coherent; "some forced builds is okay, just should be meaningful and balanced")
- Same total healing as before (0.5 and 1 per pickup), in portions you can see. Numbers: `docs/balance/2026-12-29-character-feel.md`.
