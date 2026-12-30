# Character: The Gambler

Status: Proposed · Owner: systems-designer · Last updated: 2026-12-29

## Pitch
Every shop is a table, and it always sits down.

## Identity
| Field | Value |
|---|---|
| Archetype | `role/balanced` |
| Playstyle push | hunt the bargain, skip the rip-off |
| Tags favored | `stat/luck`; no strain lean |
| Difficulty to play | medium |
| Unlock condition | challenge **High Roller**: end a wave holding 150 currency (about three waves without shopping when solo) |

## Starting kit
Tesla Coil. Luck +20. (The plan said Auto-Shotgun, but that weapon is itself an unlock, and a starting weapon must be available from the start.) Numbers: `game/content/base/characters/the-gambler.json`.

## Unique rules
1. **Every wave starts with one random bonus**, for that wave only: +50% damage, +40% attack speed, +30% crit chance, +30% move speed or +12 armor. It rises over your head and stays by your panel.
2. **Every shop card costs up to 30% more or less than normal**, rolled per card. A reroll rolls the price too. ▼ or ▲ stands where the coin is, and the box says the normal price.
3. **A locked card keeps the price it was locked at.**

Selling, rerolling, fusing and the team revive cost the normal amount.

## Growth
Luck brings better tiers and rarer cards; cheap cards let it buy more of them. Exclusive implant: **Jackpot Gland** (Head).

## Co-op role
| Players | Notes |
|---|---|
| 1 | As described |
| 2–4 | Only its own shop swings. In a pool, the team pays the swung price |
| Out | The shop is the same |

Camera: none.

## Visual / audio identity
A stolen cream lab coat worn wide open, teal inside, and a hat of three stacked tokens. Model accepted by the user (2026-12-29); brief: `art-src/character/the-gambler/brief.json`.

## Worst combo
Rerolling for −30% cards. Limits: each reroll costs more, and the average price is the normal one.

## Open / TBD
- TBD (user): do you look at the prices, or buy what you wanted anyway?

## Review notes

### 2026-12-29 ability review (user: abilities should be unique, useful, coherent; "some forced builds is okay, just should be meaningful and balanced")
- Rule 1 added: outside the shop the character had nothing of its own. The first values were half as big and made no difference. Numbers: `docs/balance/2026-12-29-character-feel.md`.
