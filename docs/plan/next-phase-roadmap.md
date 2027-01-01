# Next phase roadmap: from the Biome 1 slice to 1.0

Status: Superseded by [`release-roadmap.md`](release-roadmap.md) (2027-01-01) · Owner: game-director · Last updated: 2026-11-21

Inputs: next-phase notes from tech-architect, art-director, ui-ux-designer, systems-designer and balance-analyst (2026-11-20, summarized here), [ADR-0004](../decisions/0004-encounter-features-and-boss-patterns.md), [ADR-0005](../decisions/0005-binary-asset-storage.md), and the M1–M5 and 2026-11-17 debriefs. Decisions: Q-160–Q-173 in [`open-questions.md`](../open-questions.md).

## Verdict
**Go, with foundations before volume.** Content roughly triples next. Each boss or hazard built on today's seams would have to be ported again later (~1,000 lines of C# per boss), and the art, UI and balance tools don't have their lints or gates yet. So the plan spends one phase on foundations (N1). After that, every content phase is mostly data and review work.

The five questions that blocked N1 (Q-160–Q-164) were decided on 2026-11-21. **N1 starts now.** N0's couch playtest and SFX listening wait until the user is back at the desk and run alongside N1. Only the bot v1 freeze (it needs playtest replays) and the Q-143–Q-146 audio choices wait on them.

Naming: phases are **N0–N6**. M0–M6 are first-playable milestones, and B0–B5 are M6 art batches (see the glossary).

## 1. Goal and what "done" means
**Goal:** a **1.0-minimum full run**. That means 3 biomes, 6 bosses, the decided systems at full width, one consistent look, a redesigned UI, and a pipeline where new content is just data. Q-160 (b), decided 2026-11-21.

**Done when:**
- A couch of 1–4 players finishes a ~35-min run (3 × 6 waves, 6 bosses) on Easy, Normal and Hard, plus A1–A5.
- Full-run balance bands pass in CI on milestone builds (Q-170).
- Every shipped asset passes `assetgen lint` and was reviewed under Q-164. No greybox remains unless it is flagged.
- Every screen uses the design system and passes the UI matrix: fit probe plus CVD and greyscale checks.
- A new weapon, enemy, boss, arena or wave modifier needs only data, a presentation entry and a spec. The add-on fixture and `evolve-runner new` prove it.
- 60 fps at 800p with 4 players on the iGPU. A Linux/Deck build runs (Q-172).
- Music and real SFX are in. There is a Steam build that can be uploaded but isn't released.

### Scope per content kind
D = decided (Q-ID) · A = assumption · 1.0 minimum per Q-160 (b).

| Kind | Slice today | 1.0 minimum | Launch target | Stretch |
|---|---|---|---|---|
| Biomes | 1 | 3 | 3 (D Q-009) | + alt Biome 2 variant |
| Arenas (wave + boss) | 5 | 15 | ~15 (A, 5 per biome, Q-096) | 21 |
| Wave types | 6 | 6 | 6 (D Q-023) | 8 (lift cart, Q-125) |
| Wave modifiers | 0 | 4 (A) | ~6 (A) | 10 |
| Enemies (distinct behaviour) | 8 | 18 (A) | ~22 (A) | 28 |
| Biome enemy variants (re-skins) | 0 | ~12 (A) | ~20 (A) | — |
| Elite traits | 3 | 4 | 5 (A) | 6 |
| Mini-bosses / biome bosses | 1 / 1 | 3 / 3 | 3 / 3 (D Q-027) | + Endless boss |
| Characters | 6 | 12–14 | ~20 (D Q-031) | 25 |
| Base weapons | 13 | 24 | ~30 (D Q-049; 40 is TBD, Q-160) | 40 |
| Evolved weapons (= recipes) | 6 | 24 | ~30 (D Q-141) | 40 |
| Strains / kit pieces | 4 / 16 | 8 / 32 | 8 / ~32 (D Q-057) | 10 / 40 |
| Serums / implants | 10 / 12 | ~22 / ~22 | ~30 / ~30 (A) | 80 total |
| Items | 11 | 35 | ~45 (A; "moderate", Q-016) | 70 |
| Elements / reactions | 4 / 6 | 4 / 6 | 4 / 6 (D Q-040) | no 5th |
| Challenges / Lab unlocks | 2 / ~9 | 15 / 35 | ~25 / ~60 (A) | 50 / 80 + cosmetics |
| Ascension | 0 | A1–A5 | A1–A10 (D Q-036, Q-062) | per-character tracking |
| Modes beyond the run | — | none | daily seed (A), Endless later (D Q-047) | both |
| Icons / VFX effects | ~35 / ~35 | ~120 / ~75 (A) | ~150–200 / ~90 (A) | — |
| Music tracks | 0 | 5 (A: menu, 3 biomes, boss) | ~8 (A) | adaptive layers |
| SFX | procedural placeholders | real core set (Q-145) | full set | — |

