# Item: Minimalist Kit

Status: Approved (user, 2026-11-05) · Owner: systems-designer · Last updated: 2026-11-04

## Effect (player-facing text)
+10% damage for each empty weapon slot.

## Rules (precise)
- `stat/damage` +0.10 `increased` **per** empty weapon slot (`perCount` with count source `count/empty-weapon-slots`), read live.
- An Evolved weapon fills one slot (fusion frees one). Slots = the character's `weaponSlots` (4 in the slice).
- Counts at most `weaponSlots − 1` (you always hold ≥ 1 weapon; an empty loadout gives nothing to boost).

| Field | Value |
|---|---|
| Tags | none (rule item; `perCount` data field) |
| Rarity / tier | item tier 2 · **unique** (one per player) |
| Price range | 40–55 base |
| Stackable | no (unique) |
| Ownership in co-op | per player |

## Intent
Makes **fusion** a build direction: each Evolved weapon frees a slot that now pays. "Two Evolved weapons and nothing else" becomes a nameable build (pillar 3). Also a real choice against buying a 4th weapon.

**New:** count source `count/empty-weapon-slots` (same `perCount` feature as Adaptive Cortex Serum).

## Interactions
| With | How | Guard |
|---|---|---|
| Fusion | +10% per freed slot | Evolved power target already counts the freed slot; balance checks the sum |
| Selling weapons mid-run | sell to gain % | sell value < price, so selling is a loss in currency |
| Adaptive Cortex, Neural 2 | same step-3 pool | additive |

## Worst combo
1 Evolved weapon + 3 empty slots = +30%. Per-wave eDPS of a single weapon ×1.3 is still far below 4 weapons; it rewards the strongest single Evolved (Napalm Lance). Balance: compare "1 Lance + Kit" vs "Lance + 2 T4" per wave.

## Open / TBD
- TBD (balance): +8–12% per slot.

## Review notes
