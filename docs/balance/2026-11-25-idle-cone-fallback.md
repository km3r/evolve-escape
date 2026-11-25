# Balance report: idle cone fallback (N1 Issue 23 trap line)

Status: Proposed · Owner: balance-analyst · Last updated: 2026-11-25

Date: 2026-11-25 · Analyst: balance-analyst · Data source: real sim (Evolve.Core, SimVersion 4) on branch `n1-issue-23`, content fingerprint `5A6A85EDB88DE193` (after the change) · Seeds: sweep 1–10, confirmation 11–30 (20 seeds), 1P and 4P. Deterministic.

## Summary
1. **Incinerator:** the 6° / 2-target jet idles at 0.73–0.76× the SMG (a trap at 1P). **10° / 2** puts it at **0.77 / 0.80** and is committed.
2. **Acid Sprayer:** at 1 fallback target it idles at **0.59×** whatever the angle (a trap). **2 targets / 5°** gives **0.80 / 0.82**, but that **breaks sim test A1** ("the jet hits fewer than the hand cone", hand cone = 2). **Not committed:** this needs a decision (see Routed).
3. **Napalm Lance:** 4° / 2 idles at **0.90 / 0.96×** the Gunship Drone. That is not a trap, so it stays as is. 1 target would make it one (0.70 / 0.73).

## Assumptions
- **Trap line** (combat-and-controls.md "third pass", Balance check): idle (HandAimShare 0) ≥ 0.80× the same-tier auto reference (band 0.75–0.85), and below the same weapon at 0.35 share.
- **References:** Security SMG for tier 1, Gunship Drone (the Evolved auto) for Napalm Lance.
- **Bot:** `human-normal` for every row (7° aim error, kiting, standoff), so only the hand share changes. Idle = `HandAimShare=0,ObjectiveAimShare=0`; 0.35 = stock `human-normal`; 1.0 = `HandAimShare=1,ObjectiveAimShare=1`.
- **Waves:** Biome 1 non-boss slots W1–W3 and W5: `cellblock-survive`, `cellblock-purge`, `cellblock-survive-c1`, `checkpoint-hold`, on Normal. The boss waves are left out because one big target makes the cone's angle and target count moot.
- **Build:** each player carries only that one weapon at tier 1 (Lance as Evolved E1), with no character, mutations or items. God mode is on, so nobody goes down.

## Method
- New `wave` mode in `docs/balance/tools/pack-harness` (config: `cfg/idle-cone.cfg`). It plays each real wave per seed through `RunSession`.
- **eDPS** = all Hit + StatusTick damage by players (burn included, overkill included) ÷ players ÷ wave seconds, averaged per wave, then over the 4 waves.
- Candidates were applied as temporary content copies (`EconomySim.PatchedCopy`); the data files were edited only for the final values.
- The sweep covered Incinerator 2–3 targets × 6/8/10/12/15° and Acid 1–2 targets × 5/8/10/12/15° on seeds 1–10. The confirmation ran on seeds 11–30.
- The seed-to-seed spread of the mean is 0.3–1.7 DPS, so the standard error on each idle ratio is about ±0.01.

## Findings (most severe first)
| # | Severity | Finding | Evidence | Number or design problem? |
|---|---|---|---|---|
| F1 | High | Acid Sprayer idle 0.59× (trap). With 1 target the angle does nothing (0.59 from 5° to 15°) | Table A | **Design (test invariant)**: the only data fix is 2 fallback targets, which equals the hand cone's 2 and fails A1 |
| F2 | High → fixed | Incinerator idle 0.73 (1P) / 0.76 (4P) at 6° / 2 | Table A | Number |
| F3 | Medium (not fixed here) | Flare Pistol idle 0.65 / 0.62 (trap). Even at 0.35 share it is only 0.94 / 0.95× the SMG | Table B | Number (Flare data; predates Issue 23) |
| F4 | Medium (not fixed here) | Cryo Grenade idle **1.75 / 1.96×** the SMG, above the auto reference (breaks the ceiling); still below its own 0.35 share (2.01 / 2.23) | Table B | Number, probably Hold-wave crowd AoE; needs its own pass |
| F5 | Low | Railgun idle 0.97 / 0.98×, at the ceiling but under it; 0.35 share 2.3× | Table B | Watch |
| F6 | Low | Napalm Lance idle 0.90 / 0.96×, above the 0.85 band but under 1.0 and well under 0.35 share (1.26 / 1.25) | Table A | Watch; no change (raising weak options beats cutting) |

## Recommended changes
| Target | Current | Proposed range | Reason | Metric that confirms it |
|---|---|---|---|---|
| `incinerator.json` `delivery.params.fallbackHalfAngleDegrees` | 6 | **10** (committed; 10–12) | 0.77 / 0.80 idle at 2 targets; the widest angle inside the weapons.md range (4–10); 12° gives 0.81 / 0.82 but leaves that range. 3 targets would equal the hand cone (A1) | Playtest: Incinerator idle-share damage per wave ÷ SMG ≥ 0.75 |
| `incinerator.json` `fallbackTargets` | 2 | keep 2 | — | — |
| `acid-sprayer.json` `fallbackTargets` | 1 | **2** (after the A1 decision) | 0.80 / 0.82 idle; 5° stays a thin stream next to the 20° hand cone; 0.35 share 1.46 / 1.50, so aiming still pays | Same, for Acid |
| `acid-sprayer.json` `fallbackHalfAngleDegrees` | 5 | keep 5 (8 → 0.85 / 0.85, the upper edge) | Smallest angle that clears the line once targets = 2 | — |
| `napalm-lance.json` cone fallback | 4 / 2 | keep | Not a trap; 1 target → 0.70 / 0.73 (a trap) | Lance idle ÷ Gunship stays < 1.0 |

