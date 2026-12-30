# Art review log

Status: Draft · Owner: art-director · Last updated: 2026-11-20

One file per review round: `YYYY-MM-DD-<batch>-r<n>.md` (e.g. `2026-11-14-b0-r1.md`). The loop and the pass/fail checklist are in [`../m6-art-plan.md`](../m6-art-plan.md) §2 and §4. Only the user gives verdicts. Committed screenshots go in `img/<round-id>/` (one accepted 4P + grayscale pair per round, JPEG ≤ 1280 px, ≤ 250 KB); working shots stay in the gitignored `art-src/<class>/<name>/gen/review-r<n>/`.

## Rounds
| Round | Date | Batch | Assets | Decisions asked | Result | File |
|---|---|---|---|---|---|---|
| B0 r1 | 2026-11-14 | B0 style anchors | Baseline, Crawler, Security SMG | plan; Q-121, Q-122; concept picks; Q-073 A/B/C; Q-120 motion | Crawler, SMG accepted; Q-073 C; rig "invest now"; Baseline revise | [2026-11-14-b0-r1.md](2026-11-14-b0-r1.md) |
| B2 r1 | 2026-11-15 | B2 weapons | 13 base weapons (primitives) + aim pose | approach; in game held/orbit; held fix | all 13 accepted; r2: 6 Evolved accepted (**B2 closed**) | [2026-11-15-b2-r1.md](2026-11-15-b2-r1.md) |
| B3 r1 | 2026-11-15 | B3 mid enemies | 6 mid enemies, AI pipeline (enemy-mid class) | concepts; meshes; remesh rebuild; Lunger eye bar | all 6 accepted: Lunger, Guard, Shield Projector (AI); Sentry, Sniper Drone, Bloater (primitives); r4: elites + both bosses accepted; r5: boss motion accepted (**B3 closed**) | [2026-11-15-b3-r1.md](2026-11-15-b3-r1.md) |
| B4 r1 | 2026-11-15 | B4 Containment kit | 6-piece slice, primitives vs AI | proposal; primitives from concepts; value treatments | primitives designed from the AI concepts, cream a little darker (Q-124); wired into the 5 Containment arenas; r3/r4 floor, boundary walls, vent effects, terminal sites, door (**B4 closed**) | [2026-11-15-b4-r1.md](2026-11-15-b4-r1.md) |
| B5 r1 | 2026-11-15 | B5 VFX: elements | element projectile cores + dual halo, enemy bullets, status looks on model enemies; iGPU bench | r1 looks | cores and status looks accepted; bullet rim thicker (3.5 px); r1b Crawler rebuilt from primitives, accepted | [2026-11-15-b5-r1.md](2026-11-15-b5-r1.md) |
| B5 r2 | 2026-11-15 | B5 VFX: reactions | six reaction bursts (shards, hex ring, blast, crack, chain, bloom) | r2 looks | all six accepted | [2026-11-15-b5-r2.md](2026-11-15-b5-r2.md) |
| B5 r3 | 2026-11-15 | B5 VFX: markers | friendly-area glyphs, heal pickup states, level-up burst | r3 looks | glyphs dropped ("element glyph unneeded"); heal states and level-up burst kept | [2026-11-15-b5-r3.md](2026-11-15-b5-r3.md) |
| B5 r4 | 2026-11-16 | B5 VFX: attacks, vent | beam/lunge bar, slam shock wall + debris, vent spawn charge, stage flicker/stutter, crack, smoke | r4 looks | bar given character (wavy core, pulses, dark rim); accepted | [2026-11-16-b5-r4.md](2026-11-16-b5-r4.md) |
| B5 lock | 2026-11-16 | B5 VFX lock | §16 VFX bench (base, power cut, boss) and the squint check | bullet rim cap; close B5 | bench passes (133 fps / 1% low 128 / GPU 6.64 ms); bullet rim capped at 25% of the radius; **B5 closed** | [2026-11-16-b5-lock.md](2026-11-16-b5-lock.md) |
| Char movement r1 | 2026-11-16 | M6 movement | all 6 characters: procedural gait (planted feet, IK, lean spring, turn, dash facing), per-character flavour in data | per-character verdict; r2 SMG | all 6 accepted; r2: orbiting weapons (SMG) point where they fire, accepted | [2026-11-16-char-movement-r1.md](2026-11-16-char-movement-r1.md) |
| M4 fixes r1 | 2026-11-16 | playtest F1, F12, F13 | Warden charge (ram look, lane = true hit area, indicator only while charging) and sweep (afterimage fan, pointed beam); smooth status looks and rim; limb-fitted implants | per-fix verdict | Accepted 2026-11-17 (F1 after r2) | [2026-11-16-m4-fixes-r1.md](2026-11-16-m4-fixes-r1.md) |
| Lockdown r1 | 2026-11-17 | Lockdown AI doors + live floor (user: walls unclear, lingering area unclear) | doors as a laser-bar cage between steel posts with state lamps; rise warning stripes + push arrows; live floor sparks, end blink, power-down | readability verdict | Accepted 2026-11-17 | [2026-11-17-lockdown-r1.md](2026-11-17-lockdown-r1.md) |
| Sweeps r1 | 2026-11-20 | playtest G3, G4 | sweep telegraphs: wind-up fills from the beam's start edge with direction arrows; each beam draws its whole sweep (a twin sweep is one circle) | readability verdict | Accepted 2026-11-20 (r2) | [2026-11-20-sweeps-r1.md](2026-11-20-sweeps-r1.md) |
| Enemy movement r1–r2 | 2026-11-16 | M6 movement | 8 moving enemies: own small rigs (`rig_enemy.py`), distance-driven legs, lean, turn, attack poses; iGPU bench 141 / 120 | per-enemy verdict | r2: Crawler calmed (half the step rate); all 8 accepted | [2026-11-16-enemy-movement-r1.md](2026-11-16-enemy-movement-r1.md) |
| Q-123 | 2026-11-15 | select portraits | live 3D models in select and the Lab | decided "Live 3D model"; implemented (`Ui/Portraits.cs`): idle clip, slow sway, locked = dark silhouette; screenshot `img/q123/` | shown with this round's report | — |
| B1b r1–r2 | 2026-11-15 | B1b implants | Myo kit (4 pieces), Bulwark v3 | concepts; AI pieces; simplified; Bulwark fit | Myo kit (primitives) and Bulwark v3 accepted; r3: Cryo, Neural, Volt kits accepted (**B1b closed**, 16 pieces) | [2026-11-15-b1b-r1.md](2026-11-15-b1b-r1.md) |
| B1a r1 | 2026-11-15 | B1a characters | Cryo Failure, Overclocked, Triage, Sightline | concept picks; lineup of 6; in game; Sightline lens | all 4 accepted; lens glint accent | [2026-11-15-b1a-r1.md](2026-11-15-b1a-r1.md) |
| B0 r3 | 2026-11-15 | B0 r2 redo | Bulwark, Brute, Railgun | concept picks; before/after | Bulwark, Railgun accepted; Brute v3 (club over the shoulder, 2,000 tris) accepted; **B0 closed** | [2026-11-15-b0-r3.md](2026-11-15-b0-r3.md) |
| B0 r2–r6 | 2026-11-14 | B0 style anchors | Baseline + the character rig | options; C vs B; clips; "glitchy" root causes; top coverage | Q-073 amended (characters = snapped texture); Baseline accepted after r6 | [2026-11-14-b0-r2.md](2026-11-14-b0-r2.md) |
| characters r1 | 2026-12-21 | characters (assetgen review) | 6 assets, 10 lint waivers | per-item verdict | 13 accept, 3 revise | [2026-12-21-characters-r1.md](2026-12-21-characters-r1.md) |
| enemies r1 | 2026-12-21 | enemies (assetgen review) | 10 assets, 17 lint waivers | per-item verdict | 14 accept, 13 revise | [2026-12-21-enemies-r1.md](2026-12-21-enemies-r1.md) |
| kit-implants-vfx r1 | 2026-12-21 | kit-implants-vfx (assetgen review) | 26 assets, 7 lint waivers | per-item verdict | 21 accept, 12 revise | [2026-12-21-kit-implants-vfx-r1.md](2026-12-21-kit-implants-vfx-r1.md) |
| weapons r1 | 2026-12-21 | weapons (assetgen review) | 19 assets, 33 lint waivers | per-item verdict | 45 accept, 7 revise | [2026-12-21-weapons-r1.md](2026-12-21-weapons-r1.md) |
| second-look r1 | 2026-12-21 | second-look (assetgen review) | 12 assets, 8 lint waivers | per-item verdict | 13 accept, 7 revise | [2026-12-21-second-look-r1.md](2026-12-21-second-look-r1.md) |
| rework r1 | 2026-12-21 | rework (assetgen review) | 8 assets, 3 lint waivers | per-item verdict | 11 accept | [2026-12-21-rework-r1.md](2026-12-21-rework-r1.md) |
| new-characters r1 | 2026-12-29 | new-characters (assetgen review) | 8 assets, 11 lint waivers | per-item verdict | 19 accept | [2026-12-29-new-characters-r1.md](2026-12-29-new-characters-r1.md) |
| new-implants r1 | 2026-12-29 | new-implants (assetgen review) | 16 assets | per-item verdict | 16 accept | [2026-12-29-new-implants-r1.md](2026-12-29-new-implants-r1.md) |