**Conflict to reconcile:** enemy counts disagree across the notes. Systems plans ~22 distinct enemies, art plans ~14 archetypes plus ~20 palette variants, and ADR-0005 projects 30–40. I've split the table into *enemies* and *variants* (glossary: "Enemy variant"). systems-designer and art-director should settle the numbers in `enemies.md` and the asset list. This isn't a user question unless they disagree.

## 2. The six areas
| Area | Goal | Key work (size) | Owner |
|---|---|---|---|
| **Larger scope** | A full 3-biome run at the 1.0 bar | Biome chain and cross-biome scaling, plus the transition break (M) · wave-modifier registry and plug-ins (M) · Biome 2 content (XL) · Biome 3 and the final boss (XL) · late-run clamp pass (M) · ascension A1–A5 (M) · codex, run history and challenge triggers (M each) · characters to 12–14 (L) | systems-designer, combat-designer, level-boss-designer, difficulty-designer |
| **Polish** | The differentiators *feel* distinct, and nothing janky is left | Aimed vs idle fallback (M, Q-165) · new-game load shows the stage before the initial picks (S) · elements more intuitive: per-element impact sparks, reaction readouts, a first-element hint (M; M3 C13) · open 2026-11-17 items: G1 Lockdown attack source, core wind-ups and sealed-core look, G5 strain-set clarity, G6 24 Evolved signature visuals, G8 mutation help (S–M each) · death and spawn grammar (M) · telegraph audit for every new attack (S per boss) · audio: decide Q-143–Q-146, buses and sliders (S), real SFX (M), music (L, Q-171) | combat-designer, art-director, ui-ux-designer, audio-designer |
| **Balance** | Tools that scale to 3–5× content, with gates we can trust | Bot policies as plug-ins (T3) and `human-normal` v1 frozen against playtest replays (M) · `--jobs` and JSONL output (S) · CI bands (T5, S–M) · power card on `validate --balance` (T1, M) · pairwise mutation × weapon sweep (T2, M) · replay telemetry (T4, M) · odds and economy model in C# (T6, S) · co-op batches (T7, S) · ascension curves (T8, M) · degenerate-build hunter (T9, L, after Biome 2) | balance-analyst (+ tech-architect, qa-lead) |
| **Art consistency** | ~270 new assets that look like one game | Style-guide gap fill: budgets, Biome 2–3 palette rows, new strain hexes, non-biped and boss rig standard, icon standard, `vfx_` naming (S each) · golden set: add Lunger, Warden, an icon sheet, then one 6-piece slice per biome (M) · one `assetgen lint` gate (triangles, pivot, palette, reserved hues, value band, silhouette IoU, sockets, provenance, coverage) (M) · biome-accent guardrail: ΔE ≥ 15 from player, element and reserved hues (S) · two-tier review (S process, Q-164) · art review tool: contact sheets beside the golden set with lint results, accept/reject capture, review log (M, Q-164) · volume batches (L per biome) | art-director |
| **Content pipeline** | Adding content means writing data, not editing code (rule 9) | The rule-9 refactors in §5 (L total) · `check.ps1` single gate (S) · presentation lint: reject unknown fields, coverage, Godot-free records (S–M) · interaction lint `tags.json` ↔ `interactions.md` (S) · regroup `interactions.md` by system and generate rows from tags (M) · `evolve-runner new <kind>` (S) · schemas and `dump --resolved` (M) · `--gallery <kind>` and `--boss <id> --phase n` (M) · frozen-fixture goldens per wave type, boss and player count (M) · `SimMath` wrapper (M, A) | tech-architect, systems-designer, qa-lead |
| **UI redesign** | One readable design system across 1–4P and Deck | Tokens in `presentation/ui-theme.json` plus a lint (S) · 22 px floor fix (S) · bundled font and SVG icon atlas (M) · screen router (M) · components and a gallery screen (L) · `ui-matrix` contact sheets (M) · one coordinated redesign pass over every existing screen, HUD and break included, in N2 against a launch-size stress fixture (XL, Q-162) · contextual hints (M, Q-168) · launch accessibility: remap, reassign, element CVD modes, 150% text, damage-number options, subtitles (L total) · new screens: codex, history, ascension, credits, loading (S–M each) | ui-ux-designer (+ tech-architect, art-director) |

