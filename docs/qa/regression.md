# Regression list

Owner: qa-lead · Last updated: 2027-01-01

Cases to re-run before every build that goes to playtest. Added from shipped test plans (`TP-*` IDs). **Automated?** names the test that covers it today; "partial" = the test exists but misses part of the check (see the 2026-11-07 coverage review in `test-plans/m3-run-structure.md` § Coverage status).

Every build: `game/tools/check.ps1`, then 50 seeds of `evolve-runner run --difficulty difficulty/hard --profile human-normal` at 1, 2, 3 and 4 players (0 crashes, no "stuck" line).

Names without a file are in `RegressionRowTests` (0.2, 2027-01-01). `qa-probes.ps1` runs the real client without a window.

## M2 (build craft), carried into the M3 playtest
| ID | Area | Check | Automated? |
|---|---|---|---|
| TP-M2-01 | Run loop | wave → break → … → won; ready gate | yes: `RunLoopTests.Run_GoesWaveBreakWave…` |
| TP-M2-03/04 | Commands | every rejection: reason + hash unchanged | yes: `EveryBreakAction_RejectsWhatItCantDo…` (all 21 actions; a new one must add its row) |
| TP-M2-05 | Replay | 4P run with every action verifies | yes: `FourPlayerRuns_WithEveryBreakAction_ReplayExactly` |
| TP-M2-06 | Break | nudge never forces | yes: `Nudge_CountsDown_ButNeverForces…` |
| TP-M2-13 | Rerolls | cost curves, separate counters, 0-currency fail | yes: `StatPickTests.Reroll…`, `MutationRerolls_HaveTheirOwnCounter…` |
| TP-M2-15 | Preview | preview = real stats | yes: `Preview_MatchesTheRealStats…` |
| TP-M2-19/20 | Implants/strains | confirm, replace losses, set toggle | yes: `ImplantTests`, `StrainTests` |
| TP-M2-27 | Shop | lock keeps card + price across breaks | yes: `Lock_SurvivesRerolls_AndTheNextBreak` |
| TP-M2-31/32 | Fusion | gate, fee, refund, fresh state | yes: `FusionTests` |
| TP-M2-36 | Evolved | each Evolved idle vs by hand | yes: `EveryEvolvedWeapon_HurtsIdle_AndByHand` (every recipe); feel stays with the 0.2 verdicts |
| TP-M2-40 | Bots | 50 seeds × 1–4P, 0 crashes | yes: runner `run`, with the stuck-run watchdog |
| TP-M2-71 | Wave end | cooldowns/buffs cleared | yes: `QaPlanFixTests.G03_…` |
| TP-M2-78 | Deployables | mine caps and mark detonation | partial: `CryoflareBeacon_…` |
| C1 (S-4) | Cascade | chain Shatter budget | yes: `ChainShatters_InACrowd_StayInBudget` (20 s, not 60; speed is the bench's job) |
| R8, R13 | Input | unplug mid-shop / mid-confirm | yes: `qa-probes.ps1` (shop, two pads at once). By hand: an implant confirm left open |

## M3 (run structure)
| ID | Area | Check | Automated? |
|---|---|---|---|
| TP-M3-01/03 | Biome | every slot in order; replay bit-for-bit (incl. arena switches) | yes: `BiomeRunTests`, `ArenaSwitches_ReplayBitForBit` |
| TP-M3-09/11 | Limits | soft limit ramps spawns only (Q-091); hard limit fails, run continues; wipe still loses | yes: `WaveLimitTests` (spawn cap +30% not checked) |
| TP-M3-13 | Limits | fast-clear bonus fades 25% per 5 s, 0 at soft (Q-099) | yes: `TimeBonusTests` |
| TP-M3-15/18/24/32 | Objectives | each type ends exactly on its goal | yes: end tests per type; `AShutVent_SpawnsNothing` |
| TP-M3-25 | Objective targets | no procs, lifesteal or rewards | partial: `AVent_TakesDamageOnly…` (burn + kill credit only) |
| TP-M3-37 | Vote | resolution table + replay | yes: `Votes_ResolveByTheTable_AndReplay` (1–4P) |
| TP-M3-39/40 | Rewards | paid once; lost on fail | partial: Extra money and Bonus item both ways (`ABonusItem_…`, 1P and 4P); Extra XP only when won |
| TP-M3-44 | Special shop | that break only | yes: `TheSpecialShop_IsGoneInTheNextBreak` |
| TP-M3-49/51 | Second wind | spend on return, wave-end keeps the charge (BUG-0006) | yes: `SecondWindTests` |
| TP-M3-54 | Bosses | wind-up lint ≥ 24 f | partial: lint runs on every behaviour; only a lunge fixture is tested |
| TP-M3-55 | Bosses | one phase per burst; breather shields | yes: `BossTests.ABigHit_Clamps…` |
| TP-M3-66/67 | Lockdown AI | sync need, widening, anti-stall | yes (1P, 2P): `LockdownAiTests` |
| TP-M3-73 | Results | outcomes cleared / survived / lost; self-test builds results at 1–4P | yes: `HudViewTests`, self-test |
| TP-M3-75 | Bots | 50 seeds × 1P/4P × every branch, 0 stalls | yes (sweep, not a CI gate): a stuck wave is now a PROBLEM and exit code 1 |
| TP-M3-87 | Same tick | objective beats wipe; no charge spent | yes: `TheLastKill_BeatsAWipeOnTheSameTick…` (a real shot; 1, 2 and 4P) |
| R8, R15, R17 | Input | unplug in a sync, a vote, a second wind | yes: `qa-probes.ps1` (Lockdown AI, 4P tied vote, second wind). By hand: fire held through the pause |

## Playtest fixes (2026-11-13)
| ID | Area | Check | Automated? |
|---|---|---|---|
| BUG-0007 | Front end | with **physical** input: Enter/A on the title and PLAY (and PLAYTEST › a scenario), then select joins that device and moves its cursor; also pad + keyboard both pressed in the menu, and Results › Same team again | yes: `qa-probes.ps1` front-end (real Enter, D and arrow keys). By hand: a real pad; Results › Same team again |
| BUG-0011 | Weapons | Spore Pod cloud damage scales with tier; Hydra Gland and Cryo-Lattice work with Cryo Grenade | automated (Bug0011Tests) |
| BUG-0008 | Select | launch countdown line is whole at 1P ("· A now · B cancels") and 4P | by hand (screenshot, 2027-01-01 at 1P): the countdown is now a card of its own |

## 0.2 (2027-01-01)
| ID | Area | Check | Automated? |
|---|---|---|---|
| BUG-0016 | Vote | a player leaves after someone voted for the Exchange | yes: `VoteLeaveTests`, self-test "a player leaves during the vote" |
| TP-02-01 | Bots | a wave, boss or break that can't end is named and its replay saved | yes: `StuckWatchdogTests` |

Still partial, and why: TP-M2-78 (the mark's rules aren't built, see known issues), TP-M3-09/11 (spawn cap +30% has no public number), TP-M3-25 and TP-M3-54 (each piece has its own test; nobody has needed the full cross).
