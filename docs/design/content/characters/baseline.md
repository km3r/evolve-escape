# Character: Subject 01 "Baseline"

Status: Proposed · Owner: systems-designer · Last updated: 2026-12-30

## Pitch
The control subject: no modifiers, no rule. Teaches the game and is the reference every other character is balanced against.

## Identity
| Field | Value |
|---|---|
| Archetype | any role (no lean) |
| Playstyle push | hybrid: whatever the run offers |
| Tags favored | none (offers use the unweighted shared pool) |
| Difficulty to play | easy |
| Unlock condition | available at start (Q-070) |
| Mechanic plug-in | none |

## Starting kit
| Item | Value |
|---|---|
| Starting weapon | **Security SMG** (auto, firearm, projectile, no element) `(proposal)`: it fires on its own, so a new player learns to move and dash before touching the right stick |
| Stats | all base values (the stat registry defaults); Threat and Support power at base |
| Weapon slots | 4 (base) |
| Restrictions | none |
| Choice of start (2026-12-30) | **any weapon the profile has unlocked** (`startingAny`; Security SMG unless changed, and always for bots). Baseline's only own thing before Ascension 1 |

## Unique rules
No rule in play; the choice of start is its one extra. Baseline is the zero point for every balance comparison (eDPS, TTK, win rate).

## Growth
- Fills, picks and recipes work exactly as written in `progression.md`; no fill sources at run start, so the first element fill a Baseline takes comes from a mutation (§3.3).
- Mutation offers are not weighted toward any role (proposal; the shared pool's base weights).
- **M2:** exclusive mutation **Adaptive Cortex Serum** (`strain:neural`; +3% damage per strain held), which rewards the unweighted, broad offers instead of adding a lean. It's a pick, not a perk, so Baseline stays the zero point at run start.

## Co-op role
| Players | Notes |
|---|---|
| 1 | Reference solo character; must be viable on Normal solo (characters.md) |
| 2–4 | Fills whatever gap the team has; no ally effects of its own. Duplicates allowed (player color + shape marker carry identity) |

Threat at base: in a team with a Bulwark, Baseline draws little aggro; in a team of four Baselines, the crowding penalty spreads enemies evenly (`combat-and-controls.md`).

## Visual / audio identity
- Plain grey lab jumpsuit with a large "01" on the back; neutral silhouette that every strain kit piece can sit on cleanly (art).
- No signature sound; uses the default player sounds (audio).

## Worst combo
Baseline adds nothing, so its worst combos are the weapon combos of the slice. The one to watch in M1: **Flare Pistol mark + three autos** on one target (vulnerability pool), and in co-op 4 players marking one boss. Limited by the shared vulnerability cap (+60%) and strongest-instance-only (`interactions.md` §5.5).

## Open / TBD
- No compensating perk in the slice (balance agrees): Baseline stays the pure reference. TBD: re-check its win rate against the other characters after M4 (balance-analyst); only then consider a small perk (e.g. +1 reroll per break).

## Review notes

### 2026-11-03 balance-analyst (M1 batch check)
- **Plausible** as the reference. Its worst combo (Flare mark + three autos) is bounded: a single mark is +20–25%, strongest-only, with the +60% pool cap.
- Agree: no compensating perk in the slice. Re-check its win rate against the others after M4. (report: `docs/balance/2026-11-03-m1-slice-sanity.md`)

### 2026-11-03 qa-lead (M1 batch check)
- Edge: registry defaults (TP-m1-66).
- Co-op: 4 Baselines spread by crowding.
- Tools: `character`.

**Revision 2026-11-04:** no number changes (balance: plausible as is); the perk TBD now reads "no perk in the slice, re-check win rate after M4". QA edge (registry defaults, TP-m1-66) and 4-Baseline crowding need no spec change.
