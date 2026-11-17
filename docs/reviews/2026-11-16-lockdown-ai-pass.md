# Lockdown AI boss pass (playtest M4 F2)

Status: Proposed · Owner: level-boss-designer (spec) · Last updated: 2026-11-16

Source: `docs/playtests/2026-11-16-m4-debrief.md` F2, where the user said "too easy; attack animations too quick or missing; unique moves don't all work". Spec: `docs/design/content/bosses/lockdown-ai.md`. Before/after frames: `2026-11-16-lockdown-ai-pass.jpg`. The "before" frames use greybox models because the worktree had no model import cache yet.

## Audit (every move vs the spec)
| Move | Sim | Telegraph / animation | Threat 1–4P | Verdict → fix |
|---|---|---|---|---|
| Sweep laser | works (40 f, 120°, 60 f beam, one hit per player) | arc decal, then a hot beam bar | yes; it hits anyone who doesn't dash across | OK. No core wind-up pose (art, M6) |
| Turret deploy | Sentries spawn; **no pod impact** | **no ring marker**: Sentries just appeared | Sentries only | **Fixed**: pod impact ring r 1.2 (45 f), then a light hit (8) where the Sentry lands |
| Door seal / segment rise | push-out works; **no light hit** | stripes 90 f / 60 f, readable | harmless | **Fixed**: a player inside a rising segment is pushed and takes a light hit (8, `doorPushDamage`); i-frames dodge it |
| Door patterns (P3) | work (single / pair / ring / hub) | flicker / stripes | n/a | OK |
| Live floor (P3) | works (2 bands in the target's quadrant, zone ticks) | outlined bands, then hatched | yes | OK. Deviation kept: the quadrant is the *nearest-to-core* player's, not the busiest (same at 1P) |
| Purge ring (P3, Meltdown) | hit works | **broken**: the r 24 disc flooded the arena red for ~2 s and the travelling ring was never drawn; the wind-up front ran out in 0.6 s, suggesting a ring that wasn't there | invisible damage | **Fixed**: the telegraph carries the ring's radius (`TelegraphState.Ring`). The decal shows the ring charging at r 2, then a white band travelling at 12 u/s, clear behind it. The Warden's ring gets the same |
| Meltdown | works | **broken**: the shell stayed open through the breather; the HUD showed "CORE OPEN 0.0" and the core played its closing flicker for the rest of the fight | n/a | **Fixed**: the shell shuts for the breather, then "CORE EXPOSED" with no closing warning (`OpenLeft` = +∞) |
| Terminals / sync / windows | work | lit ring + chime glow | n/a | OK |

## Difficulty retune (data)
Balance-pass boss scenario (`run goto 6` + 400 currency + 660 xp), Normal, 1P. Kill time is measured with `--god` (fight length for a team that survives).

| | before | after |
|---|---|---|
| `skilled` kill time, god (median / p90) | 59.6 / 80.9 s | 94.6 / 142.4 s |
| `skilled` kill time, real (median); died | 59.6 s; 20% | 99.0 s; 50% |
| `human-normal` kill time, god; hard-limit withdraws | 93.4 s; 3% | 144.7 s; 17% |
| 2P `skilled` kill time, god | 81.0 s | 125.3 s |
| windows per phase (strong 4-weapon bot) | 1 | 2 |

Changes: core HP 2400 → **4500** (the floor of the spec's 4,500–7,000 range); deploy every 20/20/25 → **16/16/20** s; live floor every 12 → **10** s; new `podRadius` 1.2 / `podDamage` 8 and `doorPushDamage` 8. The sweep cadence stays at spec (6/6/8/6 s): a 1.6× longer fight already shows ~1.6× more attacks. Golden unchanged (its scenario has no boss).

## Risks and follow-ups
- **`human-normal` withdraws 17%** (spec check: < 2%). That bot profile isn't calibrated yet (balance pass F1). The user's own play is the anchor: watch for withdraws in the next playtest, and have difficulty-designer re-check after human-normal v1.
- Bots die more (`skilled` 20% → 50%): their main damage source is the core's sweep and ring, which bots don't dash through. Humans dodge telegraphs, so this overstates the threat for people.
- 2P runs ~30% longer than 1P (`hpByPlayers` 1.8), before and after; that's for difficulty-designer.
- Art (sent to the M6 art session): core wind-up poses (sweep hum, purge flare), a pod drop visual, restyling the ring band, and the sealed core looking pale in phases 2+ (likely status looks overriding the dark shell).
