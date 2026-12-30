# Character: Breaker

Status: Proposed · Owner: systems-designer · Last updated: 2026-12-30

## Pitch
It has never needed a trigger.

## Identity
| Field | Value |
|---|---|
| Archetype | `role/damage` |
| Playstyle push | chain from kill to kill, never stand still |
| Tags favored | `family:melee`; offers lean to `strain:myo` |
| Difficulty to play | hard |
| Unlock condition | challenge **Bare Hands**: beat the Warden Unit while a player holds only melee weapons |

## Starting kit
Sledge. +25% melee damage (+40% until 2026-12-30), a little armor. Numbers: `game/content/base/characters/breaker.json`.

## Unique rules
1. **Only melee weapons.** Weapons that are melee and something else are fine.
2. **Each kill makes you 4% faster and gives 0.5 armor for 4 s, up to 6 times.** A new kill restarts the 4 s.

## Growth
Four melee weapons to choose from, one fusion inside melee (Siege Ram). Exclusive implant: **Wrecking Knuckles** (Arms).

## Co-op role
| Players | Notes |
|---|---|
| 1 | Has to dive in and out: nobody else holds the crowd |
| 2–4 | Clears what the tank gathers; can't help at range |
| Out | Speed and armor are lost |

Camera: none.

## Visual / audio identity
Two gigantic pale steel forearm blocks cut from a door, small head, olive suit. Model accepted by the user (2026-12-29); brief: `art-src/character/breaker/brief.json`.

## Worst combo
Wrecking Knuckles, Piston Grips and Volatile Samples on fast melee. Hunted: see the report.

## Open / TBD
- TBD (user): is Specimen Zero or a turret room unfair without a gun?
- Four Breakers together win seldom with bots (14%, 3% before the armor on kills): no one can shoot.
- Weapons session: only one of the melee fusions has two melee parents, so Breaker can make just that one.

## Review notes

### 2026-12-29 ability review (user: "some forced builds is okay, just should be meaningful and balanced")
- Armor on kills added: the only character locked to one weapon family won less often than Baseline. Numbers: `docs/balance/2026-12-29-character-feel.md`.

### 2026-12-30 ladder check (Q-237)
- It won 74% alone on Ascension 3 (Baseline 43%) but only 55% on Hard, so the cut aims at what grows late: melee damage +40 → +25%, armor per kill 1 → 0.5.
