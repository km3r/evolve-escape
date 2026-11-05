# Mutation: Taunt Gland

Status: Approved (user, 2026-11-05) · Owner: systems-designer · Last updated: 2026-11-04

| Field | Value |
|---|---|
| Kind / strain / slot | implant · `strain:myo` · `slot:head` |
| Tags | `mutation:implant` `strain:myo` `slot:head` `effect:support` `effect:proximity` |
| Exclusive | **Bulwark only** (`exclusiveTo: character/bulwark`) |
| Card text | +50% Threat. Allies within 6 m take 10% less damage; you take 5% less. |

## Why
Bulwark's job is "the team works behind me". Today that's only aggro; Taunt Gland makes standing near the tank a real choice (proximity, `coop.md` §1) and gives the solo player a self-version.

## Rules
- `stat/threat` **+50% over base**, in the same units as Bulwark's +100–200% (additive; the Threat DR clamp of 30% is unchanged).
- **Ally aura** (`effect:aura`-like, but a passive player effect, not a weapon): allies within **6 u** get damage reduction **10% × (1 + your Support power)**, max 20%. It joins each ally's §5.10 DR product and the `playerDrCap` 0.65 clamp.
- **Self:** you get **5%** (solo fallback rule: 50% on self, `coop.md` §2), also in co-op.
- `effect:support` no-stack: two Taunt Glands on one ally → the strongest applies.
- Stops at once when you're out (auras stop, §5.6).

| Value | Range → balance |
|---|---|
| Threat | +30–60% |
| Ally DR | 8–12% (max 20% with Support power) |
| Radius | 5–7 u |

**New:** a passive proximity effect (`verb/buff` with `target: allies-in-radius`, re-evaluated every 30 f). Existing verb, new target selector.

## Interactions
| With | How | Guard |
|---|---|---|
| Ally armor / Threat DR | multiplicative in the DR product | `playerDrCap` 0.65 |
| Crowding penalty | more Threat, the penalty still spreads aggro | `combat-and-controls.md` |
| Second Bulwark | strongest applies | support no-stack |

## Worst combo
4P: Bulwark with Taunt Gland + 3 allies stacked on it: every ally −10% (−20% with heavy Support power). Bounded by the DR cap and by the proximity cost (allies must stand in the crowd the tank pulls).

## Co-op
| Players | Notes |
|---|---|
| 1 | 5% self DR + Threat (Threat DR) |
| 2–4 | The tank's support role: allies within 6 u. Ring visible as a faint owner-colour circle (ui-ux) |

## Review notes
