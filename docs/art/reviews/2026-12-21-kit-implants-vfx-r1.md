# Art review kit-implants-vfx-r1 (kit-implants-vfx)

Date: 2026-12-21 · Shown by: `assetgen review sheet` · Verdicts by: user (2026-12-21) · Recorded by: `assetgen review record`

## Asked this round
- Per-item verdict (Q-164 volume tier): 26 asset(s), 7 pending lint waiver(s).

## Sheets
- Committed pair (Q-122): [sheet-colour.jpg](img/kit-implants-vfx-r1/sheet-colour.jpg) · [sheet-grey.jpg](img/kit-implants-vfx-r1/sheet-grey.jpg)
- Working shots (gitignored): `art-src/review/gen/2026-12-21-kit-implants-vfx-r1/` (colour, silhouette, grey and squint sheets; tiles; `review.html`)
- 4P max-zoom crowd shot: not taken (run `assetgen review sheet ... --crowd` with the client built, or pass --crowd-image)
- Golden set beside the batch: chr_baseline, chr_bulwark, enm_crawler, enm_brute, wpn_security-smg, wpn_railgun, evo_coilgun, imp_myo-head, imp_myo-torso, imp_myo-arms, imp_myo-legs, env_containment-wall, env_containment-pillar, env_containment-cover, env_containment-crate, env_containment-vent, env_containment-terminal
- Note: 26 assets: more than the 12 a sheet should hold (Q-164); consider splitting

## Entries
| Asset | Version (last commit) | Screenshots | Lint pre-check | Verdict | Next change |
|---|---|---|---|---|---|
| imp_cryo-arms | 0e3c759 2026-11-15 | tile `tiles/imp_cryo-arms.png` | waived value | Accept |  |
| imp_cryo-head | 0e3c759 2026-11-15 | tile `tiles/imp_cryo-head.png` | waived value | Accept |  |
| imp_cryo-legs | 0e3c759 2026-11-15 | tile `tiles/imp_cryo-legs.png` | waived value | Revise | Some jaggedness |
| imp_cryo-torso | 0e3c759 2026-11-15 | tile `tiles/imp_cryo-torso.png` | waived value | Revise | Some weirdness and jagged |
| imp_myo-arms | 8ba3055 2026-11-15 | tile `tiles/imp_myo-arms.png` | waived value | Revise | Idek what I'm looking at |
| imp_myo-head | 8ba3055 2026-11-15 | tile `tiles/imp_myo-head.png` | waived value | Revise |  |
| imp_myo-legs | 8ba3055 2026-11-15 | tile `tiles/imp_myo-legs.png` | waived value | Accept |  |
| imp_myo-torso | 8ba3055 2026-11-15 | tile `tiles/imp_myo-torso.png` | waived value | Revise | Clipping |
| imp_neural-arms | 0e3c759 2026-11-15 | tile `tiles/imp_neural-arms.png` | waived value | Accept |  |
| imp_neural-head | 0e3c759 2026-11-15 | tile `tiles/imp_neural-head.png` | waived value | Accept |  |
| imp_neural-legs | 0e3c759 2026-11-15 | tile `tiles/imp_neural-legs.png` | waived value | Accept |  |
| imp_neural-torso | 0e3c759 2026-11-15 | tile `tiles/imp_neural-torso.png` | waived value | Accept |  |
| imp_volt-arms | 0e3c759 2026-11-15 | tile `tiles/imp_volt-arms.png` | waived reserved,value | Accept |  |
| imp_volt-head | 0e3c759 2026-11-15 | tile `tiles/imp_volt-head.png` | waived reserved,value | Accept |  |
| imp_volt-legs | 0e3c759 2026-11-15 | tile `tiles/imp_volt-legs.png` | waived reserved,value | Accept |  |
| imp_volt-torso | 0e3c759 2026-11-15 | tile `tiles/imp_volt-torso.png` | waived reserved,value | Accept |  |
| env_containment-door | e3605d7 2026-11-15 | tile `tiles/env_containment-door.png` | waived value | Revise | Don't think we need the ceiling piece on it? |
| env_containment-vent-critical | 83e38e3 2026-11-15 | tile `tiles/env_containment-vent-critical.png` | waived reserved | Revise | Jagged mess of a model |
| env_containment-vent-damaged | 83e38e3 2026-11-15 | tile `tiles/env_containment-vent-damaged.png` | waived reserved | Revise | Jagged mess as well |
| env_containment-vent-shut | 83e38e3 2026-11-15 | tile `tiles/env_containment-vent-shut.png` | lint ok | Accept |  |
| env_containment-vent | 83e38e3 2026-11-15 | tile `tiles/env_containment-vent.png` | waived reserved | Revise |  |
| vfx_core-bolt | 4d048a6 2026-11-15 | tile `tiles/vfx_core-bolt.png` | lint ok | Accept |  |
| vfx_core-drops | 4d048a6 2026-11-15 | tile `tiles/vfx_core-drops.png` | waived triangles | Accept |  |
| vfx_core-flame | 4d048a6 2026-11-15 | tile `tiles/vfx_core-flame.png` | waived triangles | Accept |  |
| vfx_core-orb | 4d048a6 2026-11-15 | tile `tiles/vfx_core-orb.png` | waived triangles | Accept |  |
| vfx_core-shard | 4d048a6 2026-11-15 | tile `tiles/vfx_core-shard.png` | lint ok | Accept |  |