## Routed to designers
- **combat-designer + Issue 23 builder (F1):** `AimedFallbackTests.A1_BaseCones_DeclareTheirJetInData` asserts `FallbackTargets < Targets` for every base cone. Acid's hand cone hits only 2, so the only jet that clears the trap line (2 targets at 5°) fails that assert. The options are:
  - **(a) Recommended.** Relax A1 so the jet must be narrower in angle and hit no more targets (`<=`), then set Acid `fallbackTargets` 2. The narrow angle keeps the jet visibly the plain shot, and pools stay hand-only.
  - **(b)** Raise Acid's hand `targets` to 3 (a hand buff that moves the 0.35 / 1.0 numbers; this is combat-designer's call).
  - **(c)** Accept Acid as a trap when idle (against the spec).
- **combat-designer (F3, F4):** the Flare Pistol is weak at every share. The Cryo Grenade idle beats the auto reference, so check its fallback lob (sight rule) against crowds on Hold.
- **combat-designer:** the weapons.md table rows for Incinerator (6° → 10°) and Acid (pending) should follow the data.

## Raw tables
**Table A: confirmation, seeds 11–30.** eDPS is per player, mean of 4 waves. Ratios are against the SMG (Lance against the Gunship). The SMG is 19.76 at 1P and 19.60 at 4P; the Gunship Drone is 34.36 at 1P and 32.71 at 4P.

| Weapon (fallback °/targets) | Idle 1P | Idle 4P | 0.35 share 1P | 0.35 share 4P | 1.0 share 1P / 4P |
|---|---|---|---|---|---|
| Incinerator 6/2 (before) | 14.44 (0.73) | 14.84 (0.76) | 22.22 (1.12) | 23.10 (1.18) | 32.62 / 31.88 (1.65 / 1.63) |
| **Incinerator 10/2 (after)** | 15.30 (**0.77**) | 15.59 (**0.80**) | 22.60 (1.14) | 23.38 (1.19) | same (hand only) |
| Acid Sprayer 5/1 (current) | 11.59 (0.59) | 11.60 (0.59) | 27.53 (1.39) | 28.06 (1.43) | 38.39 / 37.11 (1.94 / 1.89) |
| Acid Sprayer 5/2 (candidate) | 15.82 (**0.80**) | 16.03 (**0.82**) | 28.91 (1.46) | 29.48 (1.50) | same |
| Napalm Lance 4/2 (kept) | 30.94 (0.90) | 31.26 (0.96) | 43.22 (1.26) | 41.04 (1.25) | — |
| Napalm Lance 4/1 (rejected) | 24.07 (0.70) | 23.86 (0.73) | — | — | — |

**Sweep, seeds 1–10: idle ÷ SMG (19.82 at 1P, 19.48 at 4P), 1P / 4P**

| Incinerator | 6° | 8° | 10° | 12° | 15° |
|---|---|---|---|---|---|
| 2 targets | 0.74 / 0.75 | 0.76 / 0.77 | 0.78 / 0.80 | 0.81 / 0.82 | 0.85 / 0.85 |
| 3 targets | 0.78 / 0.81 | 0.80 / 0.84 | 0.84 / 0.88 | 0.89 / 0.91 | 0.92 / 0.96 |

| Acid Sprayer | 5° | 8° | 10° | 12° | 15° |
|---|---|---|---|---|---|
| 1 target | 0.59 / 0.59 | 0.59 / 0.60 | 0.59 / 0.60 | 0.59 / 0.59 | 0.59 / 0.60 |
| 2 targets | 0.80 / 0.81 | 0.85 / 0.86 | 0.87 / 0.88 | 0.89 / 0.91 | 0.92 / 0.92 |

**Table B: other aimed weapons, seeds 1–10, idle / 0.35 share ÷ SMG, 1P | 4P**

| Weapon | 1P | 4P |
|---|---|---|
| Flare Pistol | 0.65 / 0.94 | 0.62 / 0.95 |
| Railgun | 0.97 / 2.35 | 0.98 / 2.26 |
| Cryo Grenade | 1.75 / 2.01 | 1.96 / 2.23 |

These numbers don't match the builder's (one wave, 3 seeds: Incinerator 0.63 idle, 0.91 at 0.35). The difference is in method. This pass averages four waves, uses `human-normal` for every row and runs 20 seeds. The ranking and the trap calls agree.

## Review notes
- 2026-11-25 (main session): F1 applied as option (a): A1 now asserts the jet is narrower in angle and hits no more targets (`<=`); Acid Sprayer `fallbackTargets` 1 → 2. check.ps1 PASS (8/8).
