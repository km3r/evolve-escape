# Test plan: M3 Run structure

Status: Proposed · Owner: qa-lead · Last updated: 2026-11-06 · Verdict: Not run

Spec: `docs/plan/issues/m3-run-structure.md` (Issues 1–18; 2, 3, 4, 11, 12 Done), `content/waves/m3-wave-types.md`, `content/biomes/containment.md`, `content/bosses/warden-unit.md`, `content/bosses/lockdown-ai.md`, `content/branch-rewards.md`, `interactions.md` §11, `core-loop.md`, `ui-ux.md` §11–§17 (all Proposed), digest `docs/reviews/2026-11-06-m3-specs-digest.md` (conflicts C1–C10, Q-091–Q-100).

**Scope:** `run/biome-1` (Containment: W1 Survive · W2 Purge · Choice 1 → W3 Hunt / Lockdown / Survive · Warden Unit · W4 Hold (2 Hold zones) · Choice 2 → W5 Escape / Lockdown hardened / Hunt (2P+) · Lockdown AI), the six wave types, soft and hard limits, branch rewards incl. the Special shop, wave-end order, solo second wind, both bosses, the results screen. M3 is solo-first; every system runs 1–4 slots (bots fill the rest). **Out of scope:** wave modifiers, Easy/Hard, research data (placeholder), Exchange trading (M5 stub), 2P+ marker revives and revive-across-doors (M5, digest), Biomes 2–3.
**Verify codes:** U = xUnit · H = headless runner (`run`, `economy`, `golden`, `replay`) · V = data validation / lint · S = engine self-test · M = manual (exported build, console, F3). **✓ name** = already automated (don't re-run by hand). Numbers come from data; spec values appear only as examples.
**Expected values follow the digest's recommendations** (C1–C10, Q-091 (b), Q-094 (a), Q-095 (i)+(ii), Q-097 (a), Q-098 (a)+(x), Q-100 with the C5 change). If the user picks otherwise, change only the rows tagged with that Q.
**Exit (Ready):** U/H/V/S green (480+ sim tests, golden, `validate`, exported self-test); 50-seed bot runs of `run/biome-1` at 1P and 4P × every forced branch with 0 crashes and 0 stalls; no open S1/S2; the M3 playtest checklist and the deferred M2 checklist done; charters C1–C8 run with findings filed; Q-091–Q-100 answered.

## Spec gaps found
Cross-doc conflicts the digest already settles (C1–C10) aren't repeated here. These are new, found by QA.
| ID | Gap | Proposal | Noted in | User? | Cases |
|---|---|---|---|---|---|
| G01 | **Second wind spends the charge before the objective check.** §11.10 and ui-ux §14 (digest: "confirmed") say a solo 0 HP on the tick the objective is met spends no charge. Build: `OnPlayerOut` spends it at damage time (`World.cs` → `World.Revive.cs`), before the end-of-tick objective check. [BUG-0006](../bugs/BUG-0006-second-wind-charge-spent-on-winning-tick.md) | Spend the charge in the end-of-tick wipe step, after the objective check | `interactions.md` | no | 87 |
| G02 | **"Down" is modelled as out.** The build sets `_out` during the down; only the wipe check counts a pending second wind as up. A plug-in that counts "players not out" sees A = 0: Escape "all up players exited" is vacuously true (wave ends), the Lockdown AI sync needs min(0, sectors) = 0 (core opens), Hold divides by 0, Warden has no target | One sim query `PlayersUp` (down counts for requirements; never charges Hold or exits); a contract test per objective plug-in and boss verb with a solo down | `interactions.md` | no | 88, 74, 85 |
| G03 | **Stand-up protection.** Build: 2 s of full invulnerability (`DamagePlayer` returns 0, so gas and hazard ticks too). §11.10: stand-up i-frames are hit-only, zone ticks land. Also, a step warning can start during the 2 s down, so the "nearest open cell" may be inside a band that seals within 55 f | Keep the built full invulnerability (Issue 12 wording); stand up on the nearest cell that is neither sealed **nor warned** | `interactions.md`, `m3-wave-types.md` | no | 85 |
| G04 | **No mini-boss or boss reward is defined.** wave-types says a Warden withdraw gives "no mini-boss reward", §11.9 says "boss rewards" aren't shrunk, and `economy-m2.md` counts ~10% income from branches + bosses, but no doc says what a boss clear pays | systems + balance define it (e.g. a fixed grant per player, like Extra money) or remove the references | `branch-rewards.md`, `warden-unit.md` | no | 59, 83 |
| G05 | **Warden hard limit vs the breather** (Q-094 (a)): does the wave clock run during the 120 f breathers? What if the limit lands on the threshold tick? | The clock runs (it's a wave timer). Same tick: objective → wipe → limit, and a threshold clamp is not an objective | `warden-unit.md` | no | 83 |
| G06 | **Overheat isn't registered.** `status/overheated` (+25% damage taken) is missing from §11. Does it join the vulnerability pool (cap +60%) with mark + Brittle, or multiply on top? | Join the pool (strongest-only rules unchanged), so a 4P burst can't triple-stack; add the §11 row | `interactions.md`, `warden-unit.md` | no | 94, C6 |
| G07 | **Door push-out holes.** Undefined cases: a solo body exactly on the line (the tie rule uses a teammate); the push target is taken (terminal, another body, the live floor); a down (second-wind) body; immobile enemies (deployed Sentry) and deployables (mines, Frost Treads patches, Cryoflare mines) on a rising segment | Solo tie → the side with the lit terminal, else north/west; push to the nearest free spot; down bodies push like any body; Sentries push (a door isn't a resist check); deployables on the segment despawn with no burst, friendly `zone` patches stay | `lockdown-ai.md` | no | 86, C1 |
| G08 | **Sync timing holes.** Are terminals dark during an open window, or can players pre-arm the next sync? Is the window length (5/6 s, by A) fixed when it opens? What happens to a running sync at a phase threshold? | Dark during the window; the length is fixed at open; a threshold closes the shell and resets every terminal | `lockdown-ai.md` | no | 69, 81 |
| G09 | **Vote and ready on the same tick.** Order of the `vote` and the last `ready` inside one tick; does the tie roll draw from the choice stream only on a tie? | Commands apply in slot order, then the vote resolves; draw only on a tie (fixed, hashed) | `branch-rewards.md` | no | 84 |
| G10 | **Escape pad and limit display.** A player standing on the pad before it opens: are they exited on the opening tick? ui-ux §11.3 leaves Escape out of the reward chip, but wave-types gives Escape a soft limit at 48 s (currency shrink). The "PAD SEALS IN 0:15" example doesn't match 60 − 48 = 12 s | Exited on the open tick; Escape shows the reward chip like every other type; the chip reads from data | `ui-ux.md`, `m3-wave-types.md` | no | 91, 35 |
| G11 | **Hunt at 3–4P on Choice 2:** containment names 2 bodies (elite Brute + elite Guard), but Q-097 (a) adds a third target at 3P+ | The third target is drawn from the wave's `targetPool` | `containment.md` | no | 14 |

**User decisions this plan depends on** (already in `open-questions.md`, no new entries): Q-091 (XP shrink: cases 10, 13), Q-094 (boss limits: 59, 83), Q-095 (anti-stall, Overheat: 68, 59), Q-097 (3–4P counts: 14, 24), Q-098 (Hold zones: 19, 21), Q-100 (vote: 37, 41).

## Functional cases
### A. Biome run (Issue 2, Done)
| ID | Preconditions | Steps | Expected | Verify | Result |
|---|---|---|---|---|---|
| TP-M3-01 | `run/biome-1`, 1–4 slots | play every slot | 7 fights in order, a break after each but the last, then won | ✓ `Biome1_PlaysEverySlotInOrder…`; M | |
| TP-M3-02 | invalid biome fixtures | `validate` | unknown wave, missing boss slot, waves + biomes → listed; **add:** choice slot with no `default`, two branches with one reward, unknown reward ID, more vents than layout sockets (C3c) | ✓ `InvalidBiomes_AreListed`, `ARunWithBothWaves…`; V (add rows) | |
| TP-M3-03 | biome run; `run/test-3` | replay; play flat run | bit-for-bit; flat runs still work | ✓ `BiomeRun_ReplaysBitForBit`, `FlatRuns_StillWork…` | |
| TP-M3-04 | HUD and break strip | each slot | "W3 · CONTAINMENT" (+ reward glyph if chosen); break "next: MINI-BOSS · Warden Unit" | M | |

### B. Objective line + Purge (Issue 3, Done)
| ID | Preconditions | Steps | Expected | Verify | Result |
|---|---|---|---|---|---|
| TP-M3-05 | Purge 1–4P | kill to the quota | ends at exactly the quota (×playerMult by N); "PURGE · n / q" + bar | ✓ `PurgeWave_EndsAtTheQuota…`, `Purge_QuotaScales…`, `Purge_OneQuotaValue…` | |
| TP-M3-06 | Purge | kill by DoT, reaction, acid zone, summon; one recycled | the first four count; despawns and recycles don't (§11.1) | U | |
| TP-M3-07 | Purge, fast team | keep alive < `minAlive` | starvation guard buys now (≤ 10/s); stops once alive ≥ remaining + 5 | U | |
| TP-M3-08 | each type + an add-on fixture type | start each | the §11.2 line per type; unknown type → generic renderer, no crash; first-time `howTo` once per profile | ✓ `Survive_ReportsProgress`; S, M | |

### C. Soft and hard limits (Issue 4, Done)
| ID | Preconditions | Steps | Expected | Verify | Result |
|---|---|---|---|---|---|
| TP-M3-09 | Purge fixture (2 s / 6 s) | idle | −10% per 10 s step, floor 50%; currency per kill × factor | ✓ `PastTheSoftLimit…`, `RewardScale_Floors…`, `CurrencyPerKill_Follows…` | |
| TP-M3-10 | same | idle past soft | spawn plateau +10% per step, cap +30%; XP per kill × factor **if Q-091 (b)**, else whole; Escape: no spawn ramp | U (not covered today) | |
| TP-M3-11 | | reach the hard limit | wave fails, cleanup, break opens, flag resets next wave; a wipe still loses | ✓ `HardLimit_FailsTheWave…`, `AWipe_StillEndsTheRun` | |
| TP-M3-12 | floor currency dropped before soft; Lockbox | pass soft, end | floor pickups paid in full; Lockbox and branch rewards not shrunk | U | |
| TP-M3-13 | HUD | soft − 10 s → past → hard − 20 s → fail | chips per §11.3; the % equals the sim factor (wording per Q-091); "FAILS IN" + "lose ▣"; fail banner; strip "W4 failed · no branch reward" | M, S | |

### D. Hunt (Issue 5)
| ID | Preconditions | Steps | Expected | Verify | Result |
|---|---|---|---|---|---|
| TP-M3-14 | Hunt 1–4P | spawn | elite + 1 trait; inside F; ≥ 10 u from players (C9); farthest socket from the centroid; 60 f marker; chevron + HUD pips; count and HP by N (Q-097, G11) | U, M | |
| TP-M3-15 | 2 targets | kill both | stagger: next at 12 s or on the previous death; the wave ends at the end of the last kill's tick; that tick's `on-kill` stands | U | |
| TP-M3-16 | | reach the hard limit | "TARGET ESCAPED": despawn, no `on-death`, credit or drops; reward lost even at 1 / 2 dead | U | |
| TP-M3-17 | Shield projector escort | let it bubble the target | the bubble works; Overload strips it | M (C3) | |

### E. Hold (Issue 6)
| ID | Preconditions | Steps | Expected | Verify | Result |
|---|---|---|---|---|---|
| TP-M3-18 | single Hold zone, A = 1–4, k inside | stand | rate = the wave-types table exactly (100 / 75 / 67 / 63% …); empty → holds; full → ends | U (table) | |
| TP-M3-19 | 2 Hold zones (checkpoint `hold`) | solo alternates; 2P split | one meter per zone, each needs half, both must fill (Q-098 (x)); mini bars A/B with occupants | U, M | |
| TP-M3-20 | in the zone: out body, summon, deployable, enemy, dashing player | — | only up players count (dash/i-frames count) | U | |
| TP-M3-21 | layout | lint | zones ≤ 0.6 F apart, not on hazard cells, radius by N | V | |
| TP-M3-22 | | hard limit | charge lost, wave failed | U | |

### F. Lockdown (Issue 7)
| ID | Preconditions | Steps | Expected | Verify | Result |
|---|---|---|---|---|---|
| TP-M3-23 | vents by N | start | W3 3 (4 at 3P+), W5 4 (5 at 3P+) (C3c); total HP × playerMult split; ≤ sockets | U, V | |
| TP-M3-24 | | shoot each shut | a shut vent spawns nothing more (incl. a pending 30 f marker); output × `(0.4 + 0.6 × open/total)`; ends when all shut | U | |
| TP-M3-25 | objective-target rules | hit with Ricochet, Cryo-Lattice, chance procs, lifesteal, Tesla arcs, element hits, mines | damage only (crit counts); no `on-hit`, status, lifesteal, XP, currency or `on-kill`; mines don't trigger, bursts damage | U (C4) | |
| TP-M3-26 | autos | enemy in range vs none | a vent only when no enemy is in that weapon's range; shut never targeted; Targeting Eye hand hit → focus 120 f | U | |
| TP-M3-27 | | stand within 4 u of a vent | it passes its share to the other open vents | U | |
| TP-M3-28 | checkpoint V4 | from every main-floor cell | line of sight only via the pocket mouth at 12.5–15 u; autos need a 1.5–4 u walk | V (property test) | |

### G. Escape (Issue 8)
| ID | Preconditions | Steps | Expected | Verify | Result |
|---|---|---|---|---|---|
| TP-M3-29 | | wait | steps on schedule (data), each striped 90 f before; band ≤ 5.5 u | U | |
| TP-M3-30 | sealed cell | stand in gas | % max HP/s, 4 ticks/s, skips dodge + DR, never `on-hurt`, i-frames don't stop it; pursuers take the same %; gas kills credit nobody, drop nothing (C6), `on-death` still fires | U | |
| TP-M3-31 | pad | step on after it opens | exited: locked, no dash, invulnerable, untargetable; weapons, auras, summons, credit and pickups still work | U | |
| TP-M3-32 | 2–4P | exit one by one | ends when every up player has exited; an up player going out re-checks at the end of the tick; out players come along | U | |
| TP-M3-33 | | watch spawns | pursuers only from vents at or behind the next front | U | |
| TP-M3-34 | pad radius | 1–4P | radius by N (C9) | V | |
| TP-M3-35 | HUD | | "SEAL 2 / 4 · next 0:08" → "PAD OPEN · ON PAD …"; one pad slot per non-out player; edge pointer to the pad; chip per G10 | M | |

### H. Choice points + branch rewards (Issue 9)
| ID | Preconditions | Steps | Expected | Verify | Result |
|---|---|---|---|---|---|
| TP-M3-36 | 1P and 2P+ | open each choice break | 2–3 valid cards; Exchange hidden at 1P and with < 2 non-departed players; never < 2 cards (`fallback`) | U | |
| TP-M3-37 | 1–4P | every vote combo incl. `null`, changed votes, ties, none | majority of cast; tie → random (choice stream); none → `default`; no grace (Q-100/C5); replay verifies | U (table), H | |
| TP-M3-38 | | vote: unknown branch, after resolution, departed player, mid-wave | rejected with a reason, hash unchanged | U (extend the M2 A1 table) | |
| TP-M3-39 | each reward | clear its wave | paid once at its step (2b / 6 / this break); Extra money flat per player at every N; Extra XP 0.6 × xpToNext at the payout level; Bonus item 3 cards, ≥ 1 rarity ≥ 2, owned uniques out, no reroll, carries over | U (reward contract test) | |
| TP-M3-40 | | fail the wave (hard limit) | step 2b skipped; "no wave reward"; Special shop opens normal (Q-092 (a)) | U | |
| TP-M3-41 | VOTE section | vote, move vote, ready without a vote (2 presses), Y details | §12 per Q-100: pips, tie sweep label = sim reason, winner in the wave intro | M | |
| TP-M3-42 | item pool fixture with < 3 / 0 valid items | win Bonus item | shows what's left / pays the Extra money amount | U | |

### I. Special shop (Issue 10)
| ID | Preconditions | Steps | Expected | Verify | Result |
|---|---|---|---|---|---|
| TP-M3-43 | Special shop won | open the break | 5 cards; tier odds of w + 3; 1 recipe card for a held T2+ weapon (else normal); rarity 3 ×2; fee −40% | U | |
| TP-M3-44 | | next break | normal again; a locked special card keeps card + price; the discount doesn't carry | U | |
| TP-M3-45 | revive charge card (if Issue 10 includes it) | buy solo | +1 charge; a second second wind works | U | |

### J. Wave-end order (Issue 11, Done)
| ID | Preconditions | Steps | Expected | Verify | Result |
|---|---|---|---|---|---|
| TP-M3-46 | floor currency, P1 out, zones, heat | `wave win` | steps 2–4 in order; every zone despawns; heat 0; dash reset | ✓ `WaveEnd_RunsEveryStep…` | |
| TP-M3-47 | Extra money + Lockbox; Extra XP + 2 level-ups + Bonus item | clear | 2b before Lockbox (it sees the grant, cap 15); level picks then the item pick | U (after Issue 9) | |
| TP-M3-48 | hard-limit fail | | `on-wave-end` still fires (Lockbox pays), heal, returns | U (extend) | |

### K. Solo second wind (Issue 12, Done)
| ID | Preconditions | Steps | Expected | Verify | Result |
|---|---|---|---|---|---|
| TP-M3-49 | solo | 0 HP, then 0 HP again | charge spent; back at 50% after 2 s, invulnerable 2 s; second time = lost | ✓ `Solo_FirstDeath…`, `Solo_SecondDeath…` | |
| TP-M3-50 | 2P | 0 HP | 2 charges, no second wind | ✓ `TwoPlayers_HaveTwoCharges…` | |
| TP-M3-51 | down at wave end | | back at wave end; charge **kept** (spent only on stand-up, BUG-0006 fix) | ✓ `WaveEnd_DuringASecondWind…` | |
| TP-M3-52 | during the down | auras, summons, deployables, heat, focus, Reactive Plating | §11.10 table (auras stop, summons act, heat 0 without a pulse, focus cleared, buffs run) | U | |
| TP-M3-53 | HUD | | pip ready/spent, ring, "SECOND WIND", "LAST LIFE", "SUBJECT LOST" → results | M | |

### L. Boss framework + Warden Unit (Issue 13)
| ID | Preconditions | Steps | Expected | Verify | Result |
|---|---|---|---|---|---|
| TP-M3-54 | boss data | `validate` | every wind-up ≥ 24 f at every difficulty; 23 f is rejected | V | |
| TP-M3-55 | thresholds | burst across 65% / 30% | HP clamps, overflow lost, one phase per burst; breather 120 f `state/immune` (0 damage, no `on-hit`, autos skip), no new adds, alive adds act | U | |
| TP-M3-56 | each attack | trigger | wind-ups and shapes per spec; one attack in flight; gap ≥ 45 f (P3 30); never 3× in a row; no line of sight → charge | U, M | |
| TP-M3-57 | A = 1–4 | | never the same player for two charges in a row at A ≥ 2; chain targets min(A, 3); out players never targeted; a locked lane finishes | U | |
| TP-M3-58 | charge | into a pillar / wall / nothing | pillar breaks, 40 f; wall 60 f; none 30 f; flow field rebuilt; chill/Frosted don't slow the charge | U | |
| TP-M3-59 | | kill; separately idle to the limit | kill → "WARDEN UNIT DOWN", adds despawn; limit (Q-094 (a)) → withdraws, wave failed, reward per G04; Overheat +25% for 60 f (Q-095, G06) | U, H | |
| TP-M3-60 | HUD | | boss block, phase ticks, ⛨ SHIELDED in breathers, no edge pointers | M | |

### M. Lockdown AI part 1 (Issue 14)
| ID | Preconditions | Steps | Expected | Verify | Result |
|---|---|---|---|---|---|
| TP-M3-61 | closed door | walk, dash, knockback, place a mine; shoot, beam, aura, chain, pickups | bodies stop; nothing else does; autos target through | U | |
| TP-M3-62 | each of 8 segments | toggle | flow field rebuilt inside the ≥ 60 f warning; ms logged | H (bench) | |
| TP-M3-63 | terminal | hit with hits, areas, zone ticks; DoT can't apply (C9) | lit → armed at `overrideDamage`; no status, proc or reward; low priority, only while lit | U | |
| TP-M3-64 | core | hit closed / open | closed: no hit event, statuses tick for 0, autos skip; open: normal, high priority, last 60 f warns | U | |
| TP-M3-65 | phase 1 | play | clockwise from the farthest terminal; arm → open 5 s → relight 3 s | U, M | |

### N. Lockdown AI part 2 (Issue 15)
| ID | Preconditions | Steps | Expected | Verify | Result |
|---|---|---|---|---|---|
| TP-M3-66 | A = 1–4, phases 2 and 3 | sync | min(A, sectors) armed in different sectors within 3 / 4 s; A = 1: any one | U (table) | |
| TP-M3-67 | | fail syncs | disarm, relight 2 s, +1 s per fail (cap +4); after 3 in a row, one fewer needed (Q-095 (i)) | U | |
| TP-M3-68 | | P2 goes out mid-cycle | need recomputed at once; opens that tick if already met; chip "sync needs 1" | U, M | |
| TP-M3-69 | phases 2–3 | play | P2 line drops 6 s then reseals (90 f); P3 a drop every ~10 s (A = 1 ~6 s), ≤ 2 down; terminals per G08 | U | |
| TP-M3-70 | attacks | | live floor = most-occupied sector, ≥ 2 lanes, terminal on a lane; never shares frames with the Purge ring; no sweep during a ring; live-floor kills drop nothing | U | |
| TP-M3-71 | adds | | only vents in occupied sectors; wait if none; unreachable 3 s → recycle | U, H | |
| TP-M3-72 | bots 1P and 4P | 50 seeds | finish, no stalls | H | |

### O. Results screen (Issue 16)
| ID | Preconditions | Steps | Expected | Verify | Result |
|---|---|---|---|---|---|
| TP-M3-73 | win and loss, 1–4P | finish | outcome, time (excl. pause), run track ✔ ✗ ☠ ·, "waves n / 7 · k failed", builds, research placeholder; 1.0 s input guard | U (`RunResult` = sim), S, M | |
| TP-M3-74 | | Same team again | 1P at once; 2–4P all ✔ + 2 s cancel → select, same players, not ready (Q-100 UQ-4) | S, M | |

### P. Biome 1 content + bots (Issue 17)
| ID | Preconditions | Steps | Expected | Verify | Result |
|---|---|---|---|---|---|
| TP-M3-75 | 50 seeds × 1P and 4P × every forced branch | `run` | 0 crashes, 0 stalls; median biome 11.7 ± 1 min; slot medians within ±15% | H | |
| TP-M3-76 | `--bot-vote` policies | `economy` | branch-rewards §4 checks; wave-types §3 (< 10% past soft, < 2% hard, farming ≤ 3%); 4P with one player out > 50% ≤ 1.3× length | H (balance report) | |
| TP-M3-77 | content | `validate` | every slot uses approved content; layouts and every boss telegraph decal inside F (ui-ux §13.2); 1–4P arrays have 4 entries | V | |

## Edge cases
| ID | Case | Expected | Verify |
|---|---|---|---|
| TP-M3-81 | **Wave end during a sync window.** (a) solo, no charge, killed mid-sync; (b) `wave win` mid-sync; (c) 2P, P2 out with 1 terminal armed; (d) 1-tick-left window when the core dies to the last hit | (a) lost → results, no core open or events after; (b) clean end, terminals and doors gone, won → results; (c) need 1 → opens that tick; (d) kill stands, no sync state carries | U |
| TP-M3-82 | **Exited player when the wave ends.** 2P: P1 exited (Overclocked vent mid-warning, Frost Treads patch, drone), P2 exits; also P2 still on the floor at the hard limit | ends at P2's exit tick; P1 unlocked and targetable next wave; vent cancelled with no pulse; patch despawns; pull-in incl. sealed-cell currency; hard limit case = failed, P1 gets no exception | U |
| TP-M3-83 | **Hard limit during a boss breather** (Warden, Q-094 (a)): the limit tick inside the 120 f breather; on the threshold tick; on the kill tick | breather → fail + withdraw (the clock runs, G05); threshold tick → fail; kill tick → kill wins. Lockdown AI: no limit, the runner's stall guard reports instead | U |
| TP-M3-84 | **Vote tie:** 2P 1–1, 3P 1–1–1, 4P 2–2, 4P 1–1–1 + one null; a vote moved on the last ready's tick (G09) | random among the tied, same per seed, replay verifies; label "TIE · random" matches the sim; a vote in the same tick counts | U, M |
| TP-M3-85 | **Second wind during Escape gas:** down in a sealed cell; a step warns or seals during the 2 s; then stand up | no gas damage while down; Escape doesn't end (G02); stand up on the nearest unsealed, unwarned cell (G03); no charge → gas death = lost | U |
| TP-M3-86 | **Door rising on a player:** centre on each side; exactly on the line (2P and solo); mid-dash; push target taken (terminal, body, live floor); a down body; an enemy and a deployed Sentry; a mine and a Frost Treads patch on the segment | pushed to the nearest side + light hit even with i-frames; never inside a door; solo tie and the rest per G07 | U, M (feel) |
| TP-M3-87 | **Vent shut on the same tick as a wipe** (last vent shut by a bullet already in flight as 4P all go out; solo no charge; solo with charge) | objective first: success, everyone back at 50% + 25%; solo with charge: **no charge spent** (G01, fails today). Same check for the last Hunt target, Purge quota, Hold full, last Escape exit | U |
| TP-M3-88 | **Solo down vs requirements:** down in Hold, Escape, a Lockdown AI sync, a Warden wind-up | no charge and no NaN; Escape waits; sync need stays 1 and the core stays shut; Warden attacks hold or finish locked lanes (G02) | U |
| TP-M3-89 | Last Hunt target dies on the hard-limit tick (hit; DoT tick) | success, reward paid | U |
| TP-M3-90 | Escape 2P: P1 exited, P2 goes out in gas | wave succeeds at that tick's end (not a wipe); P2 returns at wave end | U |
| TP-M3-91 | Standing on the pad area before it opens | exited on the opening tick (G10) | U |
| TP-M3-92 | Purge: 3 kills in the quota tick; a Bloater burst after it | HUD clamps "q / q"; queued bursts cleared, no extra events | U |
| TP-M3-93 | Lockdown: last vent shut while its spawn marker shows; vent shut by a mine burst | marker cancelled; burst damage counts | U |
| TP-M3-94 | Boss overkill: one hit across two thresholds; DoT in a breather; 4P mark + Brittle + Overheat burst at 31% | one phase only; DoT 0 in the breather; the multiplier ≤ the pool cap (G06) | U |
| TP-M3-95 | Warden: charge into the last pillar with a player behind it; charge locked on a player who goes out | pillar breaks, flow field updates; the locked lane finishes | U |
| TP-M3-96 | **Pause or unplug** during a gas warning, sync window, core window, breather, second-wind ring, hard-limit chip | every timer frozen; resume per §6.11 (+3 s) | S, M |
| TP-M3-97 | Special shop + Recipe Scanner; Special shop on a failed wave | fee floor 25% of base; failed → normal shop, Scanner still −40% | U |
| TP-M3-98 | Extra XP that crosses 2 levels | both picks queued in level order, then the Bonus item pick if any | U |
| TP-M3-99 | Hold 2P: P2's out body in zone A, P1 outside; P1 enters | rate 0, then 100% (A = 1) | U |
| TP-M3-100 | Results after a solo second wind then a loss in the boss; a failed W4 | ☠ on the boss, ✗ on W4, "waves 5 / 7 · 1 failed" | U |

## Co-op and input matrix (pairwise selection)
R1–R16 = L16 orthogonal array over 5 factors × 4 levels; every pair appears at least once. **Devices:** D0 mixed brands (1P: Xbox) · D1 KBM + pads (1P: KBM) · D2 Steam Deck (+ pads) · D3 Switch Pro / generic pads (1P: PS5). **Events:** none · unplug → replug · two pads swapped (1P: replug in another port or reassign from pause) · hotplug an extra pad. **State:** alive · out (1P: second-wind down) · low HP / just returned · last one up (1P: charge spent). In a break, "out" means returned at wave end. **Timing:** objective wave mid-fight · past the soft limit (fail chip) · choice break (vote) · boss (breather or sync window). Slots without a human are bots. R17–R20 are risk extras.

| ID | Players | Devices | Device event | Player state | Timing | Expected |
|---|---|---|---|---|---|---|
| R1 | 1 | Xbox | none | alive | Hunt | target marker + edge pointer; ends on the kill |
| R2 | 1 | KBM | keyboard unplug → replug | just back from second wind | Warden breather | pause; breather and invulnerability frozen; mouse aims only while fire is held |
| R3 | 1 | Deck | reassign from pause | charge spent | Purge past soft | fail chip frozen in pause; Deck 800p chip legible; "LAST LIFE" shown |
| R4 | 1 | PS5 | hotplug a 2nd pad | second wind spent last wave | Choice 2 vote | new pad drives nothing (count locked); 2 cards (no Exchange); ready unvoted = 2 presses → default |
| R5 | 2 | Xbox + PS5 | unplug P2 → replug | P2 out | Hold past soft | pause; A = 1 rates; chip "▲ P2 out"; same reward % for both |
| R6 | 2 | KBM + Switch Pro | none | P1 last voter | Choice 1 vote | P2 readies unvoted; P1's vote decides; no grace (Q-100) |
| R7 | 2 | Deck + Xbox | hotplug a 3rd pad | P2 low HP | Escape | no new slot; low-HP player exits; pad slots show 2 |
| R8 | 2 | generic + Switch Pro | pads swapped | alive | Lockdown AI sync | pause + prompt, never swapped silently; sync window frozen |
| R9 | 3 | Xbox, PS5, Switch Pro | pads swapped | P3 returned | Choice 2 vote | votes stay with players, not pads; no vote cast by the wrong pad |
| R10 | 3 | KBM + 2 pads | hotplug | alive | Lockdown past soft | KBM aims vents by mouse; 4 vents (3P+); hotplug ignored |
| R11 | 3 | Deck + 2 pads | none | P3 out | Lockdown AI P3 | needs 2 (A = 2); live floor on the most-occupied sector; P3 never targeted |
| R12 | 3 | generic ×3 | unplug P1 → replug | P1 last up | Escape | gas and warnings frozen while paused; P1 exits → wave ends; out players come along |
| R13 | 4 | mixed brands | hotplug a 5th pad | P4 last up | Warden P3 chain | chain = 1 player ×3; 5th pad ignored |
| R14 | 4 | KBM + 3 pads | pads swapped | P2 out | Lockdown (5 vents) | prompt on swap; A = 3 changes nothing for vents |
| R15 | 4 | Deck + 3 pads | unplug P3 → replug | alive | Choice 1 vote 2–2 | pause during the vote; tie → random, replay matches |
| R16 | 4 | generic ×4 | none | P1 low HP | Hunt past soft | 2 targets (W3 4P, Q-097); fail chip; "TARGET ESCAPED" at the limit |
| R17 | 1 | Xbox | unplug during the second-wind down | down | any wave | ring frozen; held RT ignored until released after stand-up |
| R18 | 2 | 2 pads | unplug P1 while exited on the pad | exited | Escape last step | pause; exited state kept; wave ends correctly after resume |
| R19 | 4 | 4 pads | unplug P2 on results | — | results | column greyed, slot drops after 10 s, others go on |
| R20 | 4 | bots | none | alive | every forced branch | biome finishes; replay verifies |

## Interaction charters
| Charter | Time box | Focus combos | Pass bar |
|---|---|---|---|
| **C1 Doors × deployables and zones** | 60 min | Lockdown AI P2/P3: Mine Layer + Cryoflare mines on segment cells as they rise; Frost Treads patch and acid zone straddling a door; Rot Grinder clouds; Gunship Drone (summons ignore doors, C8); Spring Tendons push into a door; Shard Spine seek hits and jolt chains across doors; Taunt Gland pulling enemies that can't path | no body inside a door; deployables per G07; zones tick on both sides; enemies with no path recycle within 3 s (no Taunt loop); no damage to the closed core |
| **C2 Hold × Taunt Gland × Frost Treads** | 45 min | W4 at 4P: Bulwark + Taunt Gland + 3 allies stacked in one Hold zone; Frost Treads patches on the zone; + Myo 3 / Reactive Plating; then split A/B | DR ≤ 0.65, strongest only; ≤ 2 patches per player; rate exactly per table; report damage taken and time vs the solo-split median (turtle check); every zone despawns at wave end |
| **C3 Hunt × Shard Spine × Brittle** | 45 min | Cryo Failure + Shard Spine + Cryo 3 vs elite targets (freeze ×0.5), 2 targets at once, Shield projector bubble, Frosted; a shard kill on target 2 from target 1's death; Brittle from 2 players; target escapes while frozen | shards use the triggering hit, shard kills spawn nothing; Brittle strongest only, pool ≤ +60%; credit and reward to the shard owner; an escape fires no `on-death` (no shards) |
| **C4 Vent proc farm** | 30 min | Ricochet, Cryo-Lattice, Hydra Gland, Tesla, lifesteal, Overclocked (Rot Grinder grinding a vent), Targeting Eye on vents and terminals | no `on-hit`, lifesteal or heat from continuous cycles; strict auto fallback; focus 120 f |
| **C5 Escape exit-camping** | 30 min | Overclocked + Discharge Coil vent pulse on the pad; Taunt Gland on the pad; an exited player farming pursuers while one dawdles; Bulwark in gas | pad pulses work; Taunt pulls nothing; gas skips DR; gas kills drop nothing; dawdler still gassed |
| **C6 Phase gate** | 45 min | 4P mark + Brittle + Overheat + Railgun / Coilgun burst at each Warden threshold; Lockdown AI core window with DoT and chill applied inside it, then shell closes | one phase per burst; pool per G06; statuses tick 0 while closed |
| **C7 Second wind everywhere** | 30 min | down during: Escape gas, a sync, Hold, a Warden lane lock, an Overclocked vent, Taunt Gland aura | §11.10 table; G02 / G03 hold |
| **C8 Choice-break chaos** | 45 min | 4P votes that move, ties, unvoted readies; Special shop + Recipe Scanner; locked special card; pending Bonus item pick; Extra XP level queue; Extra money + Lockbox; failed wave losing the reward; unplugs (R8, R9, R15) | every rejection has a reason and leaves the hash unchanged; replay verifies; nothing paid twice |

## Automation candidates
| # | Kind | What | Cases |
|---|---|---|---|
| A1 | Unit | Contract test per objective plug-in incl. a **solo down** and an **A change** (G02): Hunt, Hold, Lockdown, Escape, boss | 14–35, 88 |
| A2 | Unit | Same-tick table: {objective met, wipe, hard limit, solo 0 HP with/without charge} × every type → result + charge (G01) | 87, 89, 90 |
| A3 | Unit | Hold rate table 1–4 × k; multi-zone meters; A = 0 safe | 18, 19, 99 |
| A4 | Unit | Objective-target gates: every proc and stat source against a vent and a terminal | 25, 63 |
| A5 | Unit | Vote resolution table 1–4P (casts, nulls, ties, none, same-tick ready) + reject table | 37, 38, 84 |
| A6 | Unit | Reward plug-in contract: paid once, at its step, skipped on fail; Special shop one break; fee floor | 39–44, 97 |
| A7 | Unit | Soft limit: spawn ramp + cap, XP per Q-091, floor pickups whole, Escape no ramp | 10, 12 |
| A8 | Unit | Boss framework: threshold clamp, breather immune, scheduler gaps, targeting rules, Overheat pool | 55–59, 94 |
| A9 | Unit | Door rules: blocks bodies only; push-out every G07 case; sync table with widening and anti-stall | 61, 66–69, 81, 86 |
| A10 | Headless | `run --run run/biome-1 --seeds 50 --players 1,4 --force-branch <each>`: 0 crashes, 0 stalls, time per slot; replay of each | 72, 75, R20 |
| A11 | Headless | Flow-field rebuild bench per door change vs the 60 f warning | 62 |
| A12 | Headless | `economy --bot-vote` policies → §4 and §3 thresholds as pass/fail | 76 |
| A13 | Data lint | wind-up ≥ 24 f; slot `default` exists; no duplicate rewards; reward and condition IDs exist; vents ≤ sockets; Hold zones off hazards, ≤ 0.6 F apart; every layout entity and boss decal inside F; 1–4P arrays length 4 | 02, 21, 23, 54, 77 |
| A14 | Data lint | V4 line-of-sight property test from every main-floor cell | 28 |
| A15 | Self-test | Exported self-test reaches a choice break (vote), a boss block and the results screen | 08, 60, 73 |

## Debug tooling needed
Existing console: `spawn`, `give …`, `drop weapon`, `god`, `seed`, `zone acid`, `wave win|lose`, `level`. Spec'd: `vote <p> <branch>`, `branch force <branch>` (branch-rewards §3).
| Tool | Purpose | Cases |
|---|---|---|
| `run slot <n>` (jump to a biome slot, keeping the build) | test W4, the Warden, the boss without playing up to them | most |
| `branch force <slot> <branch>` + runner `--force-branch`, `--bot-vote` | reach every branch; bot policies | 36–44, A10, A12 |
| `wave time <s>` (set the wave clock) and `wave fail` (hard-limit path; `wave lose` stays the wipe) | limits without waiting 100 s | 10–13, 16, 22, 83 |
| `boss phase <n>`, `boss hp <pct>`, `boss attack <id>` (force next), `boss breather` | thresholds, breathers, each telegraph | 55–59, 83, 94 |
| `door <segment> up\|down`, `terminal <id> lit\|arm`, `sync` (print need, armed, window) | push-out and sync cases | 61–69, 81, 86 |
| `escape step <n>`, `hold charge <zone> <pct>`, `vent shut <n>\|all-but-one`, `hunt spawn` | jump objective state | 24, 29–35, 87–93 |
| `player <p> out\|in\|hp <v>` (M2 ask), `charges <n>`, `secondwind` (force a down) | A changes, same-tick cases, second wind | 81, 85, 87, 88 |
| F3 rows: objective state, A vs N, Hold rate, limit clock + reward factor, sync need/window/fails, door states, flow-field rebuild ms | see what the sim decided | all |
| Runner: stall detector (no objective progress for 30 s → report, with seed) | Issue 17 "no stalls" | 72, 75 |

## Coverage status (2026-11-07, after Issue 17; 564 sim tests)
| Set | Automated | Partial | Manual only | Uncovered |
|---|---|---|---|---|
| Functional 01–77 | 17 | 34 | 7 (04, 13, 17, 35, 41, 53, 60) | 19 |
| Edge 81–100 | 1 (91) | 8 | 1 (96) | 10 |
| Automation A1–A15 | 0 | 12 | — | 3 (A11, A12, A14) |
- **Uncovered, built (highest risk first):** 88/85 solo down vs objectives (G02), 68 + 81 A change and wave end mid-sync, 16/22 Hunt/Hold hard-limit fail, 47/48/98 reward order with Lockbox / level queue / fail, 90/89/93 same-tick ends, 33 pursuer fronts, 27 vent camping, 52 second-wind side effects, 57 Warden targeting, 06 Purge kill sources, 42 Bonus item with < 3 items, 21/28/34 layout lints, 62 door rebuild bench, 82 exited player at wave end, 97 Special shop fee floor.
- **Uncovered, not built:** 58, 95 (pillars), 71 (per-sector vents), 45 (revive card). 12 is moot after Q-091 (no reward shrink).
- **Manual only:** the playtest checklist, matrix R1–R19, charters C1–C8. R20 ≈ the `economy` sweep.

## Regression additions
Added to `docs/qa/regression.md` 2026-11-07 (with the real automation status):
| ID | Area | Check | Automated? |
|---|---|---|---|
| TP-M3-01/03 | Biome | every slot in order; replay bit-for-bit | yes |
| TP-M3-09/11 | Limits | reward curve and floor; hard limit fails, run continues | yes |
| TP-M3-15/18/24/32 | Objectives | each type ends exactly on its goal | yes (A1) |
| TP-M3-25 | Objective targets | no procs, lifesteal or rewards | yes (A4) |
| TP-M3-37 | Vote | resolution table + replay | yes (A5) |
| TP-M3-39/40 | Rewards | paid once; lost on fail | yes (A6) |
| TP-M3-49/51 | Second wind | spend, return, wave-end cancel | yes |
| TP-M3-54 | Bosses | wind-up lint ≥ 24 f | yes |
| TP-M3-55 | Bosses | one phase per burst | yes |
| TP-M3-66/67 | Lockdown AI | sync need, widening, anti-stall | yes |
| TP-M3-75 | Bots | 50 seeds × 1P/4P × every branch, 0 stalls | yes (A10) |
| TP-M3-87 | Same tick | objective beats wipe; no charge spent | yes (A2) |
| R8, R15, R17 | Input | unplug in a sync, a vote, a second wind | manual |

## M3 playtest checklist (Issue 18, by hand in the exported build)
Start: `pwsh game/tools/export.ps1`, then `game\build\windows\Evolve.exe -- --run run/biome-1 --overlay`. Read `docs/qa/known-issues.md` first. Two runs see all six types (Q-096 (i)): **Run A** vote Hunt at Choice 1, Escape at Choice 2; **Run B** vote Lockdown at Choice 1, Lockdown (hardened) / Special shop at Choice 2. Use `branch force` only if a run dies early.
- [ ] **Run A, no console:** was every objective clear from the top line within ~5 s of the wave starting? Note your biome time from the results screen (target ~11.7 min).
- [ ] **Run B, no console:** same; did Lockdown at W3 teach you anything for the boss?
- [ ] **Purge / Hunt:** could you find the target without hunting for it (marker, edge pointer)?
- [ ] **Hold (W4, two zones solo):** did moving between A and B feel like a choice or a chore?
- [ ] **Lockdown far vent (V4):** with autos only, then with an aimed weapon. Too easy, fair, or impossible?
- [ ] **Escape:** was each 90 f gas warning enough? Did the pad read as "go here"?
- [ ] **Limits:** in one untimed wave, idle until it fails. Did the chips warn you in time, and did the fail feel fair (reward lost, run goes on)?
- [ ] **Vote:** ready once without voting (two presses). Was it clear what happened and which branch you got?
- [ ] **Rewards:** which reward did you want at each choice, and why? Did the Bonus item pick or the Special shop feel worth the harder wave?
- [ ] **Warden Unit:** did every attack read before it hit? Did "walk the charge, dash the ring" click? Did the pillars matter?
- [ ] **Lockdown AI (solo):** was "hit a lit terminal" clear? Did a door rising on you feel fair? Live floor and Purge ring readable? Too long?
- [ ] **Second wind:** die once on purpose. Did you understand what happened? Die again: did the run end cleanly into results?
- [ ] **Results:** do time, waves and build match what you played? "Same team again" returns to select.
- [ ] **Controller:** unplug the pad during a vote, during a boss breather and while down; replug. Nothing lost, nothing double-pressed.
- [ ] **After:** keep `%APPDATA%\Godot\app_userdata\Evolve\replays\last.replay.json`, run `evolve-runner replay` on it; notes go to `/playtest-debrief`, then `/balance-pass`.

### Deferred M2 checklist (carried over)
Run every bullet of [`m2-build-craft.md` § M2 playtest checklist](m2-build-craft.md#m2-playtest-checklist-issue-17-by-hand-in-the-exported-build) in the M3 build. `run/test-3` still loads (flat runs are kept), so its console steps work unchanged. Items that M3 changed:
| M2 bullet | What changed in M3 | Do now |
|---|---|---|
| Full run, no console (`run/test-3`) | Covered by Run A above | skip; answer the "< ~45 s break" question for biome-1 breaks |
| `god on` if wave 1 kills you | Solo now has a second wind | `god on` still fine; the first death uses your charge |
| Twin buy with 4 weapons (G02) | Decided: buy auto-combines (Q-082), fixed | check that it auto-combines and the panel says so |
| Recipe Scanner + fuse | Also stacks with the Special shop (floor 25%) | in Run B's Special shop, fuse with the Scanner held |
| Lockbox | Also earns interest on Extra money (cap 15) | take Extra money once if offered |
| Characters: Overclocked vent pulse | Also fires on the Escape pad | try it once on the pad |
| Controller unplug in shop / implant confirm | Plus the vote | covered by the M3 controller bullet |
| After: replay | The file is now a biome run | covered by the M3 "After" bullet |
| +max HP stat cards (G04, known issue) | Still open | note it if it confuses you |
