# Test plan: M2 Build-craft

Status: Proposed · Owner: qa-lead · Last updated: 2026-11-06 · Verdict: Not run

Spec: `docs/plan/issues/m2-build-craft.md` (Issues 1–19 + Done notes), `docs/design/interactions.md` §10 + Review note 2026-11-06 ("§10.5 as built"), `progression.md`, `coop.md`, `core-loop.md` (wave end, break), `content/economy-m2.md`, specs in `docs/design/content/{mutations,strains,items,evolved}/` (all Approved 2026-11-05), `docs/tech/extending.md`.

**Scope:** `run/test-3` (3 Survive waves, 2 breaks) with levels, picks, mutations, implants, strains, shop, items, combine, fusion, 6 Evolved weapons, hints. M2 is solo-first; every system runs 1–4 slots. **Out of scope:** revives (M5), Exchange/trading, special shop, choice points, biomes (M3), weapon/combine/fusion previews (not built, Issue 14).
**Verify codes:** U = xUnit · H = headless runner (`run`, `economy`, `golden`, `replay`) · V = data validation · S = engine self-test · M = manual (exported build, console, F3). **✓ name** = already automated by that test (don't re-run by hand). Numbers come from data, not this plan.
**Exit (Ready):** U/H/V/S green (434 sim tests, golden, `validate`, exported self-test, 50-seed bot runs 1–4P with 0 crashes); no open S1/S2; the playtest checklist (last section) done; charters C1–C7 run with findings filed; G01 and G02 decided.

## Spec gaps found
| ID | Gap | Proposal | Noted in | User? | Cases |
|---|---|---|---|---|---|
| G01 | **Nudge forces ready.** Q-051 (decided) and `core-loop.md`: the 2P+ countdown "nudges but never forces". Build: at 0 it readies everyone (`World.Run.cs` `TickBreak`; test `Nudge_ReadiesTheLastPlayer`). [BUG-0003](../bugs/BUG-0003-nudge-forces-ready.md) | Fix the build to match Q-051; the optional hard cap stays the only forcing rule | `core-loop.md` | **yes** | 06, R6, R9, R15 | **Decided 2026-11-06 (user): fix the build, Q-051 stands. Fixed.**
| G02 | **Buying a twin with a full loadout.** Issue 10: "buying a duplicate when a combine is possible offers it". Build: `buy` fails "no free weapon slot (sell one first)" | Buy auto-combines into the held twin when the loadout is full (combine is free anyway) | `progression.md`, `economy-m2.md` | **yes** | 37 | **Decided 2026-11-06 (user): auto-combine (Q-082). Fixed.**
| G03 | **Effect cooldowns and timed buffs at wave end.** `core-loop.md` "What stops at wave end" lists dash, grace, vent, heat but not `cooldownFrames` (Myo 3, Cryo-Lattice), Reactive Plating stacks or the Targeting Eye focus. The tick keeps running in the break, so they run out on break wall time: a fast ready carries them into the next wave | Clear them at wave end (with the dash reset) | `core-loop.md` | no | 71 | **Fixed 2026-11-06 (cleared at wave end).**
| G04 | **Max-HP gains and current HP.** Riot Vest spec: buying raises current HP by 8. Build: no item, stat card or mutation raises current HP (only regen and wave-end heal). Stat-card "+max HP" is unspecified. [BUG-0004](../bugs/BUG-0004-riot-vest-no-hp-gain.md) | Every gain from a pick or purchase raises current HP by the gain; only the implant replace path clamps (§3.4) | `progression.md` | no | 35, 64 |
| G05 | **Actions after ready.** A ready player can still buy, pick and fuse (no check in `World.Act`); unspecified | Allowed and stays ready (panel shows "ready"); the wave starts on the first tick everyone is ready | `core-loop.md` | no | 07, R7, R16 |
| G06 | **Reroll with every card locked** charges and changes nothing | Reject with "all cards locked", no charge | `economy-m2.md` | no | 69 |
| G07 | **Fusion fee vs refund order.** The fee is paid before the refund, so a player with less than the fee can't fuse even when the refund would cover it | Keep (simple, readable); the fuse entry shows "fee X, refund Y" | `progression.md` | no | 67 |
| G08 | **Effect cooldown per weapon** (Cryo-Lattice "20 f per weapon"): built per weapon ID, so two Railgun copies share one cooldown (§10.5 note) | Per weapon copy (owner + loadout slot, like BUG-0002) | `interactions.md` | no | 90 |
| G09 | Issue 6 paths no slice content reaches: implant max-HP loss, implant fill loss, implant summons (no slice implant has them) | Fixture implant in tests; no spec change | — | no | 64 |

Not built yet (in known-issues, not bugs): hybrid hand hits at half for Neural 3 and Hydra Gland; Napalm Lance fallback first-enemy-only; Cryoflare unarmed-mine detonation at arm time and mark `maxActiveTargets`; Rot Grinder clouds per 60 f instead of per hitting revolution; weapon/combine/fusion previews; Coilgun auto-arc direction while aiming (combat TBD).

## Functional cases
### A. Run loop and commands (Issue 2)
| ID | Preconditions | Steps | Expected | Verify | Result |
|---|---|---|---|---|---|
| TP-M2-01 | `run/test-3`, 1–4 slots | play all waves, ready each break | wave → break → wave → break → wave → won; a wave starts only when every active player is ready | ✓ `Run_GoesWaveBreakWave_AndWaitsForReady`, `LastWaveWon_EndsTheRun`; M | |
| TP-M2-02 | P2 out at wave end; Lockbox held | `wave win` | out players back at 50%, everyone +25% (cap max), dash reset, player shots cleared, then Lockbox, then offers + shop | ✓ `WaveWon_OutPlayersReturn…`, `Lockbox_…` | |
| TP-M2-03 | any phase | each action mid-wave, unknown action, inactive slot, garbage target/index | rejected with a reason; state hash unchanged | ✓ `BadActions_…`, `EveryBreakAction_…` | |
| TP-M2-04 | break | every row of the failure table below | exact reason, hash unchanged, no counter or RNG advanced | U (A1, partial today) | |
| TP-M2-05 | 4P bot run, every action type | record; `evolve-runner replay` the file; also the playtest's `last.replay.json` | all checkpoints match | ✓ `BreakActions_AreRecorded…` (2P); H for 4P + playtest file | |
| TP-M2-06 | 2P+, all but one ready | wait out the countdown | countdown shown; last player **not** forced (Q-051, G01); 1P: no countdown | U after G01 | |
| TP-M2-07 | break | ready → un-ready → buy → ready; buy while ready | toggles with "already ready"/"not ready" reasons; actions while ready per G05 | U | |

**Command × failure reason** (Issue 1 acceptance: every between-wave command has its failures listed). Common to all: "no such player", "unknown action", "only between waves".
| Action | Failure reasons (build text) | Covered |
|---|---|---|
| `action/ready` | already ready · not ready | ✓ partly |
| `action/pick` | no pick waiting · no such card · needs confirm: replaces X | ✓ `PickingAnImplant…` |
| `action/reroll-pick` (stat / mutation) | no pick waiting · can't afford (n) | ✓ stat only; mutation factor A3 |
| `action/buy` | nothing to buy there · no free weapon slot · can't hold (ban reason) · can't afford (n) | ✓ `Buy_FailsWithAReason…`, bans |
| `action/sell` | no weapon there · you need at least one weapon | ✓ `Sell_…` |
| `action/reroll-shop` | can't afford (n) · (G06: all cards locked) | A1 |
| `action/lock` | nothing to lock there | A1 |
| `action/combine` | no weapon there · Evolved never combine · already tier 4 · needs a second X at tier n | ✓ `Combine_Fails…` |
| `action/fuse` | pick two of your weapons · Evolved never fuse again · these two don't fuse · both tier 2+ · can't afford the fee (n) · result family banned | ✓ `Fusion_Fails…`, bans |

### B. XP, currency, levels (Issue 3)
| ID | Preconditions | Steps | Expected | Verify | Result |
|---|---|---|---|---|---|
| TP-M2-08 | 1–4 slots | kill normal + elite | every player gets scaled XP; currency × player factor; elites ×3 | ✓ `Kill_…`, `Elites_…` | |
| TP-M2-09 | 2P, drops between players; 200 drops | collect; leave some on the floor at wave end | nearest player pulls; floor cap 150 merges; wave-end pull-in split evenly incl. a player who was out | ✓ `Pickup_…`, `FloorPickups_…`, `WaveEnd_PullsIn…`; out share A4 | |
| TP-M2-10 | | 3 levels in one wave | stat, mutation, stat queued in order; HUD level/XP/picks/currency | ✓ `Levels_Queue…`; M | |
| TP-M2-11 | `economy --players 1,2,3,4 --seeds 20` | compare per-player income | within ±10% across counts (assumption; Q-052). Known: 4P ≈ +20% (Issue 18) → balance | H | |

### C. Stat picks (Issue 4)
| ID | Preconditions | Steps | Expected | Verify | Result |
|---|---|---|---|---|---|
| TP-M2-12 | odd level | open break | 3 distinct cards, tier odds by level, lean ×2, same per seed + player | ✓ `OddLevel_…`, `Lean_…`, `Offers_…` | |
| TP-M2-13 | currency 0, exact cost, plenty | reroll ×3 | cost follows the curve; separate counters per kind; reset next break; 0 → "can't afford" | ✓ `Reroll_…`, `RerollCost_…` | |
| TP-M2-14 | pick pending | ready | pick carries over; panel says picks pending | ✓ `UnfinishedPick_…`; M | |
| TP-M2-15 | any card | highlight, Y/Tab | preview lists only changed stats; toggle shows all; real = preview | ✓ `Preview_MatchesTheRealStats…`; M | |

### D. Mutations, implants, strains (Issues 5–7, 19)
| ID | Preconditions | Steps | Expected | Verify | Result |
|---|---|---|---|---|---|
| TP-M2-16 | each character | 20 mutation offers | 2 serums + 1 implant; strain lean ×2; own exclusive ×1.5, others' never; Coolant/Galvanic never for Cryo Failure; Targeting Eye rare | ✓ `EvenLevel_…`, `Lean_…`, `DeadOffers_…`; exclusives A5 | |
| TP-M2-17 | | take Adrenal twice | both apply | ✓ `Serum_…Stacks` | |
| TP-M2-18 | Coolant then Galvanic; buy a weapon later | | earliest fill wins; later weapon checks sources in order; element weapons untouched | ✓ `Fill_…FirstFillWins` | |
| TP-M2-19 | legs full | pick a legs implant; Back; confirm | "needs confirm"; Back changes nothing; confirm lists implant, strain count, set bonuses, max HP, fills; replace removes modifiers, effects, buffs | ✓ `PickingAnImplant…`, `Implant_Fills…`, `ReactivePlating_…`; M (Back) | |
| TP-M2-20 | 1, 2, 3 of a strain | add, then replace one away | 2-set at 2, 3-set at 3; drop below → off; confirm names it | ✓ `MyoTwoSet_…`, `ThreeSet_…` | |
| TP-M2-21 | each set | trigger it | Cryo 2 +30% freeze; Cryo 3 Brittle held + 60 f tail; Myo 2 +4 armor; Myo 3 shockwave cd 90 f, scales with armor; Volt 2 +1 jump; Volt 3 jumps react; Neural 2 hand-aim only; Neural 3 hand-aimed triggers only | ✓ PendingPieceTests | |
| TP-M2-22 | Focus, Overclock Serum | aim by hand vs fallback; HP above/below 50% | Focus crit only by hand; Overclock flips at 50%; both removed with the mutation | ✓ `FocusSerum_…`, `OverclockSerum_…`, `ConditionalModifiers_…` | |
| TP-M2-23 | Adaptive Cortex (Baseline), Minimalist Kit | add strains; sell weapons | +3% per strain held; +10% per empty slot, live | ✓ `AdaptiveCortex_…`, `MinimalistKit_…` | |
| TP-M2-24 | each implant | trigger it in play | Spring Tendons at dash end + push (Sentry immune); Frost Treads ≤ 2 patches; Discharge Coil on vent start; Cryo-Lattice crit + hand aim; Shard Spine frozen kills; Taunt aura; Hydra copies (not beams); Targeting Eye focus | ✓ PendingPieceTests; M (readability) | |

### E. Shop and items (Issues 8, 9, 15)
| ID | Preconditions | Steps | Expected | Verify | Result |
|---|---|---|---|---|---|
| TP-M2-25 | 4P | open break; P2 rerolls and buys | 4 cards each, ≈ 1/3 items, no duplicate cards, T1 only in waves 1–3; P1's stock and RNG unchanged by P2 | ✓ `Break_Stocks…`, `Stock_…`; isolation A6 | |
| TP-M2-26 | | buy; sell (incl. an Evolved weapon) | pays price; sell 40% of current tier price (Evolved as T3); never the last weapon; Minimalist recounts | ✓ `Buy_…`, `Sell_…`; Evolved sell A7 | |
| TP-M2-27 | | lock card 3; reroll; next break | card and price kept (inflation ignored); X/L toggles unlock | ✓ `Lock_Survives…`; unlock A1 | |
| TP-M2-28 | 10 items | buy each | stats apply; unique offered once; Lockbox 10% max 15 at wave end; Scanner −40% fee + exact hints this run only (no profile write); Ricochet bounces projectile hits only, never re-bounces; items have no sell entry | ✓ ItemTests; profile write A8; M | |
| TP-M2-29 | firearm-ban fixture character | stock 50 breaks; buy/fuse a banned result | banned families never stocked; buy and fuse fail with the reason | ✓ `BannedFamilies_…` | |
| TP-M2-35 | Riot Vest | buy at 30/40 HP | current HP +8 (spec; BUG-0004) | U after fix | |

### F. Combine, fusion, hints (Issues 10, 11, 13)
| ID | Preconditions | Steps | Expected | Verify | Result |
|---|---|---|---|---|---|
| TP-M2-30 | two T1 SMGs | combine | one T2, slot freed, free; T1 and T2 copies hit differently | ✓ `Combine_TwoCopies…`, `HigherTiers_…` | |
| TP-M2-31 | each recipe at T2+T2 | fuse | Evolved replaces both, slot freed, fee `price(40, w)` paid, state fresh | ✓ `Fusing_…`, `Recipe_Fuses…` | |
| TP-M2-32 | T4 + T3 parents | fuse | refund 50% of each parent's sell above a T2's | ✓ `HighTierParents_…` | |
| TP-M2-33 | Cryo-filled Railgun + Tesla; Cryo-filled SMG + Drone | fuse | Coilgun Shock only (fill dropped); Gunship inherits the earliest-ranked fill as native | A9 | |
| TP-M2-34 | fresh profile | read hint; fuse; next run | hint by tags ("a Shock tech weapon"); exact after `Fused`; persists; removed IDs skipped with a notice | ✓ `Hints_…`, `Discovery_…`; M (exported) | |

### G. Evolved weapons (Issues 11, 12, 19)
| ID | Preconditions | Steps | Expected | Verify | Result |
|---|---|---|---|---|---|
| TP-M2-36 | each Evolved | idle vs by hand | Coilgun: arc idle, beam by hand; Baton: jab Shock, slam Cryo, together Shatter; Cryoflare: mines idle, flare detonates armed mines ≤ 3 u; Lance: Toxic/Thermal per pulse, fallback Toxic; Rot Grinder: clouds ≤ 3; Gunship: 1 summon at SMG rate | ✓ PendingPieceTests; M (feel, readability) | |
| TP-M2-37 | 4 weapons incl. a T1 SMG; T1 SMG in shop | buy | per G02 | U after decision; M | |
| TP-M2-38 | 4 bots with all 6 Evolved | play a wave | no errors, no carry-over spikes | ✓ `EvolvedWeapons_FourBots…` | |
| TP-M2-39 | content | `validate` | every Evolved within the §5.4 tag budget; recipe graph lint | V ✓ `RecipeLint_…` | |

### H. Bots, tools, build (Issues 16–18)
| ID | Preconditions | Steps | Expected | Verify | Result |
|---|---|---|---|---|---|
| TP-M2-40 | | `run --run run/test-3 --seeds 50 --players 1`…`4`, each character | 0 crashes, deterministic per seed, choice-rate table filled | H | |
| TP-M2-41 | | `economy` twice; one `--set` sweep | identical CSV; earned − spent = left; sweep changes only its field | ✓ `Rows_AddUp…`, `Sweep_…` | |
| TP-M2-42 | | `golden`; `export.ps1` | golden PASS (updated on purpose only); exported self-test exit 0 | H, S | |

## Edge cases
| ID | Case | Expected | Verify |
|---|---|---|---|
| TP-M2-60 | **Stacking caps:** 3× Reflex + 2× Adrenal + attack-speed cards; 3× Hypothermic on Bulwark; Focus + crit cards III | additive pools; move ≥ −50%; crit ≤ 100% | U |
| TP-M2-61 | **Chain cap:** Volt 2 + Synapse Relay + an extra `chain-jumps` fixture | 3 jumps max; with Volt 3 a jump-3 reaction is dropped | U |
| TP-M2-62 | **Freeze pool:** Cryo Failure +30% + Cryo 2 + 3 freeze cards III | clamp +100% | U |
| TP-M2-63 | **Vulnerability pool:** Brittle from 2 players + 2 marks on one boss fixture (Frosted) | strongest Brittle + strongest mark, ≤ +60%; Brittle while Frosted + tail | U |
| TP-M2-64 | **Implant HP clamp:** fixture implant +20 max HP at full HP; replace; then regen | HP clamps to the new max, never rises with a later gain except by heal (G04, G09) | U (fixture) |
| TP-M2-65 | **Implant replace during active buff:** Reactive Plating ×3 at wave end, replace in break | buff gone at once; armor back | ✓ `ReactivePlating_…` |
| TP-M2-66 | **Replace that drops a set:** preview of the confirm vs real stats | preview = real, incl. set loss | U (extend the preview test) |
| TP-M2-67 | **Fusion refund:** T4 + T2 → refund = 50% × (sell T4 − sell T2); T2 + T2 → 0; currency < fee < currency + refund | refund exact; last case fails "can't afford the fee" (G07) | U |
| TP-M2-68 | **Rerolls at 0 currency:** shop, stat pick (min 1), mutation pick; then exactly the cost | "can't afford (n)", hash unchanged, counter not advanced; exact cost leaves 0 | U |
| TP-M2-69 | **Lock all 4, reroll** | per G06 | U |
| TP-M2-70 | **Sell then buy** into the freed slot in one break; buy the last card with exact currency | both work; wallet 0 | U |
| TP-M2-71 | **Wave end during a cooldown:** Myo 3 fires 10 f before `wave win`; ready at once; first hit next wave. Same for Cryo-Lattice, Reactive Plating, Targeting Eye | per G03: cooldowns, buffs and focus cleared | U |
| TP-M2-72 | **Wave end mid vent warning** (Overclocked + Discharge Coil) | vent cancelled, heat 0, **no** pulse; no latch carried into the next wave | U |
| TP-M2-73 | **Player out at wave end:** P2 out with Gunship Drone, Frost Treads patch and Lockbox | back at 50% + 25%; even pull-in share; Lockbox pays; drone back next wave; every break action allowed | U |
| TP-M2-74 | **Aura holder goes out:** Bulwark with Taunt Gland at 0 HP mid-wave | allies' DR drops the same tick; back next wave | ✓ `TauntGland_…StopsWhenOut` |
| TP-M2-75 | **Two auras:** 2 Bulwarks with Taunt Gland on one ally with armor + Threat | strongest only; total DR ≤ 0.65; Support power ≤ 20% ally DR | U |
| TP-M2-76 | **Focus target dies / leaves screen** | autos go back to their own rule the same tick; a new enemy never inherits the focus | U |
| TP-M2-77 | **Focus via Railgun pierce** | the first enemy hit becomes the focus | U |
| TP-M2-78 | **Mines at the cap:** 5th Mine Layer mine; Cryoflare at 4 mines + a mark detonation the same tick; Mine Layer + Cryoflare at 8 per player | oldest detonates (root); each mine bursts once; per-player cap 8 across both | U |
| TP-M2-79 | **Hydra + Cryo Grenade + Cryo Failure + Ricochet** | 3 chill bursts, extras without core; extras bounce once (depth 2), never re-bounce; no heat | U |
| TP-M2-80 | **Shard Spine:** Shatter kill; shard kill; Frosted boss fixture kill | shards use the triggering hit; shard kills spawn nothing; Frosted counts | U |
| TP-M2-81 | **Overclock Serum boundary:** HP exactly 50%; HP crossing 50% every tick | defined side at exactly 0.5 (`ownerHpAbove` = strictly above); no flicker exceptions | U |
| TP-M2-82 | **Adaptive Cortex** after a replace drops a strain to 0 | count falls by one | U |
| TP-M2-83 | **Minimalist Kit** with 1 weapon; fixture character with 2 slots | +30% max (slots − 1); +10% with 2 slots | U |
| TP-M2-84 | **Lockbox** at wallet 0, 149, 150, 300 | 0, 14, 15, 15 | ✓ `Lockbox_…Capped` (boundaries U) |
| TP-M2-85 | **Offer pool edge:** 4 implant slots full; fixture pool with 1 serum | implant card says "replaces X"; dry pool fills from the other kind; no duplicate cards | U |
| TP-M2-86 | **Stat at max** (dodge 60%, CDR 75%) | cards still offered; value clamps | U |
| TP-M2-87 | **Different tiers:** T1 + T2 of one weapon | combine fails "needs a second X at tier 1" | ✓ |
| TP-M2-88 | **Scanner fee floor:** fixture second discount (−50%) + Scanner | fee = 25% of base | U |
| TP-M2-89 | **Spring Tendons on elites/bosses/Sentry; mid-telegraph push** | elite push ×0.5, boss and Sentry 0; 1.5 u push interrupts a normal wind-up, 30 f re-arm | U |
| TP-M2-90 | **Two Railguns + Cryo-Lattice** | per G08: one 20 f cooldown per copy | U |

## Co-op and input matrix (pairwise selection)
R1–R16 = an L16 orthogonal array over 5 factors × 4 levels (players · devices · break action · player state · timing); every pair appears at least once. Actions: picks = pick + reroll-pick; shop = buy, sell, reroll, lock; craft = combine + fuse; implant = replace confirm. "Returned" = was out at wave end, back at 50% (+25%). At 1P "returned" reads as low HP (solo 0 HP = run over) and "nudge" checks that no countdown exists. Slots without a human are bots. R17–R20 are risk extras.

| ID | Players | Devices | Device event | Player state | Timing · action | Expected |
|---|---|---|---|---|---|---|
| R1 | 1 | pad (Xbox) | none | alive | break opens · picks | offers on frame 1; reroll price rises; A confirms once per press |
| R2 | 1 | KBM | keyboard unplug → replug | un-readied after ready | unplug · shop | pause; panel cursor kept; no double buy on replug |
| R3 | 1 | pad (PS5) | none | broke | mid-break · craft | fuse "can't afford the fee"; combine (free) works |
| R4 | 1 | Steam Deck | none | low HP | (no nudge at 1P) · implant | confirm lists losses; B cancels with no change; no countdown |
| R5 | 2 | Xbox + PS5 | none | P2 returned | mid-break · shop | P2 at 75%, full wallet share; P1/P2 stock independent |
| R6 | 2 | KBM + Switch Pro | none | P1 broke, 2 picks pending | nudge (P2 ready) · picks | reroll fails with reason; countdown shown; not forced (G01) |
| R7 | 2 | Switch Pro + generic | none | P1 already ready | break opens · implant | confirm works while ready (G05); wave starts only after P2 |
| R8 | 2 | Deck + Xbox | unplug P2 mid-shop → replug | alive | unplug · craft | pause before any action; fuse sent once; P2 keeps slot + wallet |
| R9 | 3 | 3 pads | none | P3 ready | nudge · craft | P1 fuses during the countdown; Evolved works next wave |
| R10 | 3 | KBM + 2 pads | none | alive | mid-break · implant | Enter (KBM) and A (pads) only drive their own panel |
| R11 | 3 | PS5, Switch Pro, generic | unplug P2 → replug | P2 returned | unplug · picks | pause; P2's pick queue intact |
| R12 | 3 | Deck + 2 pads | none | P3 broke | break opens · shop | buy/reroll fail with reasons; lock works (free) |
| R13 | 4 | 4 pads | unplug P4 mid-confirm → replug | P4 broke | unplug · implant | confirm still pending, not auto-taken; no state change while paused |
| R14 | 4 | KBM + 3 pads | none | P2 returned | break opens · craft | combines in 4 panels at once; replay verifies |
| R15 | 4 | Xbox, PS5, Switch Pro, generic | none | alive | nudge · shop | countdown visible to the last player only; not forced (G01) |
| R16 | 4 | Deck + 3 pads | none | P1–P3 ready | mid-break · picks | P4 picks + rerolls; actions while ready allowed (G05) |
| R17 | 4 | 4 pads | unplug two, replug in reverse order | alive | mid-break · shop | each panel keeps its own pad, cursor and wallet, or a prompt; never swapped silently |
| R18 | 2 | 2 pads | hotplug a third pad, press A | alive | mid-break | no new slot (count locked); new pad drives no panel |
| R19 | 1 | KBM | none | alive | mid-break · console open | typing `wave win` + Enter doesn't confirm a panel entry |
| R20 | 4 | bots | none | last player readies | final break → wave 3 → won | wave 3 starts once; run over screen; no break after the last wave |

## Interaction charters
| Charter | Time box | Focus combos | Pass bar |
|---|---|---|---|
| **C1 Chain Shatter (S-4)** | 60 min | Coilgun + Volt 3 + Synapse Relay, with a Cryo Failure ally (Railgun/SMG filled); also Galvanic Bone Saw. 4P, 300 Crawlers | carry-over ≤ 1 tick; ≤ 2 Shatters/s/target; ≤ 3 jumps; jump-3 reactions dropped; tick in budget; credit to the chain owner |
| **C2 Baton loops** | 45 min | Shatter Baton jab → slam → slam on clumps; + Cryo Failure (+1 chill), Volt 3, Cryo 3, Ionized + Hypothermic | no Shatter during lockout; uptime ≤ 50%; both element strains count fully; hybrid half on Neural |
| **C3 Brittle + reactions** | 45 min | Cryo 3 with Shatter / Thermal shock / Frostbite consuming the freeze; Flare marks; boss fixture Frosted; 4 Cryo players | tail covers the reaction's own damage; strongest only; pool ≤ +60%; Frosted counts for `on-freeze` |
| **C4 Hydra chill** | 30 min | Hydra Gland + Cryo Grenade + Cryo Failure; + Ricochet; Cryoflare flares (hybrid: not built, confirm the gap) | extras no core, no mark, no heat; freeze lockout holds; bounce depth ≤ 2 |
| **C5 Taunt at 4P** | 30 min | Bulwark + Taunt Gland + 3 allies stacked; second Bulwark; Bulwark goes out | DR ≤ 0.65; strongest only; aura off the tick the holder is out; Threat pulls but allies still take hits ≥ 1 |
| **C6 Vent pulses** | 45 min | Overclocked + Discharge Coil + Adrenal ×2 + Flare burn (Overload); wave end during warning | ≤ 1 pulse per vent; 300 f lockout; Overload cd; no pulse when the wave ends mid-warning |
| **C7 Interrupt lock** | 30 min | Spring Tendons at max dash CDR (75%) vs Brutes/Lungers, armored elites, Sentry | no permanent lock on elites (×0.5) beyond the 30 f re-arm; Sentry never moves; report Brute time-to-attack |
| C8 Break chaos | 45 min | 4P break: rerolls at 0, lock all, fuse with refund, Lockbox saving, Minimalist selling, nudge, unplugs (R2, R8, R13, R17) | every rejection has a reason; no hash change on rejects; replay verifies |
| C9 Combust streams | 45 min | Napalm Lance + Overclocked + Neural 2/3 (S-1 Lance variant); Rot Grinder + a Thermal ally | ≤ 2 Combusts/s/target; carry-over ≤ 1 tick; Lance ≥ 1.3× the pair per slot (balance) |

## Automation candidates
| # | Kind | What | Cases |
|---|---|---|---|
| A1 | Unit | Table test: every break action × every failure reason → exact reason, hash unchanged, no counter/RNG advance (today's contract test only feeds garbage and asserts nothing when a command succeeds) | 04, 27, 68, 69 |
| A2 | Unit | Fixture implant with max HP + fill + summon: replace clamps HP, re-ranks fills, despawns summons | 64, G09 |
| A3 | Unit | Mutation-pick reroll (×1.5 factor, own counter); exact-cost and cost−1 for all three rerolls | 13, 68 |
| A4 | Unit | Pull-in split includes a player who was out | 09, 73 |
| A5 | Unit | Other characters' exclusives never roll (200 offers per character) | 16 |
| A6 | Unit | Per-player isolation: P2's rerolls/buys don't change P1's offers, stock or RNG streams (4P) | 25, R5 |
| A7 | Unit | Evolved sells as T3; Minimalist recount after a sell | 26 |
| A8 | Unit | Recipe Scanner never writes discovery to the profile | 28 |
| A9 | Unit | Fusion with filled parents: Coilgun/Rot Grinder drop fills; Gunship bakes the earliest-ranked fill | 33 |
| A10 | Unit | Wave-end clears effect cooldowns, timed buffs, focus (after G03); nudge never forces (after G01); Riot Vest HP (after G04); twin buy (after G02) | 06, 35, 37, 71 |
| A11 | Unit | Edge rows 60–63, 67, 72, 75–83, 85, 86, 88–90 | edge |
| A12 | Headless | `interactions.md` §8 **S-4** (C1) and S-1 Lance / Rot Grinder variants as pass/fail runner scenarios | C1, C9 |
| A13 | Headless | 4P bot run with every action type → replay file verifies; 50 seeds × 1–4P × 4 characters, 0 crashes (CI) | 05, 40 |
| A14 | Headless | Q-052 income check as a threshold in `economy` (fails today; turns on after the balance pass) | 11 |
| A15 | Self-test | Exported self-test opens a `run/test-3` break with 4 panels and sends one action per section | R14 |
| A16 | Data lint | Each mutation: exactly 1 strain tag that has a strain; implants exactly 1 `slot:`; `exclusive` names a real character; no strain set still `pending`; `when`/count-source IDs exist; stat-pick cards name real stats; recipe parents list each other in `fusesWith` (warning → error) | 39 |

## Debug tooling needed
Existing console: `spawn … [elite]`, `give weapon <id> [player] [tier]`, `give item|mutation|xp|currency`, `drop weapon`, `level`, `god`, `wave win|lose`, `seed`, `zone acid`.
| Tool | Purpose | Cases |
|---|---|---|
| `help` lists `give mutation` ([BUG-0005](../bugs/BUG-0005-console-help-missing-give-mutation.md)) | the playtester can find it | checklist |
| `remove mutation <id> [p]` | set loss, Adaptive Cortex, fills without an offer roll | 20, 82 |
| `offer mutation <id> <id> <id> [p]`, `offer stat …` | force a pick card set: the implant confirm without RNG (`give mutation` replaces silently, skipping the confirm) | 19, 85 |
| `shop set <card> <weapon\|item> <id> [tier] [p]` | stock a twin / a recipe parent | 37, 69 |
| `player <p> out\|in`, `player <p> hp <v>` | aura holder out, out at wave end, Overclock 50%, HP clamp | 73–75, 81 |
| `heat <p> <0–100>` | quick vent for Discharge Coil | 72, C6 |
| `run wave <n>` | jump to wave n (tier odds, inflation) | 25, 26 |
| F3 rows: effect cooldowns left, timed buffs + expiry, aura sources, focus target, Brittle; break row: reroll counters, nudge ticks | see what the sim decided | 71, 75, 76 |
| Runner: `--characters a,b,c,d` (per slot) and `--give "<p> <console line>"` | headless charters (Cryo Failure ally + 3 Volt players) | C1–C9 |

## Regression additions
Add to `docs/qa/regression.md` after the M2 playtest:
| ID | Area | Check | Automated? |
|---|---|---|---|
| TP-M2-01 | Run loop | wave → break → … → won; ready gate | yes |
| TP-M2-03/04 | Commands | every rejection: reason + hash unchanged | yes (A1) |
| TP-M2-05 | Replay | 4P run with every action verifies | yes (A13) |
| TP-M2-06 | Break | nudge never forces (after G01) | yes |
| TP-M2-13 | Rerolls | cost curves, separate counters, 0-currency fail | yes |
| TP-M2-15 | Preview | preview = real stats | yes |
| TP-M2-19/20 | Implants/strains | confirm, replace losses, set toggle | yes |
| TP-M2-27 | Shop | lock keeps card + price across breaks | yes |
| TP-M2-31/32 | Fusion | gate, fee, refund, fresh state | yes |
| TP-M2-36 | Evolved | each Evolved idle vs by hand | yes |
| TP-M2-40 | Bots | 50 seeds × 1–4P, 0 crashes | yes |
| TP-M2-71 | Wave end | cooldowns/buffs cleared (after G03) | yes |
| TP-M2-78 | Deployables | mine caps and mark detonation | yes |
| C1 (S-4) | Cascade | chain Shatter budget | yes (A12) |
| R8, R13 | Input | unplug mid-shop / mid-confirm | manual |

## M2 playtest checklist (Issue 17, by hand in the exported build)
Start: `pwsh game/tools/export.ps1`, then `game\build\windows\Evolve.exe -- --run run/test-3 --overlay` (add `--character character/<id>` to skip select). Console: `` ` ``. `give weapon <id> <player> <tier>`: the number after the ID is the **player** (1 = you), not the loadout slot; full loadout → `drop weapon <n>` first. `god on` if wave 1 kills you (solo bots rarely clear it). Read `docs/qa/known-issues.md` first.
- [ ] **Full run, no console:** play all 3 waves of `run/test-3` as Baseline. Was every break decision readable, and did the break take < ~45 s?
- [ ] **Stat pick + preview:** level up (`level` ×3), reroll a stat pick twice (price rises), check the before → after, toggle all stats (Y / Tab).
- [ ] **Mutation pick:** reroll a mutation pick; take a serum and an implant; can you tell which is which?
- [ ] **Implant replace:** `give mutation spring-tendons` + `give mutation adrenal-serum` (Myo 2), then `level` until a Legs implant is offered (`give mutation` itself replaces silently, no confirm). Does the confirm list the lost Myo set, and does Back cancel?
- [ ] **Strain sets:** `give mutation adrenal-serum` + `hypertrophy-serum` (Myo 2: +4 armor), then `reactive-plating` (Myo 3). Does the shockwave read when you get hit?
- [ ] **Shop:** buy, sell, reroll, lock (X / L) a card, ready, and see the lock next break at the same price.
- [ ] **Twin buy with 4 weapons** (G02): own 4 incl. one T1 SMG with an SMG in stock. What did you expect to happen?
- [ ] **Combine:** `give weapon security-smg 1` twice, combine, feel T2 vs T1.
- [ ] **Fusion:** `give currency 300`, `give weapon railgun 1 2`, `give weapon tesla-coil 1 2`, read the hint, fuse, fire the Coilgun idle vs by hand. Repeat for Cattle Prod + Cryo Grenade (Shatter Baton jab → slam).
- [ ] **One Evolved per run:** try Napalm Lance (Acid Sprayer + Incinerator), Cryoflare Beacon (Flare Pistol + Cryo Mine Layer), Rot Grinder (Bone Saw + Spore Pod), Gunship Drone (Attack Drone + Security SMG). Which felt like a payoff?
- [ ] **Hints persist:** after a fusion, quit and start a new run: the recipe shows exactly.
- [ ] **Items:** buy Lockbox and save currency across a wave; Minimalist Kit with 2 weapons; Recipe Scanner then fuse (fee −40%).
- [ ] **Characters:** one run each as Cryo Failure (Shard Spine), Overclocked (Discharge Coil: does the vent pulse read?), Bulwark (Taunt Gland).
- [ ] **Controller:** unplug the pad in the shop and in the implant confirm, replug: nothing bought or lost.
- [ ] **After:** keep `%APPDATA%\Godot\app_userdata\Evolve\replays\last.replay.json` and run `evolve-runner replay` on it; notes go to `/playtest-debrief`.