Steam and Deck (Q-172) cut across all of these. Owners are tech-architect and qa-lead: Linux export preset, Steamworks binding spike, Steam Input, achievements, mid-run suspend, Deck glyphs and a Deck bench.

## 3. Phases
Each phase starts with `/qa-plan` and ends in a playable build, a playtest, `/playtest-debrief` and `/balance-pass` (same as the M phases). SME = slice-milestone equivalent, about one of M1–M5 (15–20 issues).

**Decided:** Q-160 (b), Q-161 (a), Q-162 (b, all screens at once), Q-163 (b, widened), Q-164 (b + review tool). Q-165 (b), Q-166 (a, no spike), Q-167 (a), Q-168 (b), Q-169 (d), Q-170 (b), Q-171 (b for now), Q-172 (a) and Q-173 (c, LFS with a history rewrite), all decided 2026-11-21.

| Phase | Playable build at the end | What lands (by area) | Exit gate | Size |
|---|---|---|---|---|
| **N0 Close the slice** (runs alongside N1) | First playable, done | Merge the perf branch (done 2026-11-21); N1 code builds on the SFX branch through an `n1` integration branch, which merges once the user approves the SFX · **M6 done-criteria couch playtest** when the user is at the desk · keep every replay (calibration data for bot v1) · polish: fix the new-game load jank | M6 bars met, or their gaps logged as N1 issues | S (0.3) |
| **N1 Foundations** | Biome 1, same content, rebuilt on the new seams; aimed feel pass | **Pipeline:** ADR-0004 spike (data patterns plus structured custom behaviours, Q-163), then port both bosses, gas, doors and live floor; cue event; deployable store; `defaults.json`; roles registry; `check.ps1`; presentation and interaction lints; `new` scaffolding; frozen goldens · **Balance:** T3, `--jobs`, T6; bot v1 freeze and T5 warn-only once N0 replays exist · **Art:** gap fill, golden set, lint gate, art review tool, references approved (Q-164) · **Repo:** Git LFS migration with a history rewrite, first thing in N1 (Q-173 (c)) · **UI:** ADR-0006 (`UiCanvas` kept, Q-166 (a)), tokens and lint, font, icon atlas, router, components, gallery, `ui-matrix`; every screen's redesign mocked on the gallery for one review · **Polish:** aimed vs fallback (Q-165), elements pass 1 · **Audio:** buses and sliders; Q-143–Q-146 when the user can listen · **Steam:** Linux preset and binding spike (Q-172) | ADR-0004 pass bar met; the add-on fixture gains a data-only boss and a data-only feature; `check.ps1` green; bot v1 inside the N0 playtest band (carried into N2 if the playtest hasn't happened) | L (1.5) |
| **N2 Biome 1 at launch density** | Biome 1 with ~13 recipes, wave modifiers and new menus | **Scope:** second recipe partners for the slice weapons (~7 Evolved), +4 items, 2 wave modifiers, strain tracker for 8 strains, recipe book v1 · **Balance:** T1 and T2, warnings on PRs · **Art:** first volume batch (7 Evolved and their signatures), icons per Q-169 · **UI:** the all-screens redesign in one pass (menu, select, HUD, level-up, break with fusion and Exchange, vote, pause, results, Lab, settings, help), the break laid out against a launch-size stress fixture (~30 weapons, 15+ stats, 8 strains); hints · **Audio:** real core SFX (Q-145) | Every new ID passes lints; no T2 outlier left unexplained; every screen passes the `ui-matrix` | L (1.5) |
| **N3 Biome 2: Overgrown Labs** | A 2-biome run (~23 min); Specimen Zero is the temporary final boss | **Scope:** biome chain and scaling; 5 arenas, 5 enemies, +1 elite, Brood and Specimen Zero as data patterns, 6 weapons, 6 recipes, Pyro and Toxin strains (8 kit pieces, ~10 mutations), 2 characters, +8 items · **Art:** Biome 2 golden slice (anchor), then volume · **UI:** boss intro cards; break fit re-check at the real pool · **Balance:** per-biome calibration, T4 telemetry, T7 · **Audio:** first music (Q-171) · **Tech:** per-biome threaded model load, handheld bench, MultiMesh swarms if needed; ADR-0005 checkpoint (Q-173) | 2-biome bands met; 60 fps at 4P with Biome 2 crowds | XL (2) |
| **N4 Biome 3 and the final boss** | The full 35-min run, with a win | **Scope:** clamp pass *first*; **The Long Lift** (Q-194): 5 arenas, 5 enemies, the Foreman and the Retriever, 5 weapons, ~5 recipes, Hive and Cardio, 3 characters, +8 items, ending · **UI:** break fit re-check at the near-full pool (no re-skin, Q-162) · **Balance:** full-run bands, T5 fails on milestone builds · **Tech:** mid-run suspend (Q-172) | Full-run win rates inside the Q-170 targets; run length 35 ± 5 min | XL (2) |
| **N5 Replay layer and release polish = 1.0 minimum** | A 1.0 release candidate | **Scope:** A1–A5, characters to 12–14, challenges to 15, items to 35, codex, run history, Lab v2 · **UI:** accessibility backlog, credits, loading screen, Deck pass, Training Cell (cut first) · **Balance:** T8, T9 · **Audio:** remaining music, final mix · **Steam:** Steam Input, achievements, Remote Play Together check · **Polish:** telegraph and death/spawn audit, content-wide flash lint | Every §1 "done" line is true; fresh-player couch test passes | L (1.5–2) |
| N6 Launch target (post-1.0, stretch) | Updates | Roster to ~20, weapons to ~30, A6–A10, daily seed, then Endless; mod packs with assets (deferred) | — | L–XL (2+) |

