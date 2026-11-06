# Known issues

Owner: qa-lead · Last updated: 2026-11-06

Open bugs that playtesters should know about. Link each bug file in `bugs/`.

## Open bugs
| Bug | Severity | What you'll see |
|---|---|---|
| [BUG-0001](bugs/BUG-0001-held-weapons-overlap.md) | S4 | two or more aimed weapons draw on top of each other |
| [BUG-0003](bugs/BUG-0003-nudge-forces-ready.md) | S3 | 2P+: when the nudge countdown ends, the last player is readied (spec: never forced) |
| [BUG-0004](bugs/BUG-0004-riot-vest-no-hp-gain.md) | S3 | Riot Vest (and +max HP cards) add max HP but not current HP |
| [BUG-0005](bugs/BUG-0005-console-help-missing-give-mutation.md) | S4 | console `help` doesn't list `give mutation` (it works) |

## Not built yet in M2 (don't report as bugs)
From `interactions.md` Review note 2026-11-06 and the M2 issues; plan `test-plans/m2-build-craft.md`.
- No before → after preview for weapons, combine or fusion (stat offers only).
- Buying a twin with 4 weapons fails "no free weapon slot"; sell first (decision pending, plan G02).
- Hybrid hand hits don't count at half for Neural 3; Hydra Gland ignores hybrids (Cryoflare flares get no extra shots).
- Napalm Lance fallback isn't limited to the first enemy.
- Cryoflare Beacon: mines still arming when a flare marks don't detonate; the mark has no active-target limit.
- Rot Grinder drops a cloud per 60 f cooldown, not per revolution that hits.
- Effect cooldowns are per weapon type: two copies of one weapon share them (Cryo-Lattice).
- Effect cooldowns and timed buffs (Myo 3, Reactive Plating) can carry into the next wave after a very quick break (plan G03).
- `give mutation` replaces a filled implant slot without the confirm (use level-up offers to see it).
