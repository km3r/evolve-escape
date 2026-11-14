# Regression list

Owner: qa-lead · Last updated: 2026-11-13

Cases to re-run before every build that goes to playtest. Added from shipped test plans (`TP-*` IDs). **Automated?** names the test that covers it today; "partial" = the test exists but misses part of the check (see the 2026-11-07 coverage review in `test-plans/m3-run-structure.md` § Coverage status).

Every build: `dotnet test` (sim), `evolve-runner validate`, `evolve-runner golden`, the exported `--selftest`, and the 50-seed `economy --run run/biome-1 --players 1,4` sweep (0 crashes, 0 stalls).

## M2 (build craft), carried into the M3 playtest
| ID | Area | Check | Automated? |
|---|---|---|---|
| TP-M2-01 | Run loop | wave → break → … → won; ready gate | yes: `RunLoopTests.Run_GoesWaveBreakWave…` |
| TP-M2-03/04 | Commands | every rejection: reason + hash unchanged | partial: `BadActions_AreRejected…` (3 rows); `EveryBreakAction_Rejects…` asserts nothing when a command succeeds |
| TP-M2-05 | Replay | 4P run with every action verifies | partial: `BreakActions_AreRecorded…`, `Bots_TakePicks…` |
| TP-M2-06 | Break | nudge never forces | yes: `Nudge_CountsDown_ButNeverForces…` |
| TP-M2-13 | Rerolls | cost curves, separate counters, 0-currency fail | partial: `StatPickTests.Reroll…` (mutation-pick counter not) |
| TP-M2-15 | Preview | preview = real stats | yes: `Preview_MatchesTheRealStats…` |
| TP-M2-19/20 | Implants/strains | confirm, replace losses, set toggle | yes: `ImplantTests`, `StrainTests` |
| TP-M2-27 | Shop | lock keeps card + price across breaks | yes: `Lock_SurvivesRerolls_AndTheNextBreak` |
| TP-M2-31/32 | Fusion | gate, fee, refund, fresh state | yes: `FusionTests` |
| TP-M2-36 | Evolved | each Evolved idle vs by hand | partial: `PendingPieceTests` (one per Evolved) |
| TP-M2-40 | Bots | 50 seeds × 1–4P, 0 crashes | yes: runner `run` / `economy` |
| TP-M2-71 | Wave end | cooldowns/buffs cleared | yes: `QaPlanFixTests.G03_…` |
| TP-M2-78 | Deployables | mine caps and mark detonation | partial: `CryoflareBeacon_…` |
| C1 (S-4) | Cascade | chain Shatter budget | no (M2 A12) |
| R8, R13 | Input | unplug mid-shop / mid-confirm | manual |

## M3 (run structure)
| ID | Area | Check | Automated? |
|---|---|---|---|
| TP-M3-01/03 | Biome | every slot in order; replay bit-for-bit (incl. arena switches) | yes: `BiomeRunTests`, `ArenaSwitches_ReplayBitForBit` |
| TP-M3-09/11 | Limits | soft limit ramps spawns only (Q-091); hard limit fails, run continues; wipe still loses | yes: `WaveLimitTests` (spawn cap +30% not checked) |
| TP-M3-13 | Limits | fast-clear bonus fades 25% per 5 s, 0 at soft (Q-099) | yes: `TimeBonusTests` |
| TP-M3-15/18/24/32 | Objectives | each type ends exactly on its goal | partial: Hunt, Hold, Lockdown, Escape end tests; "shut vent spawns nothing" untested |
| TP-M3-25 | Objective targets | no procs, lifesteal or rewards | partial: `AVent_TakesDamageOnly…` (burn + kill credit only) |
| TP-M3-37 | Vote | resolution table + replay | partial: `ChoicePointTests` (2P tie, default, grace, replay) |
| TP-M3-39/40 | Rewards | paid once; lost on fail | partial: Extra money once, fail loses it |
| TP-M3-44 | Special shop | that break only | weak: the next break is never reached in the test |
| TP-M3-49/51 | Second wind | spend on return, wave-end keeps the charge (BUG-0006) | yes: `SecondWindTests` |
| TP-M3-54 | Bosses | wind-up lint ≥ 24 f | partial: lint runs on every behaviour; only a lunge fixture is tested |
| TP-M3-55 | Bosses | one phase per burst; breather shields | yes: `BossTests.ABigHit_Clamps…` |
| TP-M3-66/67 | Lockdown AI | sync need, widening, anti-stall | yes (1P, 2P): `LockdownAiTests` |
| TP-M3-73 | Results | outcomes cleared / survived / lost; self-test builds results at 1–4P | yes: `HudViewTests`, self-test |
| TP-M3-75 | Bots | 50 seeds × 1P/4P × every branch, 0 stalls | yes (report, not a CI gate): `economy` sweep |
| TP-M3-87 | Same tick | objective beats wipe; no charge spent | partial: only via `wave win`, not a real last kill |
| R8, R15, R17 | Input | unplug in a sync, a vote, a second wind | manual |

## Playtest fixes (2026-11-13)
| ID | Area | Check | Automated? |
|---|---|---|---|
| BUG-0007 | Front end | with **physical** input: Enter/A on the title and PLAY (and PLAYTEST › a scenario), then select joins that device and moves its cursor; also pad + keyboard both pressed in the menu, and Results › Same team again | partial: self-test starts select with a stale router join; the real-key path is manual (scripted keys skip `GodotInput.Poll`) |
| BUG-0011 | Weapons | Spore Pod cloud damage scales with tier; Hydra Gland and Cryo-Lattice work with Cryo Grenade | automated (Bug0011Tests) |
| BUG-0008 | Select | launch countdown line is whole at 1P ("· A now · B cancels") and 4P | manual (screenshot) |