**Total to 1.0: ~8.5–9.5 SME**, slightly more than the whole first playable (M0–M6). N3 and N4 dominate.

## 4. Dependencies
| Work | Needs first | Why |
|---|---|---|
| Biome 2–3 bosses and hazards | ADR-0004 port (Q-163), R3 arena features, cue event | Otherwise every boss is ~1,000 lines of bespoke code, ported again later |
| Mass content (N2 onward) | `check.ps1`, presentation and interaction lints, `new` scaffolding, frozen goldens | At 3× content, silent typos and an untraceable matrix are the failure mode |
| All-screens redesign (N2) | Tokens, lint, font, icon atlas, components gallery, UI tech (Q-166), section registry (§5 #6) | Redesigning before the system exists means doing it twice; one pass keeps the screens coherent (Q-162) |
| Break (shop) layout | Components, plus a launch-size stress fixture pack | The real pool only arrives in N3–N4; the fixture stands in so the layout isn't redone (Q-162) |
| CI balance gates | T3 policies, then bot v1 frozen on N0 replays (the playtest can happen any time in N1), then T5 warn-only | An uncalibrated bot makes every band meaningless |
| Art volume batches | Gap fill, golden set, lint gate, review tiers (Q-164) | Drift gets caught by lints, not by the user |
| A biome's art volume | That biome's golden slice approved (anchor) | One approved reference per biome before any volume |
| Ascension | Wave-modifier registry, a winnable full run (N4) | Ascension is stacked modifiers on top of a win |
| Endless (N6) | Ascension, clamp pass, T8 | Late-run numbers are untested |

```mermaid
graph LR
  N0[N0 close slice] --> N1[N1 foundations]
  N1 -->|ADR-0004, lints, components| N2[N2 Biome 1 density]
  N2 -->|components, T1/T2| N3[N3 Biome 2]
  N3 -->|pool near full| N4[N4 Biome 3 + final]
  N4 -->|win state| N5[N5 replay layer = 1.0]
  N5 -.-> N6[N6 launch target]
```

## 5. Rule-9 refactors (condensed from tech-architect's audit)
| # | Hardcode today | Refactor | Size | Phase |
|---|---|---|---|---|
| 1 | Each boss is bespoke C#; `EnemyState` boss fields | Boss patterns as data, plus channels (ADR-0004) | L | N1 |
| 2 | Per-boss client draw paths and rig types (`IrisDef`, `MechDef`) | Generic part rig, one renderer per feature kind | M–L | N1 |
| 3 | Gas, doors and live floor as `World` lists | `ArenaFeature` list (R3), plus arena `layouts` | M + S–M | N1 |
| 4 | Magic `Mechanic` amount `10+n` | `SimEventType.Cue` + `verb/play-cue` | S | N1 |
| 5 | One store per persistent delivery (lobs, mines, drones) | Generic deployable store | M | N1 |
| 6 | Fixed break sections | Section registry | M | N1 (before the redesign pass) |
| 7 | No wave-modifier registry; fixed difficulty knobs | Stackable `wave-modifiers` → `RunScaling` | M | N2 |
| 8 | `Page`/`Item` enums in the menus | Screen router | M | N1 |
| 9 | UI `Icon` enum, `ShortName` string replaces, `ComingLater` list | Glyph atlas data, a weapon `short` field, settings rows as data | S–M | N1–N2 |
| 10 | Default and bench IDs in code | `presentation/defaults.json` | S | N1 |
| 11 | Free-string slot roles; stand-in role widths | Roles registry with flags | S | N1 |
| 12 | Static count sources; the `"reward/none"` rule ID | `ICountSource` plug-ins; an `IsNone` flag | S | N2 |

Deferred: mod packs with assets and plug-in assemblies (L). The data-only packs that exist today cover 1.0.

## 6. Scope check
**Pillar fit**

| Pillar | Served by | Strained by |
|---|---|---|
| 1 Chaos you can read | Value-band, silhouette and reserved-hue lints; UI tokens and the 22 px floor; telegraph audit | 24 Evolved signature VFX plus biome hazards compete for the 20% player-VFX budget |
| 2 Your hands, your build | Q-165 fallback fix | ~30 hybrid Evolved: mode and tag-catch rules get harder to explain |
| 3 Every shop a real choice | T1/T2, Q-140 odds at scale, recipe book | 8 strains dilute sets; 60 recipe links; 4P break time grows with the pool |
| 4 Arenas and bosses fight back | ADR-0004, arena features | 4 new bosses each need a co-op mechanic and a telegraph review |
| 5 Easy to start, quick to restart | Hints, load fix, mid-run suspend | More screens (codex, Lab v2, ascension) at the front door |

**Multipliers to watch**
- **Each new weapon** brings a recipe, an Evolved model, signature VFX, 2 balance reviews and an interactions row.
- **Each new character** brings a rig, 4 sockets, exclusives and a balance batch.
- **Balance matrix:** 3 difficulties × 3 profiles × 4 player counts × 50 seeds = 1,800 runs, ~15–20 min on 16 cores. Ascension multiplies it again, so the full matrix runs nightly only.
- **UI matrix:** 4 player counts × 3 resolutions × 3 text sizes × 5 colour modes = 180 shots per screen. Use a pairwise covering set (~15 shots) on PRs and the full matrix at milestone builds.

**Cut first if it runs long** (in order)
1. N6 entirely (it's already after 1.0).
2. The Training Cell; Lab v2 stays a flat list.
3. Biome enemy variants (keep the archetypes).
4. A4–A5 (ship A1–A3).
5. Characters 13–14 and items above 30.
6. Achievements.
7. The T9 hunter.

**Never cut:** 3 biomes (Q-009), the lints and gates, the aimed-feel fix, and co-op 1–4P coverage.

Passion-project fit: each phase ships something playable, so stopping after any of N2–N4 still leaves a better game.

## 7. Risks
| Risk | Impact | Mitigation | Owner |
|---|---|---|---|
| Bot calibration is a single point of failure | Every band and CI gate is noise | Freeze bot v1 on N0 replays; recalibrate per biome; report rates with confidence intervals | balance-analyst |
| The ADR-0004 port plays worse | Biome bosses stay bespoke | Warden spike with a ±5% bar; custom behaviour goes through the structured, typed pieces (Q-163), never free C# | tech-architect |
| The break rewrite breaks M2–M5 behaviour | Shop bugs on the core screen | Laid out against a launch-size stress fixture in N2; QA matrix and golden shots first; fit re-check in N3 and N4 | ui-ux-designer, qa-lead |
| `interactions.md` explodes (~1,100 lines today) | Pairs get missed; degenerate builds | Regroup by system in N1; generate rows from tags; interaction lint | systems-designer |
| Hybrid tag-catch and 8-strain dilution | Evolved outliers; sets out of reach | T1 tag budget, T2 sweep, re-run the odds model at 8 strains and 60 mutations | balance-analyst |
| AI art drift and user review fatigue | Inconsistent look; slow batches | Pinned models, golden references in every brief, lints before the user, two tiers (Q-164) | art-director |
| Handheld CPU: CPU bone posing per enemy node | Below 60 fps on Deck | Bench every phase; MultiMesh with vertex animation for swarms | tech-architect |
| Linux/Proton replay drift (71 raw `Math` calls) | Goldens and replays diverge across platforms | `SimMath` wrapper in N1; cross-platform golden check | tech-architect |
| Repo growth to 0.5–1 GiB | Slow clones and worktrees | Git LFS with a history rewrite (Q-173 (c)); watch the LFS storage and bandwidth quota | tech-architect |
| Audio left late (no music, synth SFX) | Feel and feedback lag behind the visuals | SFX source decided in N1, first music in N3 | audio-designer |
| Scope creep or burnout on a passion project | 1.0 never lands | The cut list above; a playable checkpoint every phase; launch targets stay post-1.0 | game-director |
| Licensing (FLUX Kommunity, DINOv3, music tools) | Can't release the assets | Ledger row per asset; re-check terms before N5 | art-director, audio-designer |

## 8. Decisions needed (Q-160–Q-173)
- **Decided 2026-11-21:** Q-160 (b) 1.0 minimum · Q-161 (a) foundations first · Q-162 (b) system first, then all screens at once · Q-163 (b) data patterns plus structured custom behaviour · Q-164 (b) two tiers plus an art review tool.
- **Decided 2026-11-21 (second round):** Q-165 (b) feedback plus pattern change · Q-166 (a) keep `UiCanvas`, no spike · Q-167 (a) lab terminal, string keys kept · Q-168 (b) hints plus Training Cell · Q-169 (d) mixed icons · Q-170 (b) moderate bands · Q-171 (b) packs as placeholders, final source before N5 · Q-172 (a) native Linux plus Steamworks spike · Q-173 (c) LFS with a history rewrite, once only `main` is left (N1 Issue 28).
- **Still open on unmerged branches:** Q-143–Q-146 (audio). Decide them in N1, once the user can listen.
- **Decided 2026-11-21:** Q-174 (b): the M6 playtest build gets replay keeping plus the aimed-fallback and load-order fixes if they're ready in time.
- **Left to owners:** content-pool gating by biome (needs the odds model); the 50/50 Biome 2–3 kit reuse (the user sees it at the biome golden-slice anchor review); boss rigs as rigid parts (follows ADR-0004); CI warn/fail policy details; endless power caps (N6).

## Review notes

### 2026-11-21 user decisions (main session)
- Q-160–Q-164 decided (see §8). UI: the redesign moves from piecemeal re-skins (N2–N4) to one all-screens pass in N2, which grows N2 to ~1.5 SME. Art: a review tool joins N1. Bosses: custom behaviour is allowed in a structured, data-declared form (ADR-0004 to be revised).
- The user is away from the desk, so the N0 playtest and SFX listening run alongside N1 rather than before it.
- Perf branch merged into main (user, 2026-11-21); the SFX branch waits until the user can listen. N1 PRD: `n1-foundations-prd.md`; issues (breakdown Proposed): `issues/n1-foundations.md`, with the SFX-overlapping issues marked.
