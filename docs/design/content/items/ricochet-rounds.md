# Item: Ricochet Rounds

Status: Approved (user, 2026-11-05) · Owner: systems-designer · Last updated: 2026-11-04

## Effect (player-facing text)
Your projectiles bounce once to another enemy within 4 m for 40% damage.

## Rules (precise)
- `trigger:on-hit`, source filter `all: [delivery:projectile]`, `none: [delivery:area]` → `verb/spawn-projectile` from the hit enemy toward the **nearest other** enemy within **4 u** (on screen, line of sight), **40%** of the hit after step 4.
- The bounce is a **follow-up** (depth +1, coefficient ×0.5), carries the source's element (status applies, `canReact: false` like other follow-up applications). **No unique effects:** no mark, no pierce.
- **No self-trigger:** a bounce never bounces (§3).
- Slice sources: Security SMG, Flare Pistol, Hydra Gland extras, Shard Spine shards, Cryoflare Beacon flares. Not: Cryo Grenade (`area`), Attack Drone / Gunship Drone shots (their source tags are `delivery:summon`), beams.

| Field | Value |
|---|---|
| Tags | `trigger:on-hit` |
| Rarity / tier | item tier 3 · **unique** |
| Price range | 55–75 base |
| Stackable | no |
| Ownership in co-op | per player |

## Intent
Rule-changing: gives every projectile weapon a ricochet (one of the aimed "unique effects" in `weapons.md`, here as a general rule). Rewards SMG and Flare builds.

## Interactions
| With | How | Guard |
|---|---|---|
| Security SMG (6/s) | +40% damage on a second target per hit | coeff ×0.5; bounce damage follows the 4-damage hit |
| Shard Spine shards, Hydra extras | already follow-ups / weak copies → bounce at depth 2 | depth 3; no self-trigger |
| On-hit effects of yours | bounces proc at coefficient ×0.5 | §3 |
| Flare mark | bounce never marks | mark is aimed-hit only |

## Worst combo
SMG T4 + Overclocked max heat (≈ 9.6 shots/s) + Ricochet in a pack: ~19 projectile hits/s. Bounce coefficient 0.3 (0.6 × 0.5) keeps weighted procs ≈ +50%; damage share 40%; one bounce. Balance: check the S-3 "≤ 2× SMG reference" coefficient budget with Ricochet.

## Open / TBD
- TBD (balance): 30–50% damage, 3–5 u.

## Review notes
