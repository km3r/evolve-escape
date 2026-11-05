# Mutation: Shard Spine

Status: Approved (user, 2026-11-05) · Owner: systems-designer · Last updated: 2026-11-04

| Field | Value |
|---|---|
| Kind / strain / slot | implant · `strain:cryo` · `slot:torso` |
| Tags | `mutation:implant` `strain:cryo` `slot:torso` `trigger:on-kill` `element:cryo` |
| Exclusive | **Cryo Failure only** (`exclusiveTo: character/cryo-failure`) |
| Card text | Enemies you kill while frozen burst into 3 ice shards that seek nearby enemies. |

## Why
Cryo Failure's solo gap: freezing pays off only with a native second element (`cryo-failure.md` Co-op 1P). Shard Spine gives a solo payoff for freezing alone.

## Rules
- `trigger:on-kill`, if the target was **frozen or Frosted** when the killing damage resolved (a Shatter kill counts) → `verb/spawn-projectile` ×3 from the corpse toward the 3 nearest enemies within 6 u (fewer if fewer), `element:cryo`, 1 chill each (+1 Deep chill).
- Shard damage = **40%** of the killing hit after step 4. For a reaction kill, it uses the reaction's **triggering** hit, never the reaction damage (no Shatter amplification).
- Shards are **follow-ups** (depth +1, coefficient ×0.5), `canReact: false`. **No self-trigger:** a shard kill never spawns more shards (§3, one effect ID per chain).
- Projectile tags: `delivery:projectile` `element:cryo`, no family.

| Value | Range → balance |
|---|---|
| Shards | 2–3 |
| Damage | 30–50% of the killing hit |
| Seek radius | 5–7 u |

## Interactions
| With | How | Guard |
|---|---|---|
| Freeze uptime | only frozen kills count | lockout (≤ 50% uptime) |
| Ricochet Rounds | shards are `delivery:projectile` → a shard hit could bounce | Ricochet is `on-hit`; follow-up chain, depth 3; shard → bounce → stop |
| Cryo-line 3 Brittle | shards hit Brittle enemies harder | pool cap |

## Worst combo
Packed wave, frozen line, Railgun pierce kill: 5 kills → 15 shards at once. Each is depth 1 and can't re-trigger; damage follows the killing hit (Railgun T4 ≈ 135 → 54 per shard). Balance: per-wave eDPS from shards ≤ ~0.3× a T4 weapon (proposal).

## Co-op
Credit: only **your** kills (on-kill), even on enemies an ally froze. Readability: shards use the Cryo crystal shape with your owner trail.

## Review notes
