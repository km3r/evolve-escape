# M3 code, UI, QA, architecture and performance review: digest

Status: Draft (fixes applied 2026-11-07) · Owner: main session (merging six reviews) · Last updated: 2026-11-07

Six parallel reviews of the M3 build (read-only): sim correctness, client/UI code, architecture (tech-architect, full report `docs/tech/2026-11-07-architecture-review-m3.md`), QA coverage (qa-lead; updated `docs/qa/regression.md`, `known-issues.md`, the M3 plan's coverage section), UI from 16 screenshots (ui-ux-designer; review note in `docs/design/ui-ux.md`), performance (Release runner + GPU bench). Fix status is tracked in the last column; "→ Q" means a user decision in `docs/open-questions.md`.

## Sim correctness
| # | Finding | Sev | Fix |
|---|---|---|---|
| S1 | Solo Escape is won by going down with a second wind once the pad is open (no exited player needed) | major | fixed (batch 1) |
| S2 | Curve budgets jump at each soft-limit step (the scale multiplies the cumulative total); vent easing ignored before the curve ends | major | fixed (batch 1) |
| S3 | The boss breather isn't immunity: hits still proc on-hit, statuses, lifesteal; adds keep spawning | major | fixed (batch 1) |
| S4 | Interrupted boss attacks leave ghost beam/ring telegraphs | major | fixed (batch 1) |
| S5 | `evolve-runner run` forces Cellblock A, so bot reports for M3 waves were on the wrong arena | major | fixed (batch 1) |
| S6 | Arena fallback uses the run's first biome, not the slot's biome | latent | fixed (batch 1) |
| S7 | Unhashed outcome state: spawn markers, pending purchase, threat spent, shell/vuln/armor-break fields; pick hash collisions | major | fixed (batch 1) |
| S8 | Loader accepts data that throws later (time bonus, soft limit, special shop offers, Lockdown AI arrays, Hunt sockets, a choice with no valid branch) | minor | fixed (batch 1) |
| S9 | A locked 5th Special-shop card survives into 4-card breaks | minor | fixed (batch 1) |
| S10 | Wave-end 2b order: time bonus should pay before the branch reward | minor | fixed (batch 1) |
| S11 | A dash in flight survives the wave end | minor | fixed (batch 1) |
| S12 | Live floor fires ~half as often as specified | minor | fixed (batch 1) |
| S13 | Bot flow fields never see door changes | minor | fixed (batch 1) |
| S14 | Drones keep old-arena positions after an arena switch | minor | fixed (batch 1) |
| S15 | The legacy perSecond spawn path ignores objective hooks | minor | noted (no M3 wave uses it) |

## Client and UI
| # | Finding | Sev | Fix |
|---|---|---|---|
| U1 | Players under the Escape gas lose their identity colour; no shape marker on characters | blocker | fixed (batch 2) |
| U2 | Results run time "0:00" | — | debug-skip artifact (all ticks ran under `run goto`); real runs count every tick |
| C1 | A pad disconnected at results is re-joined at select and blocks launch; results ignore disconnects | major | fixed (batch 2) |
| C2 | The sync window bar assumes a 4 s window; the UI counts armed sectors itself | major | fixed (batch 2) |
| C3 | Vote board, break panels and banners keep running during a disconnect pause | major | fixed (batch 2) |
| U3 | Wave numbering: the break strip says "WAVE 7/7", the HUD "W5 / BOSS" | major | fixed (batch 2) |
| U4 | Hold has no per-zone rows; Hunt lacks "TARGETS"; Escape reads "gas 2 / 4" not "SEAL 2 / 4 · next 0:08" | major | fixed (batch 2) |
| U5 | The limit row recentres when a chip appears; long consequences overflow | major | fixed (batch 2) |
| U6 | Boss fail chip doesn't say what's lost | major | fixed (batch 2) |
| U7 | No backing plate behind the objective / boss blocks | major | fixed (batch 2) |
| U8 | 5-card shop at 3–4P: 18 px names, clipped "need", no Special shop label | major | fixed (SHOP ★ tab, "⊘ n" chips); 18 px names on 5 narrow cards → ui-ux review note (a 5-card layout) |
| U9 | Vote bracket too small; the white leader frame reads as focus | major | fixed (batch 2) |
| U10 | Results: clipped weapon names, P1's glyphs for all, empty lines differ by N | major | fixed (batch 2) |
| C4–C12 | HUD reset by tick guess; empty branch list crash; solo reopened board B; edge reset order; loss banner 1.5 s vs 2 s; hardcoded IDs; restart path; per-frame allocations; results menu vs countdown | minor | fixed (batch 2) |

## Performance
Nothing over budget in steady state (avg ~0.1 ms/tick vs 4 ms; GPU bench 155 fps on the iGPU, unchanged from M1). Single-tick 4–11 ms spikes line up with GC. Allocation sources: Shield projector ally search (boxed enumerators, ~31%), arena wall checks (~26%), modifier loops (~15%), damage breakdown strings per hit. → fixed (batch 3): allocation per tick 2–15 KB → under 1.1 KB, golden unchanged.

## QA
17 / 77 M3 functional cases fully automated, 34 partly; M3 automation candidates: 0 complete. Top risks: test loops that hang the test host when a wave ends early; no test pins solo-down vs objectives (S1 slipped through); shut vents spawning nothing is untested; proc leaks on objective targets untested. → fixed (batch 4): `TestSteps.Until`, 7 loops bounded, 6 new tests (same-tick objective vs wipe, solo down in Hold and vs the Lockdown AI, shut vents, vent statuses, hit text vs sim). Still open from QA's list: the reward-order and Special-shop-one-break tests (need a fixture biome), boss-content lint, HUD self-test per slot.

## Architecture
Sound foundation; rule 9 slips at encounters/bosses/arena mechanics (World is 6.7k lines in 20 partials; 12 M3 issues edited World.cs). Recommendations R1 state-coverage guard, R2 extract spawning/budget, R3 generic arena features + named layouts, R4 run controller / tick-boundary command queue. Done (batch 5): R1 state-coverage guard (`StateCoverageTests`, 18 more fields hashed), `HasEnemy` kind check, freeze as a status-logic capability, branch-reward flags (batch 2). Two user decisions → Q-101, Q-102. Not done: R2–R4, simVersion in replays, a runner `--hashes`/`--god`, internal World mutators.
