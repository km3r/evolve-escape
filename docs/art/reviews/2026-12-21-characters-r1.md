# Art review characters-r1 (characters)

Date: 2026-12-21 · Shown by: `assetgen review sheet` · Verdicts by: user (2026-12-21) · Recorded by: `assetgen review record`

## Asked this round
- Per-item verdict (Q-164 volume tier): 6 asset(s), 10 pending lint waiver(s).

## Sheets
- Committed pair (Q-122): [sheet-colour.jpg](img/characters-r1/sheet-colour.jpg) · [sheet-grey.jpg](img/characters-r1/sheet-grey.jpg)
- Working shots (gitignored): `art-src/review/gen/2026-12-21-characters-r1/` (colour, silhouette, grey and squint sheets; tiles; `review.html`)
- 4P max-zoom crowd shot: not taken (run `assetgen review sheet ... --crowd` with the client built, or pass --crowd-image)
- Golden set beside the batch: chr_baseline, chr_bulwark, enm_crawler, enm_brute, wpn_security-smg, wpn_railgun, evo_coilgun, imp_myo-head, imp_myo-torso, imp_myo-arms, imp_myo-legs, env_containment-wall, env_containment-pillar, env_containment-cover, env_containment-crate, env_containment-vent, env_containment-terminal

## Entries
| Asset | Version (last commit) | Screenshots | Lint pre-check | Verdict | Next change |
|---|---|---|---|---|---|
| chr_baseline | 8be6437 2026-11-14 | tile `tiles/chr_baseline.png` | waived silhouette | Accept |  |
| chr_bulwark | 8ba3055 2026-11-15 | tile `tiles/chr_bulwark.png` | waived silhouette,value | Accept |  |
| chr_cryo-failure | f3e61d1 2026-11-15 | tile `tiles/chr_cryo-failure.png` | waived silhouette | Accept |  |
| chr_overclocked | f3e61d1 2026-11-15 | tile `tiles/chr_overclocked.png` | waived silhouette,value | Accept |  |
| chr_sightline | f3e61d1 2026-11-15 | tile `tiles/chr_sightline.png` | waived silhouette,value | Accept |  |
| chr_triage | f3e61d1 2026-11-15 | tile `tiles/chr_triage.png` | waived silhouette,value | Revise | Too jagged of a model |

## Lint waivers
| Waiver (asset / lint) | Reason | Assets it covers | Verdict | Note |
|---|---|---|---|---|
| `chr_bulwark/value` | median L* of the unlit albedo below the character band 55-85 (dark suits and hair seen from above); the lint approximates the toon lineup render, recheck on the Issue 17 sheet | chr_bulwark | Accept (approved) |  |
| `chr_overclocked/value` | median L* of the unlit albedo below the character band 55-85 (dark suits and hair seen from above); the lint approximates the toon lineup render, recheck on the Issue 17 sheet | chr_overclocked | Accept (approved) |  |
| `chr_sightline/value` | median L* of the unlit albedo below the character band 55-85 (dark suits and hair seen from above); the lint approximates the toon lineup render, recheck on the Issue 17 sheet | chr_sightline | Accept (approved) |  |
| `chr_triage/value` | median L* of the unlit albedo below the character band 55-85 (dark suits and hair seen from above); the lint approximates the toon lineup render, recheck on the Issue 17 sheet | chr_triage | Revise (stays pending) | Too jagged of a model |
| `chr_baseline/silhouette` | IoU over the section 18 limit (bipeds on one shared rig: 0.85 vs Bulwark; 0.72 vs the Bloater); size, colour and the hostile accent separate them in play. Shapes to revisit in the next batch (Issue 17 review) | chr_baseline | Accept (approved) |  |
| `chr_bulwark/silhouette` | IoU over the section 18 limit (bipeds on one shared rig: 0.82-0.85 vs Baseline/Triage; 0.72-0.77 vs Sentry/Bloater); size, colour and the hostile accent separate them in play. Shapes to revisit in the next batch (Issue 17 review) | chr_bulwark | Accept (approved) |  |
| `chr_cryo-failure/silhouette` | IoU over the section 18 limit (0.71-0.76 vs the round Bloater/Sentry at 64 px); size, colour and the hostile accent separate them in play. Shapes to revisit in the next batch (Issue 17 review) | chr_cryo-failure | Accept (approved) |  |
| `chr_overclocked/silhouette` | IoU over the section 18 limit (0.76 vs the humanoid Guard); size, colour and the hostile accent separate them in play. Shapes to revisit in the next batch (Issue 17 review) | chr_overclocked | Accept (approved) |  |
| `chr_sightline/silhouette` | IoU over the section 18 limit (0.74-0.76 vs the round Bloater/Sentry); size, colour and the hostile accent separate them in play. Shapes to revisit in the next batch (Issue 17 review) | chr_sightline | Accept (approved) |  |
| `chr_triage/silhouette` | IoU over the section 18 limit (0.72-0.82 vs Sentry/Bulwark); size, colour and the hostile accent separate them in play. Shapes to revisit in the next batch (Issue 17 review) | chr_triage | Revise (stays pending) | Too jagged of a model |

## Notes
- Reply as given:

```text
# Art review characters-r1: verdicts the user gave in tools/art-review, finished 2026-12-21T17:47:34-08:00
chr_baseline: accept
chr_bulwark: accept
chr_cryo-failure: accept
chr_overclocked: accept
chr_sightline: accept
chr_triage: revise - Too jagged of a model
chr_bulwark/value: accept
chr_overclocked/value: accept
chr_sightline/value: accept
chr_triage/value: revise - Too jagged of a model
chr_baseline/silhouette: accept
chr_bulwark/silhouette: accept
chr_cryo-failure/silhouette: accept
chr_overclocked/silhouette: accept
chr_sightline/silhouette: accept
chr_triage/silhouette: revise - Too jagged of a model
```