## Lint waivers
| Waiver (asset / lint) | Reason | Assets it covers | Verdict | Note |
|---|---|---|---|---|
| `vfx_core-drops/triangles` | projectile core over the 2-40 tri player-projectile budget (M6 B5 r1 cores, accepted); instanced, so cheap; trim or raise the vfx budget (art-director) | vfx_core-drops | Accept (approved) |  |
| `vfx_core-flame/triangles` | projectile core over the 2-40 tri player-projectile budget (M6 B5 r1 cores, accepted); instanced, so cheap; trim or raise the vfx budget (art-director) | vfx_core-flame | Accept (approved) |  |
| `vfx_core-orb/triangles` | projectile core over the 2-40 tri player-projectile budget (M6 B5 r1 cores, accepted); instanced, so cheap; trim or raise the vfx budget (art-director) | vfx_core-orb | Accept (approved) |  |
| `imp_volt-*/reserved` | the Shock element colour #FFF05A itself is dE2000 12.9 from pickup gold #FFC83D (< 15); a style-guide conflict between section 5 and section 18 #7, not this asset (art-director) | imp_volt-arms, imp_volt-head, imp_volt-legs, imp_volt-torso | Accept (approved) |  |
| `env_containment-vent*/reserved` | the vent is a hazard: section 5 allows hostile red on hazards, but master.json gives the hostile swatch no hazard class | env_containment-vent, env_containment-vent-critical, env_containment-vent-damaged | Revise (stays pending) | env_containment-vent-critical: Jagged mess of a model / env_containment-vent-damaged: Jagged mess as well |
| `imp_*/value` | implant median within 15 L* of the Baseline or Bulwark body median (approximated on unlit albedo); implants also carry the strain glow, so judge on the Issue 17 sheet | imp_cryo-arms, imp_cryo-head, imp_cryo-legs, imp_cryo-torso, imp_myo-arms, imp_myo-head, imp_myo-legs, imp_myo-torso, imp_neural-arms, imp_neural-head, imp_neural-legs, imp_neural-torso, imp_volt-arms, imp_volt-head, imp_volt-legs, imp_volt-torso | Revise (stays pending) | mixed verdicts on the assets sharing this waiver, so it stays pending: accept on 11 assets / revise on imp_cryo-legs (Some jaggedness), imp_cryo-torso (Some weirdness and jagged), imp_myo-arms (Idek what I'm looking at), imp_myo-head, imp_myo-torso (Clipping) |
| `env_containment-door/value` | the door is dark steel (median L* 32) but placed as a solid obstacle (55-85, Q-124); not placed in any arena yet | env_containment-door | Revise (stays pending) | Don't think we need the ceiling piece on it? |

## Notes
- Reply as given:

```text
# Art review kit-implants-vfx-r1: verdicts the user gave in tools/art-review, finished 2026-12-21T17:57:45-08:00
imp_cryo-arms: accept
imp_cryo-head: accept
imp_cryo-legs: revise - Some jaggedness
imp_cryo-torso: revise - Some weirdness and jagged
imp_myo-arms: revise - Idek what I'm looking at
imp_myo-head: revise
imp_myo-legs: accept
imp_myo-torso: revise - Clipping
imp_neural-arms: accept
imp_neural-head: accept
imp_neural-legs: accept
imp_neural-torso: accept
imp_volt-arms: accept
imp_volt-head: accept
imp_volt-legs: accept
imp_volt-torso: accept
env_containment-door: revise - Don't think we need the ceiling piece on it?
env_containment-vent-critical: revise - Jagged mess of a model
env_containment-vent-damaged: revise - Jagged mess as well
env_containment-vent-shut: accept
env_containment-vent: revise
vfx_core-bolt: accept
vfx_core-drops: accept
vfx_core-flame: accept
vfx_core-orb: accept
vfx_core-shard: accept
vfx_core-drops/triangles: accept
vfx_core-flame/triangles: accept
vfx_core-orb/triangles: accept
imp_volt-*/reserved: accept
env_containment-vent*/reserved: revise - env_containment-vent-critical: Jagged mess of a model / env_containment-vent-damaged: Jagged mess as well
imp_*/value: revise - mixed verdicts on the assets sharing this waiver, so it stays pending: accept on 11 assets / revise on imp_cryo-legs (Some jaggedness), imp_cryo-torso (Some weirdness and jagged), imp_myo-arms (Idek what I'm looking at), imp_myo-head, imp_myo-torso (Clipping)
env_containment-door/value: revise - Don't think we need the ceiling piece on it?
```
