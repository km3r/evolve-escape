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

## Follow-up 2026-11-17: door and live-floor readability (user: "update the wall model, not obvious what is happening"; "the area effect that lingered wasn't clear")
Presentation only; the sim is unchanged. Handed to the M6 art session to restyle (it owns art).
- **Doors** (`WorldView.Doors.cs`, `force_field.gdshader`): a 1.2 u red force field in the world replaces the flat HUD tint. It has a hot top edge, a white base, ribs and climbing scan bands, and it slams up in 6 f with a flash. Red light spills on the floor both sides, so the vertical line reads end-on. A dark floor rail with lights stays for the wave once a line has been used. Rise warning: amber chevrons plus an amber ghost of the wall. Drop warning: the field blinks at 2.5 Hz, then sinks in 8 f. Shots: `2026-11-17-lockdown-doors-warning.png`, `-closed.png`.
- **Live floor** (`ground_effect.gdshader` style 1): stripes at 0.30–0.55 (vfx-language §1) and white arcs crackling along the bands (8 Hz; they drift with flash reduction). A strike as it goes live, capped at 0.7 alpha so bodies stay visible. The hot edge burns down like a fuse with the time left. Shot: `2026-11-17-lockdown-live-floor.png`.
- Not verified: the new flash kinds (`door-*`, `live-floor-*`) aren't covered by the selftest's flash log, because its scenes have no Lockdown.

## Follow-up 2026-11-20: attack sources and a small step harder (playtest 2026-11-17 G1, G2)
Source: `docs/playtests/2026-11-17-playtest-debrief.md`. The user said: "main boss attack does not look like it coming from anything. a little too easy now". Frames: `2026-11-20-lockdown-attack-sources.jpg`. Top row: sweep wind-up, sweep beam, pod in the hatch. Bottom row: pod lobbed, purge vent charging, live-floor feed. Last row: the pod's flight.

**G1: every attack comes out of something** (client only, `WorldView.CoreSources.cs` + `conduit.gdshader`; reads the core's telegraphs, so it never disagrees with the hit. The shared telegraph decals are untouched.)
| Attack | Source | Wind-up on the source |
|---|---|---|
| Sweep laser | an emitter turret on the core's crown that tracks the nearest player | swings to the beam's start edge while its lens charges red → white; then turns with the beam, with a hot bar dropping from its muzzle to the floor beam |
| Purge ring | a vent ring round the core's base (dim red at rest) | heats to white and pulls in over the 36 f; the ring leaves from it |
| Turret deploy | a hatch on the core | the pod rises out of it (first 30%), then is lobbed in an arc onto its impact ring, landing on the impact tick |
| Live floor | a floor conduit from the core to each band | the power front runs out along it and reaches the band as it goes live; it stays lit while the band is live |
| Doors | the floor rails (2026-11-17) | unchanged |

**G2: a small step harder, through threat rather than HP.** More HP would push slow teams into the 240 s limit (`human-normal` already withdraws 17–20%). Data: sweepDamage 16 → 18, purgeDamage 22 → 25, liveFloorDamage 6 → 7, podDamage 8 → 10, sweepEvery 6/6/8/6 → 5.5/5.5/7/5.5 s. All are within the spec's damage tiers. Boss scenario, Normal, 30 seeds:

| | before | after |
|---|---|---|
| `skilled` real: died / HP lost (median) | 53% / 144% | 63% / 156% |
| `skilled` god kill time (median / p90) | 91.7 / 114.1 s | 89.8 / 132.4 s |
| `human-normal` god kill time; withdraws | 142.8 s; 20% | 161.9 s; 17% |
| 2P `skilled` god kill time | 119.2 s | 117.1 s |

Fight length is about the same (the spread is seed noise); damage taken is up about 8%. Bots don't dodge, so the death rates overstate it; the user's next playtest is the check.
