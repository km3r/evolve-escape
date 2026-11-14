# Mutation: Spotter Lens

Status: Proposed · Owner: systems-designer · Last updated: 2026-11-14

| Field | Value |
|---|---|
| Kind / strain / slot | implant · `strain:neural` · `slot:head` |
| Tags | `mutation:implant` `strain:neural` `slot:head` `trigger:on-hit` `effect:status` |
| Exclusive | **Sightline only** (`exclusiveTo: character/sightline`); available when Sightline is unlocked |
| Card text | +10% crit chance on hand-aimed hits. Hand-aimed crits mark the target: it takes more damage from everyone. One mark at a time. |

## Why
Turns Sightline's crits into a team call-out ("hit that one"): a co-op verb from the most selfish character, and a solo payoff on bosses.

## Rules
- Modifier: `stat/crit-chance` +10%, filter `mode:aimed`, `when: aimed`.
- Effect: `trigger:on-hit`, `if: { aimed: true, crit: true }` → `verb/apply-status` **`status/mark`** (the registered mark: same value and duration as Flare Pistol's, `statuses.json`). No new status, no new number.
- **One Lens mark at a time:** a new mark ends the previous Lens mark. Needs the pending `maxActive` param on `verb/apply-status` (also wanted by Flare Pistol's "1 mark per weapon" and Cryoflare Beacon), keyed per owner + mutation.
- Only the weapon's **own** hand-aimed hits qualify: Hydra Gland extra shots, Ricochet bounces, chain jumps and reactions never mark (they are follow-ups or carry "no unique effects").
- Recursion: applying a status deals no damage and fires no `on-hit`, so it can't chain (§3).

| Value | Range → balance |
|---|---|
| Crit | +5–15% (implant band ≈ 2× a serum, `progression.md` §3.1a; Focus Serum is +8%) |
| Mark | registry `status/mark` (unchanged) |

## Interactions
| With | How | Guard |
|---|---|---|
| Flare Pistol mark (any player) | same status: strongest only per enemy | §5.5 |
| Cryo-line 3 Brittle | different instance types sum in the vulnerability pool | +60% cap |
| Railgun pierce | each pierced enemy is a root hit and may crit | one Lens mark at a time |
| Targeting Eye | both Head implants: can't hold both | slot |
| Bosses | marks apply (no resist flag) | pool cap, strongest only |

## Worst combo
Sightline at high crit marking every boss window while allies stack Brittle: bounded by strongest-only marks and the +60% pool cap; the mark gives no extra damage of its own.

## Co-op
| Players | Notes |
|---|---|
| 1 | +10% crit and a mark that helps your own autos and later shots |
| 2–4 | The mark buffs everyone on that target; one marked enemy per Sightline |

## Review notes
