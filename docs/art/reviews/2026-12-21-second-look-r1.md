# Art review second-look-r1 (second-look)

Date: 2026-12-21 · Shown by: `assetgen review sheet` · Verdicts by: user (2026-12-21) · Recorded by: `assetgen review record`

## Asked this round
- Per-item verdict (Q-164 volume tier): 12 asset(s), 8 pending lint waiver(s).

## Sheets
- Committed pair (Q-122): [sheet-colour.jpg](img/second-look-r1/sheet-colour.jpg) · [sheet-grey.jpg](img/second-look-r1/sheet-grey.jpg)
- Working shots (gitignored): `art-src/review/gen/2026-12-21-second-look-r1/` (colour, silhouette, grey and squint sheets; tiles; `review.html`)
- 4P max-zoom crowd shot: not taken (run `assetgen review sheet ... --crowd` with the client built, or pass --crowd-image)
- Golden set beside the batch: chr_baseline, chr_bulwark, enm_crawler, enm_brute, bos_warden-unit, wpn_security-smg, wpn_railgun, evo_coilgun, imp_myo-head, imp_myo-torso, imp_myo-arms, imp_myo-legs, env_containment-wall, env_containment-pillar, env_containment-cover, env_containment-crate, env_containment-vent, env_containment-terminal

## Entries
| Asset | Version (last commit) | Screenshots | Lint pre-check | Verdict | Next change |
|---|---|---|---|---|---|
| chr_triage | 7d53c32 2026-11-15 | tile `tiles/chr_triage.png` | waived silhouette,value | Revise | Still jagged |
| enm_shield-projector | 3c87952 2026-11-16 | tile `tiles/enm_shield-projector.png` | waived rig | Revise | Still jagged |
| imp_cryo-legs | e8aefe1 2026-11-15 | tile `tiles/imp_cryo-legs.png` | waived value | Accept |  |
| imp_cryo-torso | e8aefe1 2026-11-15 | tile `tiles/imp_cryo-torso.png` | waived value | Accept |  |
| imp_myo-arms | cd0567d 2026-11-15 | tile `tiles/imp_myo-arms.png` | waived value | Accept |  |
| imp_myo-head | cd0567d 2026-11-15 | tile `tiles/imp_myo-head.png` | waived value | Accept |  |
| imp_myo-torso | cd0567d 2026-11-15 | tile `tiles/imp_myo-torso.png` | waived value | Accept |  |
| env_containment-vent | 4b04de7 2026-11-15 | tile `tiles/env_containment-vent.png` | waived reserved | Accept |  |
| env_containment-vent-damaged | 4b04de7 2026-11-15 | tile `tiles/env_containment-vent-damaged.png` | waived reserved | Accept |  |
| env_containment-vent-critical | 4b04de7 2026-11-15 | tile `tiles/env_containment-vent-critical.png` | waived reserved | Accept |  |
| wpn_security-smg | fd71f26 2026-11-15 | tile `tiles/wpn_security-smg.png` | waived silhouette,value | Accept |  |
| evo_gunship-drone | d89f3b6 2026-11-15 | tile `tiles/evo_gunship-drone.png` | waived triangles | Revise | Looks weird but boring |

## Lint waivers
| Waiver (asset / lint) | Reason | Assets it covers | Verdict | Note |
|---|---|---|---|---|
| `enm_shield-projector/rig` | rig uses 'dish' and 'leg_C' (no centre side in section 14); rename or extend the part list | enm_shield-projector | Revise (stays pending) | Still jagged |
| `evo_gunship-drone/triangles` | primitive kit build over the 600-tri weapon/Evolved budget (accepted in M6 B2); re-segment the round parts or raise the Evolved budget | evo_gunship-drone | Revise (stays pending) | Looks weird but boring |
| `env_containment-vent*/reserved` | the vent is a hazard: section 5 allows hostile red on hazards, but master.json gives the hostile swatch no hazard class | env_containment-vent, env_containment-vent-critical, env_containment-vent-damaged | Accept (approved) |  |
| `chr_triage/value` | median L* of the unlit albedo below the character band 55-85 (dark suits and hair seen from above); the lint approximates the toon lineup render, recheck on the Issue 17 sheet | chr_triage | Revise (stays pending) | Still jagged |
| `wpn_security-smg/value` | grey-dark / charcoal / olive body puts the median L* under the weapon band 45-80 (kit spec asks L* 50-75); unlit-albedo approximation, recheck on the Issue 17 sheet before recolouring | wpn_security-smg | Accept (approved) |  |
| `imp_*/value` | implant median within 15 L* of the Baseline or Bulwark body median (approximated on unlit albedo); implants also carry the strain glow, so judge on the Issue 17 sheet | imp_cryo-legs, imp_cryo-torso, imp_myo-arms, imp_myo-head, imp_myo-torso | Accept (approved) |  |
| `chr_triage/silhouette` | IoU over the section 18 limit (0.72-0.82 vs Sentry/Bulwark); size, colour and the hostile accent separate them in play. Shapes to revisit in the next batch (Issue 17 review) | chr_triage | Revise (stays pending) | Still jagged |
| `wpn_security-smg/silhouette` | IoU over the section 18 limit (0.81 vs Auto-Shotgun); size, colour and the hostile accent separate them in play. Shapes to revisit in the next batch (Issue 17 review) | wpn_security-smg | Accept (approved) |  |

## Notes
- Reply as given:

```text
# Art review second-look-r1: verdicts the user gave in tools/art-review, finished 2026-12-21T18:28:00-08:00
chr_triage: revise - Still jagged
enm_shield-projector: revise - Still jagged
imp_cryo-legs: accept
imp_cryo-torso: accept
imp_myo-arms: accept
imp_myo-head: accept
imp_myo-torso: accept
env_containment-vent: accept
env_containment-vent-damaged: accept
env_containment-vent-critical: accept
wpn_security-smg: accept
evo_gunship-drone: revise - Looks weird but boring
enm_shield-projector/rig: revise - Still jagged
evo_gunship-drone/triangles: revise - Looks weird but boring
env_containment-vent*/reserved: accept
chr_triage/value: revise - Still jagged
wpn_security-smg/value: accept
imp_*/value: accept
chr_triage/silhouette: revise - Still jagged
wpn_security-smg/silhouette: accept
```