## Round file template
```markdown
# Art review <batch> r<n>

Date: YYYY-MM-DD · Shown by: art-director · Verdicts by: user

## Asked this round
- (decisions, e.g. "Q-073: A / B / C on Baseline, Crawler, SMG")

## Entries
| Asset | Version (brief vN · concept run#variant · mesh run) | Screenshots (1P · 4P · gray · before/after) | AD pre-check (gray / squint / silhouette / budget) | Verdict | Next change |
|---|---|---|---|---|---|
| chr_baseline | b1 · c<run>#<n> · m<run> | `art-src/.../gen/review-r1/…` | P / P / P / P (reasons if F) | Accept · Revise · Reject · Escalate | (the user's notes, turned into the vN+1 brief change) |

## Notes
- (round count per asset; an asset at round 3 without an Accept is escalated, plan §4)
```

- **Verdicts:** Accept (moves on to done-criteria) · Revise (same concept, with notes) · Reject (new concepts) · Escalate (after round 3: hand blockout, rethought brief, or keep the greybox; the user picks).
- **Pre-check** is art-director's pass/fail against plan §2, with the reason for each F. Assets that fail are fixed before the round is shown.

## Pipeline version per accepted asset
From 2026-11-15 every run's `provenance.json` records `pipeline`: the git commit, whether `tools/assetgen` had uncommitted edits, and a hash of the code and data used. Assets accepted before that:

