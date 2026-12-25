# Evolved: Siege Ram

Status: Approved (user, 2026-12-23: "Build all three") · Owner: systems-designer (recipe and tags; combat feel → combat-designer) · Last updated: 2026-12-23

User (2026-12-23): "Design fusions for both weapons" (Sledge, Riot Shield). Units and power target as in `coilgun.md`. Decision: **Q-186**.

## Recipe
| Field | Value |
|---|---|
| Parents | **Sledge** (tier 2+) + **Riot Shield** (tier 2+) |
| Fee | standard |
| Hint on Sledge | "fuses with a `family:melee` `mode:auto` weapon" |
| Hint on Riot Shield | "fuses with a `family:melee` `mode:aimed` weapon" |
| Elements | inherits the earliest fill |
| Bans | `family:melee` |

## Pitch
The tougher you are, the harder it hits: every swing lands with your whole armor behind it.

## Identity
| Field | Value |
|---|---|
| Tags | `mode:hybrid` `family:melee` `delivery:strike` `delivery:area` `tier:evolved` |
| Tag budget (§5.2) | family 1/2 · delivery 2/2 · element 0–1/2 · mode 1/1 |
| Held | **While held:** +2 armor, and melee hits heal 1% of their damage (every melee weapon) |

## Behavior
| Part | Does |
|---|---|
| Auto (always) | shield bashes: the 2 nearest within 2.6 u, a 1.2 u shove once per 2 s per enemy |
| Aimed (by hand) | a 100° swing, 3.4 u deep, up to 4 enemies, pushed **3 u** along the aim |
| Shockwave | each swing that hits also sends out a wave: 2.3 u, 20 damage **+ 3 per armor** |
| Idle | bashes only (hybrid: no fallback penalty) |

## Numbers (at E3)
| Stat | Value | Range | Intent |
|---|---|---|---|
| Swing damage | 130 | 115–140 | about a T4 Sledge hit |
| Bash damage | 44 | 38–50 | about a T4 Riot Shield bash |
| Shockwave | 20 + 3 × armor | 2–4 per armor | at 10 armor 50, at 30 armor 110 |
| Proc coefficient | swing and bash 0.9, wave 0.4 |  | the wave is a follow-up hit |

Built 2026-12-23: `game/content/base/weapons/siege-ram.json`; the leftover effect also grows with the fusion level (`scalesWithWeapon`). Measurements: `docs/balance/2026-12-23-melee-fusions.md`.

## Mutations and items it catches
Melee items, strike and area, aiming mutations at **half** (hybrid). The natural end of the melee loop: Scar Tissue's armor feeds Spiked Harness, Blood Pump **and** the shockwave.

## Co-op
1P: covers your back while you aim. 2–4P: the 3 u push can carry enemies into or out of a teammate's saws.

## Feel
A deep hit with a ground ring that grows with your armor, so the payoff is visible.

## Worst combo
**Siege Ram + the melee loop on Bulwark at 40 armor:** a 140 damage wave on every swing. Measured: strong, level with the Shatter Baton in the same build. **Limits:** one wave per swing, 0.9 swings a second, waves never trigger waves.

## Open / TBD
- It is a **hybrid**, and hybrids would then be 4 of 9 recipes against a guideline of about a third (`progression.md` §4). Reason to accept: it needs two melee weapons, so few builds reach it.
- Model (built, waiting for the user's review): the shield as the hammer's head.

## Review notes