| Asset | Made with the pipeline at | Reproducible by re-running? |
|---|---|---|
| chr_baseline | 757e014 (the code committed with it) | yes, at 757e014 |
| wpn_security-smg | B0 r1 working code before 757e014 (flat palette by k-means, sRGB re-encode) | no: only the committed `.glb` is authoritative |
| enm_crawler (v2, B5 r1b) | `kit.py` from `art-src/enemy-swarm/crawler-kit.json` (the B0 AI model is replaced) | yes, deterministic |
| chr_bulwark | v3 (B1b r2): mesh 20261115-043618, palette and rig re-run with the hue-weighted snap (the commit after b8e2fe9) | yes, at that commit |
| imp_myo-* | built by `kit.py` from `art-src/implant/myo-kit.json` (no GPU), before the segment-scaling change | the committed `.glb` is authoritative (a rebuild now gives fewer triangles, same look) |
| imp_cryo-*, imp_neural-*, imp_volt-* | `kit.py` from `art-src/implant/strains-kit.json` | yes, deterministic |
| wpn_railgun | f3eb821-era code (quantile calibration) | no: only the committed `.glb` is authoritative |
| enm_brute | 23d9b4f | yes, at 23d9b4f |
| chr_cryo-failure, chr_overclocked, chr_triage, chr_sightline | 50165f1 | yes, at 50165f1 |
| enm_lunger, enm_guard | the B3 r1 commit (remesh, glow band, edge smoothing) | yes, at that commit (`creature-rebuild` from the raw Pixal3D runs on disk) |
| enm_shield-projector | mid-B3 code before the remesh and edge smoothing | no: only the committed `.glb` is authoritative |
| enm_sentry, enm_sniper-drone, enm_bloater | `kit.py` from `art-src/enemy-mid/machines-kit.json`, `bloater-kit.json` | yes, deterministic |

Rule from here on: a committed asset is authoritative; re-running a newer pipeline on it is a new version that needs its own review.

