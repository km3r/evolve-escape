# Test plan: M5 Co-op

Status: Proposed · Owner: qa-lead · Last updated: 2026-11-17 · Verdict: Not run

Spec: `docs/plan/issues/m5-coop.md` (Issues 1–10) · `coop.md` "Revives at 2P+", "Buying revive charges", "Credit details", §4 "Sharing and trading", "Continue without Pn" · `interactions.md` §5.9, §15 (and §11.4, §11.10, §14) · `levels-and-bosses.md` "Co-op mechanics when players are out" · `ui-ux.md` §22 · `ui/pause-menu.md` §9 (all Proposed 2026-11-17). Related: `docs/qa/test-plans/pause-menu.md`, `core-loop.md` same-tick order, BUG-0006, BUG-0010.

**Scope:** 2P+ marker revives, bought charges with a split cost, cross-player credit and the proc-chain overlay, adaptive requirements (Q-060), Exchange gift / pool / pass, "continue without Pn", the 1–4P bot harness, regression of the co-op features that already exist, and the pause checks deferred from pause Issue 8. **Out of scope:** team upgrades, online, friendly fire, rejoining after a leave.
**Verify codes:** U = xUnit · H = headless runner / bot harness · V = data lint · S = engine self-test · P = `--screenshot` · M = manual (exported build, console, F3). ✓ = already automated (test named).
**User questions:** Q-150 (where charges are sold), Q-151 (damage / leaving the ring), Q-155 (Hold share N vs A), Q-156 (pods by A), Q-157 (locked marker and the camera), Q-159 (who may "continue without" from pause). Rows tagged with a Q list the expected result per option; the recommended option is **bold**. Q-158 is settled by `coop.md` (readying never confirms, declines or blocks; the break end cancels), so it has no rows.
**Exit (Ready):** U/H/V/S/P green; golden hash changed only on purpose (noted in the commit); 50-seed `run --run run/biome-1 --players 1..4 --profile novice` with 0 crashes, 0 stalls and every harness assertion below; 4P replay with every M5 command verifies bit-for-bit; no open S1/S2; G01–G08 settled; charters C1–C4 run; Issue 10 couch session debriefed.

## Spec gaps found
Not added as review notes in other owners' docs (caller instruction); route each to the owner.
| ID | Gap | Proposal | Owner | Cases |
|---|---|---|---|---|
| G01 | **Charge-buy holds vs live shares.** `coop.md` holds every payer's share at start (shares never move). `ui-ux.md` §22.2 keeps shares live, re-asks a "yes" whose share rises, and leaves holding TBD | ui-ux adopts the hold (header "◎86 · ◎20 held"); drop the re-ask path | ui-ux-designer | 28, E16 |
| G02 | **A leave during a charge-buy confirm.** `coop.md`: any leave cancels. ui-ux §22.2: the leaver is dropped from the split and the buy completes or cancels "by its rule" | Keep `coop.md` (cancel, initiator restarts at the new k); ui-ux aligns | ui-ux-designer | 33, E13 |
| G03 | **Pool flow differs.** `coop.md`: one decline cancels the whole pool; everything moves on the **last confirm**; each teammate confirms the amount asked. ui-ux §22.3: a ✕ row inside a running total, an extra "FUNDED · Ⓐ Buy now" commit by the initiator, and receivers editing their pledge (Ⓨ Amount row) | One flow. Proposal: `coop.md`'s (no partial pools, no edited pledges, no extra commit) | systems-designer + ui-ux-designer | 67–69 |
| G04 | **Passing a weapon the receiver already holds.** ui-ux previews "combines with their Railgun T2 → T3"; `coop.md` never mentions a combine on pass and blocks "no free slot". Is a pass into a combine allowed with full slots? Does it count as the receiver's buy-combine (fee, tier cap, Evolved)? | State it in `coop.md` §4 pass detail; if allowed, full slots don't block a combining pass | systems-designer | 75 |
| G05 | **Same-tick order inside a channel tick.** "A reviver who goes out stops counting at once" vs "a channel that reaches full on the tick its last reviver went out completes". Undefined: does that tick's progress count; where channel progress sits relative to damage, downs, the objective and the wipe | Add to `core-loop.md` same-tick order: damage → downs → channel progress (revivers up at tick start count) → completions (slot order) → objective → wipe | systems-designer | E02, E03 |
| G06 | **When a revived player joins A.** `coop.md`: "A rises that tick (bosses next cycle)". `levels-and-bosses.md` Hold: in k at once, in A only after `reviveGraceSeconds` 5 s | One rule; proposal: levels-and-bosses' (latched need for counters, 5 s grace for rate mechanics); `coop.md` points to it | systems-designer + level-boss-designer | 23, 50, 54 |
| G07 | **Hold rate formula written two ways.** `interactions.md` §11.4: `base × (0.5 + 0.5 × min(k,A)/A)`; `levels-and-bosses.md`: `base + (1 − base) × min(k,A)/A` plus `zoneShare[4]`. Same only when base = 0.5 and "base" means different things | One formula and one field name in both docs; QA test vector at k/A = 1/4, 2/4, 4/4 | level-boss-designer + systems-designer | 48, 54 |
| G08 | **Float rounding in money maths.** `ceil(taxRate × x)` in `float` is wrong for in-range rates: 0.3 × 100 → 31, 0.15 × 100 → 16 (166 and 81 misses in x = 1–5000). Price `round(…)` has no mode (C# defaults to banker's) | Rates as integer per-mille in data; integer maths; price half-up on an exact rational. Property test over every rate step in its range (same fix as M4 G02) | systems-designer + tech-architect | 25, E29 |
| G09 | **Two completions on one tick "resolve in slot order":** slot of the downed player or of the reviver? | Downed player's slot (stable: one marker = one slot) | systems-designer | 09 |
| G10 | **`maxPerBreak` and failed buys.** Does a declined, expired or cancelled buy use up the 1 per break? The griefing row implies attempts are limited; the flow says "reached" only on completion | Only completed buys count; a player whose buy was declined can't start another for 5 s (anti-spam) or no limit, state which | systems-designer | 32 |
| G11 | **The Exchange branch won, then players still in drop below 2** (a leave during the wave). The break can't open the Exchange: normal shop? Reward lost? Also a vote board offering Exchange when a leave happens mid-vote | Break opens as a normal shop; the branch counts as paid (nothing to pay); a mid-vote leave re-checks conditions and hides the slot | systems-designer | 80, E31 |
| G12 | **"Self-effects do nothing while out" has no data home.** Which `on-X` verbs are self (heal, currency, self-buff, shield on self) vs outward (damage, status, ally buffs, summon spawn?) isn't declared, so add-on verbs can't follow it. A summon spawned by an out owner's `on-kill`: allowed, dormant, or blocked? | Each effect verb declares `target: self\|outward` in its contract (rule 9); summon spawns while out = blocked (they'd go dormant at once) | systems-designer + tech-architect | 41 |
| G13 | **Names and entry paths for the leave.** `coop.md` `leave(player)` vs `pause-menu.md` §9 `action/continue-without`. The disconnect overlay uses "hold Ⓧ" with no 2P+ countdown; PLAYERS uses "hold Ⓐ" + 2 s countdown any B cancels. Two consent models for the same command | One command ID; same countdown on both paths (or say why the overlay path differs) | ui-ux-designer | 86, E06 |
| G14 | **Leaves that end something.** (a) The last unready player leaves → "counts as ready" → the break ends at once and pending requests cancel; (b) leaving the only up player while the rest are out ends the run (`coop.md` TBD wording). Offer both? Warn? | Both allowed; the confirm card says "this starts the next wave" / "this ends the run" | ui-ux-designer + systems-designer | 81, 85 |
| G15 | **Stand-up invulnerability kind.** `interactions.md` §11.10 says hit-only (zone ticks land); `coop.md` and the build say full; §15.3 leaves it TBD to qa/combat | QA position: full for both (the marker is always on a safe cell; one rule is easier to test). Combat confirms | combat-designer | 02, E23 |
| G16 | **Push-out on revive.** ui-ux §22.1 "Done" draws "the push-out ring"; `coop.md` ships none in M5; `combat-and-controls.md` lists 2.5 u | ui-ux drops the push-out visual for M5 | combat-designer + ui-ux-designer | 18 |
| G17 | **Stale TBDs in ui-ux §22.** §22.1 overlapping rings (decided in `coop.md`: nearest centre, ties to the lower slot); §22.2, §22.3, §22.9 still carry Q-158 (dropped) | Point to `coop.md`; keep the READY warning text "1 request waiting on you" as the UI rule | ui-ux-designer | 10, 31 |
| G18 | **Request answered on its expiry tick; DoT kill ties on same-tick stacks.** No order stated for a command vs an expiry in one tick; "ties to the newest stack" has no tie-break when two players' stacks land on the same tick | Commands apply before timers expire (the answer wins); same-tick stacks tie to the lower slot | systems-designer | E14, E30 |
| G19 | **Ring edge.** "Body centre inside" the radius: is exactly 1.5 u inside? | Inclusive (≤), as Hold zones (built `>` out-of-range check) | systems-designer | 03 |

## Functional cases
| ID | Iss. | P | Preconditions | Steps | Expected | Verify |
|---|---|---|---|---|---|---|
| TP-m5-01 | 2 | 2,3,4 | mid-wave, charges ≥ 1 | P2 to 0 HP | marker at the down position that tick; not an entity (no HP, untargeted, blocks nothing); enemies re-pick | U |
| TP-m5-02 | 2 | 2,3,4 | P2 out | P1 stands in the ring 120 ticks | P2 up at 50% on the marker's cell, 90 ticks invulnerable (G15), dash ready, heat 0, auras on, dormant summons wake; charge −1 **on the completion tick**, none reserved at start | U |
| TP-m5-03 | 2 | 2 | P2 out | P1 centre at 1.49 / 1.50 / 1.51 u | channels at ≤ 1.50 (G19), not at 1.51 | U |
| TP-m5-04 | 2 | 3,4 | P4 out | 1, 2, 3 revivers inside | 120 / 80 / 80 ticks; one bar, one charge | U |
| TP-m5-05 | 2 | 2,3 | channel at 50% | a landed hit on a reviver; a second hit 10 ticks later; a dodged and an i-framed hit | **(c)** / (a): frozen 30 ticks from the last landed hit (no stacking); dodged / i-framed don't pause · (b): never pauses (Q-151) | U |
| TP-m5-06 | 2 | 2 | channel at 50% | reviver leaves; returns at tick 59 / 61 | **(c)**: kept at 59, reset to 0 at 61 · (a): 0 at once · (b): kept all wave (Q-151) | U |
| TP-m5-07 | 2 | 2,3 | pool 0 | P2 down; P1 stands on it | marker locked (grey ring, ⚕̸, "BACK AT WAVE END"); no channel; P2 back at wave end at 50% | U, S |
| TP-m5-08 | 2 | 4 | 1 charge; P3 and P4 out; two channels | the P3 channel completes first | 1 charge spent; P4's channel stops, resets, marker locks that tick | U |
| TP-m5-09 | 2 | 4 | two channels both complete on tick T | 2 charges; then 1 charge | 2: both up; 1: the lower **downed** slot (G09) up, the other resets and locks | U |
| TP-m5-10 | 2 | 3,4 | two out, rings overlap | reviver in both; then equidistant | channels the nearest centre only; tie → lower slot (G17) | U |
| TP-m5-11 | 2 | 2,3 | P2 out | hazard floor / gas / sealing Escape cell / closing Lockdown door covers the marker | slides to the nearest safe walkable cell; progress kept | U |
| TP-m5-12 | 2 | 3,4 | P3 out | out, exited (Escape), left and solo-down players inside; a dash ending inside; firing inside | only up players channel; dash end counts; firing never interrupts | U |
| TP-m5-13 | 2 | 2,3,4 | charges > 0 | everyone out (markers present) | run over that tick (markers and channels aren't "up") | ✓ `Wave_FailsWhenEveryoneIsOut` + U at 3/4P |
| TP-m5-14 | 2 | 2,3 | Escape, P2 out | every up player exits | wave clears; P2 returns at wave end; no charge | U |
| TP-m5-15 | 2 | 2,3 | Hold, P2 out | reviver inside a zone; marker inside a zone | reviver charges it; marker never | U |
| TP-m5-16 | 2 | 2,3 | Warden breather; Lockdown with doors | revive in the breather; P2 goes out behind a door with a charge left / with 0 | channel works in every phase; path segments drop with a 60 f warning for 6 s or until the revive ends; with 0 charges no drop | U, M |
| TP-m5-17 | 2 | 1 | solo | go down twice | second wind as built; no marker, no ⚕ counter | ✓ `SecondWindTests`, `Solo_SecondWind_IsCountedAsARevive` |
| TP-m5-18 | 2 | 2,4 | scripted states | screenshot: ring, beacon, arc, revivers' shapes, paused hatch, reset drain, locked, counter tick, corner panel (OUT / REVIVING / back at wave end), done chip | as §22.1; no push-out ring (G16); ring under telegraph decals, beacon above enemies and gas | S, P |
| TP-m5-19 | 2 | 3,4 | two out at opposite corners | charges 1, then 0 | revivable markers always framed; locked: **(b)** not framed · (a) framed · (c) edge pointers (Q-157) | S, P |
| TP-m5-20 | 2 | 2–4 | novice bots | `run --run run/biome-1 --players 2..4 --profile novice --seeds 50` | bots walk to markers and revive; harness H2 holds | H |
| TP-m5-21 | 2 | 2–4 | console | `force out <slot>`, `set charges <n>`, `revive <slot>` | each works; run tainted | U, M |
| TP-m5-22 | 2 | 2 | P2 with a drone, Tesla aura, burning target | P2 out 3 s → revived; out 8 s → revived | drone acts in the 5 s grace, dormant after, wakes at revive; aura off while out; DoT kept crediting | U |
| TP-m5-23 | 2,5 | 4 | Lockdown P3, A = 2 latched | revive a third player mid-cycle | need stays latched; rises at the next Light (G06) | U |
| TP-m5-24 | 3 | 1–4 | each break kind | open the shop | charge card per Q-150: **(b)** Special shop + Exchange · (a) Special only · (c) every break; solo label "+1 SECOND WIND"; hidden (not greyed) where not offered | U, S |
| TP-m5-25 | 3 | 1–4 | W4, t3 base 90 × 1.21, bought 0; then 1 | read `ChargeOffer` | 163 / 261 / 343 / 425 for k = 1–4; 3P bought 1 → 429; Costly Lives ×2; exact half-up (G08) | U |
| TP-m5-26 | 3 | 3 | price 80, all rich | preview | 27 / 27 / 26 (remainder 1 each in slot order) | U |
| TP-m5-27 | 3 | 3,4 | 3P price 80, P3 has 12 · 4P price 100, P3 12, P4 0, P2 40 | preview, buy | 34 / 34 / 12 · 48 / 40 / 12 / 0; Σ = price; blocked when the team total < price | U |
| TP-m5-28 | 3 | 3 | buy pending | P2 tries to spend held money | rejected; "held" shown; free money spendable (G01) | U, S |
| TP-m5-29 | 3 | 1–4 | buy started | everyone confirms (1P: one press) | shares paid, +1 charge at once, toast per panel, strip counter +1 | U, S |
| TP-m5-30 | 3 | 2–4 | buy pending | decline; initiator cancels; 900 ticks pass; everyone ready; hard cap | each: nothing paid, holds released, toast with the reason | U |
| TP-m5-31 | 3 | 3 | buy pending | P2 readies, then answers yes | ready doesn't answer or block; the yes counts; a pending buy never delays the wave; the break ending cancels it | U |
| TP-m5-32 | 3 | 2–4 | — | start a second buy while one is pending; after one completes (`maxPerBreak` 1); after a decline | rejected with reason / rejected / per G10 | U |
| TP-m5-33 | 3 | 3 | buy pending | P3 is "continued without" | cancelled, holds released; initiator restarts with k = 2 (price ×1.6, not ×2.1) | U |
| TP-m5-34 | 3 | 1–4 | 4P break, 130% text | screenshot preview modal, waiting button, banner, ✔/✕ marks, toasts | §22.2 + §22.5; fits 22 px, no "…" | S, P |
| TP-m5-35 | 4 | 2 | P1 Cryo applied, P2 Shock hit | Shatter | credit and `on-reaction` to P2; damage scales with P2's `stat/reaction-damage` | U |
| TP-m5-36 | 4 | 2,4 | stacks owned by P1 only / P2 only / mixed | P2 triggers | *allyFirst* false / … / true if any consumed stack owner ≠ P2 | U |
| TP-m5-37 | 4 | 2 | P1's drone, mine, zone tick, aura tick trigger a reaction | kill | owner credited; reaction scales from the owner's live stats | U |
| TP-m5-38 | 4 | 3 | three players' burn stacks | DoT kill | credit = stacks that dealt most in the killing tick; tie → newest (G18) | U |
| TP-m5-39 | 4 | 2 | P1 applied burn, then out | DoT kill | credit P1; P1's outward `on-kill` (damage, statuses) fires; self-effects (heal, currency, self-buff) don't (G12) | U |
| TP-m5-40 | 4,8 | 3 | P1 left; P1's mine kills; Purge | kill | drops and quota count; no `on-X` from P1 | U |
| TP-m5-41 | 4 | 2 | two players' hits land on one tick | kill | credit = first instance in resolution order taking HP ≤ 0 | U |
| TP-m5-42 | 4 | 1–4 | gas, live floor, objective target, mark, Brittle kills | kill | no credit, no `on-kill`, no drops (environment) | U |
| TP-m5-43 | 4 | 2 | P2 has `stat/heal-drop-chance` | P2's reaction kills | heal roll uses P2's stat | U |
| TP-m5-44 | 4 | 2,4 | dev build | `overlay procs`, `overlay procs P2` | each reaction: applier → trigger → credit; kill rows; filter works; hash identical with the overlay on and off | S, U |
| TP-m5-45 | 4 | 4 | four players on one target | Cryo ×2 by P1, Shock by P2 and P3 the same tick | one Shatter (per-target, per-type cooldown 0.5 s, shared); credit per resolution order | U |
| TP-m5-46 | 5 | 4 | every §"Biome 1 slice" row | A = 4, 3, 2, 1 (forced out) | requirement = min(required, A) per row (Hold rate G07, sync need, windows, door rolls, Warden chain min(A,3), Escape exit); pods per Q-156 **(a)** by A / (b) N capped by `maxAlive` | U |
| TP-m5-47 | 5 | 4 | Lockdown P3, 2 sectors armed, need 3 | a player goes down | need 2 → opens that tick | U |
| TP-m5-48 | 5 | 4 | need latched at A = 2 | revive to A = 3 mid-cycle | unchanged until the next cycle | U |
| TP-m5-49 | 5 | 2–4 | downed body parked on a Hold zone, in a vent's quiet radius, on a terminal | wait | never counts; a camper going down unquiets the vent that tick | U |
| TP-m5-50 | 5 | 4 | down 1, 2, 3 players across a wave and a boss | compare | boss/enemy HP, add budget, alive caps, quotas, vents, Hunt targets, panels unchanged | U |
| TP-m5-51 | 5 | 1 | second wind mid-cycle | — | need stays 1; nothing completes at A = 0 | U |
| TP-m5-52 | 5 | 4 | Hold, 2 up of 4 | P3 revived inside the zone | Q-155 **(b)** share by A live, fill kept as a fraction; revived in k at once, in A after 5 s · (a) by N · (c) A only falls | U |
| TP-m5-53 | 5 | 3 | sync window running | a player goes down | window keeps its length; the next uses the new A | U |
| TP-m5-54 | 5 | 3 | Lockdown, two down | the last player plays every phase | completable (manual check from the issue) | M |
| TP-m5-55 | 6 | 2 | Exchange break, P1 ◎86 | gift 50 to P2 | composer shows "tax ◎10 · P2 gets ◎40"; on accept P1 −50, P2 +40 | U, S |
| TP-m5-56 | 6 | 2 | — | gift 5 / 4 / more than free money / with ◎ held | 5: tax 1, gets 4; 4 and over-free blocked with reasons | U |
| TP-m5-57 | 6 | 2,3 | gift pending | refuse; cancel; 900 ticks; all ready; hard cap; sender or receiver leaves | nothing moves, holds released, reason toast | U |
| TP-m5-58 | 6 | 4 | — | P1 sends twice; P2, P3, P4 all send to P1 | 2nd outgoing blocked; 3 incoming fit; banner "1 of 3" | U, S |
| TP-m5-59 | 6 | 1,2 | solo; 2P with one left; failed wave voted Exchange | open the break | solo never; 1 active never; failed wave still opens (*paysOnFail*) | ✓ `Solo_TheExchangeBranchNeverShows_TwoPlayersSeeIt` + U |
| TP-m5-60 | 6 | 2–4 | — | accept | one break command, logged; replay verifies | U, H |
| TP-m5-61 | 6 | 2–4 | pad and KBM | TRADE tab, composer, amount hold-repeat (0.35 s, ×5 after 1.5 s), banner focus (↑ from top row) | §22.3/§22.5; RB×4 A still readies | S, M |
| TP-m5-62 | 7 | 2 | P1 ◎42, Railgun T2 62 in P1's shop | pool: ask P2 for 20 | P2 pays 24 (20 + tax 4); P1 pays 42 untaxed; item to P1 | U |
| TP-m5-63 | 7 | 3 | pool asks P2 and P3 | P3 declines | whole pool cancels; card held as locked while pending (reroll keeps it); price fixed at send | U (G03) |
| TP-m5-64 | 7 | 2 | P1's slots full at completion | P2 confirms | confirm greyed with reason; P1 sells → P2 confirms; else expires, nothing moves | U |
| TP-m5-65 | 7 | 2 | P1 passes a T2 (price 62) to P2 | accept | fee max(ceil(0.2 × 62), ceil(0.2 × sellValue)) = 13 paid by P1; tier, Evolved level, feed travel; per-weapon state resets; filled element dropped, P2's fills re-checked; native/baked kept | U |
| TP-m5-66 | 7 | 2,3 | — | pass to a full receiver; to a character that can't use it; the last weapon; a held weapon (sell, fuse, feed it) | blocked with reasons; no auto-sell | U |
| TP-m5-67 | 7 | 2 | pass pending | P2 fills last slot, tries confirm; frees one | greyed with reason, then confirms | U |
| TP-m5-68 | 7 | — | fixture `passFeeRate` 0.05 | `validate` | lint `passFeeRate ≥ taxRate × sellFraction` fails | V |
| TP-m5-69 | 7 | 2 | any price / sellFraction / rates in range | buy → pass → sell vs sell → gift | the pass never moves more than the gift (property) | U |
| TP-m5-70 | 7 | 2 | P2 holds Railgun T2, full slots | P1 passes Railgun T2 | per G04 | U |
| TP-m5-71 | 7 | 3 | P1 has a gift, a pool part and a charge share held | try to buy, gift, start another buy | free money = wallet − all holds; each over-spend rejected | U |
| TP-m5-72 | 8 | 3 | P3's pad unplugged mid-wave | overlay → continue without P3 | `leave` applied at the first tick after resume; P3 removed (0.3 s fade), marker gone, panel "LEFT" + frozen ◎ | U, S |
| TP-m5-73 | 8 | 3,4 | P3 left | play a wave | spawns, HP, XP/currency per kill, heal caps at N | U |
| TP-m5-74 | 8 | 3,4 | P3 left before / during a vote | vote | P3's vote removed, never waited on; majority of the rest; ties random | U |
| TP-m5-75 | 8 | 2 | P2 left | next Exchange choice | `min-active-players` hides it; TRADE closes; pending requests cancel (G11) | U |
| TP-m5-76 | 8 | 3 | P1 and P2 out, P3 up | P3 left | run ends at the end of that tick unless the objective is met (G14) | U |
| TP-m5-77 | 8 | 3 | P3 out / P3 reviving P2 | P3 left | P3's marker aborts, no charge; as reviver stops counting (grace) | U |
| TP-m5-78 | 8 | 3 | P3 has drone, aura, pack bonus counted, mines, DoTs | P3 left | summons despawn at once, aura and pack count stop; mines/zones/DoTs persist and credit, no `on-X` | U |
| TP-m5-79 | 8 | 3 | P3 left; currency on the floor | wave end | pull-in split between P1 and P2; remainder in slot order skipping P3; P3's ◎ unchanged | U |
| TP-m5-80 | 8 | 3 | break, P3 the last unready | P3 left | panel greys, counts as ready → break ends; pending trades and buy cancel (G14) | U |
| TP-m5-81 | 8 | 2–4 | Pause › PLAYERS | rows, Off rows (LEFT; last active), confirm card, hold A / press twice, 2 s countdown, B from anyone incl. the named player | §9; who may act per Q-159 **(b)** anyone, any B cancels · (a) only yourself · (c) yourself, others via the overlay | S, P |
| TP-m5-82 | 8 | 1–4 | — | open pause | PLAYERS hidden in solo; after a leave RESTART is Off with the reason | ✓ TP-pause-33 + S |
| TP-m5-83 | 8 | 3 | replay with a leave mid-wave and one in a break | verify | bit-for-bit, same state hashes | H |
| TP-m5-84 | 8 | 3 | P3 left at W3 | finish the run | results: frozen build "left at W3"; no time bonus, branch rewards, heals or XP for P3 after the leave | U, S |
| TP-m5-85 | 8 | 2 | P2 left | P1 goes down | no second wind (run count 2), no reviver → run over; confirm card warned "nobody can revive you" | U, S |

## Edge cases
| ID | Iss. | Case | Expected | Verify |
|---|---|---|---|---|
| E01 | 2 | Channel completes on the objective tick | wave succeeds; channel aborts; no charge (BUG-0006 pattern) | U |
| E02 | 2 | Channel reaches full on the tick its last reviver goes out | completes, then the wipe check (G05) | U |
| E03 | 2 | 3P: P1 reviving P3, P2 out; P1 and the bar's last tick land with P1's down | per G05 order; deterministic either way | U |
| E04 | 2 | Survive timer ends at progress 119/120 | abort, no charge; everyone returns at 50% | U |
| E05 | 2 | Hard-limit fail mid-channel | abort, no charge; out players return | U |
| E06 | 2,8 | Reviver's pad unplugged mid-channel; then reconnect; then "continue without" the reviver instead | frozen (client pause), progress unchanged on reconnect; leave → reviver stops counting, grace applies | U, M |
| E07 | 2,8 | Continue without the **downed** player mid-channel | marker gone; channel aborts; no charge | U |
| E08 | 2 | Pause at 60%, resume | 60% after READY; still needs a reviver | ✓ TP-pause E12 |
| E09 | 2 | Last charge spent on the tick another player goes down | new marker locked from creation | U |
| E10 | 2 | Revived player downed again right after invulnerability | new marker, needs another charge | U |
| E11 | 6 | Receiver's pad unplugged mid-handshake | expiry frozen with the sim; answer after reconnect works | U, M |
| E12 | 6,8 | Continue without the initiator / the receiver / an uninvolved third player of a pending gift or pool | cancel / cancel / unaffected | U |
| E13 | 3,8 | Continue without mid charge-buy confirm (incl. the initiator) | cancelled, holds released (G02) | U |
| E14 | 6 | Accept on the expiry tick | per G18 (answer wins); toast says what happened | U |
| E15 | 3,6 | Same tick: two players start a charge buy; two gifts race for one incoming slot | lower slot wins; other rejected with reason, hash same as a single command | U |
| E16 | 3 | Wallet changes during a pending buy (pickup, sell) | shares stay fixed (holds, G01) | U |
| E17 | 6 | Break hard cap with requests and a buy pending | all cancel; toasts in each involved panel | U |
| E18 | 2–8 | Replay: 4P run with revives, a locked marker, a buy, a gift, a pool, a pass, a leave | verifies bit-for-bit; 50-seed hashes equal across two runs | H |
| E19 | 4 | Proc overlay on vs off; `ExplainHits` on vs off | identical hashes | U |
| E20 | 2 | Marker under a telegraph decal, Lockdown live floor, gas | ring covered by telegraph, beacon visible | P |
| E21 | 2 | 4P, three markers at opposite corners | camera at the hard wall; per Q-157 | P, M |
| E22 | 2 | Charges at 0, P2 out, debug `set charges 1` mid-wave | marker unlocks; channel works (debug only) | U |
| E23 | 2 | Down in gas (environment damage) | marker created in gas slides to an open cell; stand-up invulnerability per G15 | U |
| E24 | 2,5 | Revive in the Warden breather; when Lockdown Meltdown starts | works; Meltdown has no requirement to latch | U |
| E25 | 2 | Escape: reviver exits mid-channel | stops counting (locked on the pad); grace applies | U |
| E26 | 2,5 | Lockdown: a door rises on the reviver's path mid-channel | push to its side; channel continues if centre stays inside | U |
| E27 | 3 | Pool at 0, charge bought in a break | next wave's markers unlocked | U |
| E28 | 3,8 | Leave changes k while the charge card is shown | price and shares update at once | U, S |
| E29 | 6,7 | Rates 0.15 / 0.3 at x = 100 (G08) | tax 15 / 30, never 16 / 31 | U |
| E30 | 4 | DoT tie on same-tick stacks from P1 and P2 | per G18 (lower slot) | U |
| E31 | 6,8 | Leave mid-vote with Exchange on the board at 2P | per G11 | U |

## Co-op and input matrix (pairwise selection)
Players × devices × event × state × timing. Pads: X = Xbox, PS, SW = Switch Pro, G = generic, Deck.
| ID | Iss. | P | Devices | Device event | Player state | Timing | Expected |
|---|---|---|---|---|---|---|---|
| M01 | 2 | 2 | X + PS | — | P2 out, P1 reviving | wave | channel completes; counter −1; chip "▲ P2 back" |
| M02 | 2 | 3 | KBM + 2 pads | unplug the reviver | being revived | wave | overlay; progress frozen; resumes on replug |
| M03 | 2 | 4 | X, PS, SW, G | two pads swapped | two out, one reviving | boss phase change | channels follow players, not devices; breather doesn't abort |
| M04 | 2 | 2 | Deck + X | Deck suspend | P2 out | wave | auto-pause; channel frozen; locked state kept |
| M05 | 2 | 3 | pads | — | out, 0 charges | wave end | marker locked; return at 50%; Q-157 camera |
| M06 | 2 | 4 | KBM + 3 pads | — | being revived | pause → resume | progress kept; READY 1 s; held RT ignored |
| M07 | 3 | 2 | KBM + X | — | alive | break (Special shop) | KBM starts buy, pad answers on the banner; split shown in both |
| M08 | 3 | 3 | PS + SW + G | unplug mid-shop | buy pending | break | expiry frozen; answers after replug |
| M09 | 3 | 4 | pads | — | 3 confirm, 1 readied | break end (all ready) | buy cancels, nothing paid |
| M10 | 3 | 3 | KBM + 2 pads | unplug, continue without | buy pending | break | cancel; initiator restarts at k = 2 |
| M11 | 3 | 1 | Deck | — | alive | break | one press, pays all (Q-150 for where) |
| M12 | 4 | 2 | X + PS | — | P1 out, DoT ticking | wave | credit to the out applier; overlay shows "applier out" |
| M13 | 4 | 4 | mixed pads | — | all up | boss phase change | four-way reaction credit by resolution order; breather blocks procs |
| M14 | 4 | 3 | KBM + 2 pads | hotplug a free pad | alive | wave | free pad does nothing; credit unaffected |
| M15 | 5 | 4 | pads | unplug during a boss | two out | Lockdown P3 | requirement latched; overlay; on resume need unchanged |
| M16 | 5 | 3 | KBM + 2 pads | — | two down | Lockdown all phases | last player completes |
| M17 | 5 | 4 | X, PS, SW, G | — | one being revived | Hold | in k at once; in A per G06 / Q-155 |
| M18 | 5 | 2 | Deck + G | — | P2 out | Escape | P1 exits → wave clears; no charge |
| M19 | 6 | 2 | KBM + X | — | alive | Exchange break | KBM gift (← → / wheel), pad accepts via ↑ banner |
| M20 | 6 | 3 | pads | unplug the receiver | gift pending | Exchange break | frozen; replug → answer |
| M21 | 6 | 4 | mixed + KBM | — | 3 incoming to P1 | Exchange break | "1 of 3"; oldest first; nudge banner yields |
| M22 | 6 | 2 | X + PS | — | gift pending, receiver readies | break end | ready doesn't answer; break end cancels |
| M23 | 7 | 3 | KBM + 2 pads | — | pool pending | vote board open | pool and vote independent; vote counts |
| M24 | 7 | 4 | pads | two pads swapped | pass pending | Exchange break | request follows the player, not the device |
| M25 | 7 | 2 | Deck + SW | unplug mid-shop | pass pending, receiver fills slot | Exchange break | confirm greyed with reason after replug |
| M26 | 8 | 3 | X + PS + G | unplug mid-wave | P3 alive | wave | overlay → continue without → READY; scaling at 3 |
| M27 | 8 | 4 | KBM + 3 pads | — | P4 connected, AFK | pause › PLAYERS | per Q-159; P4's own B cancels the countdown |
| M28 | 8 | 2 | X + PS | unplug during a boss | P2 out | boss | continue without P2 → P1 alone, card warns; no second wind |
| M29 | 8 | 3 | pads | unplug mid-shop | gift pending to P3 | break | continue without P3 → gift cancels, toast |
| M30 | 8 | 4 | mixed | — | P2 left earlier | vote | 3 voters; P2 row "left", never waited |
| M31 | 8 | 3 | KBM + 2 pads | focus loss (alt-tab) | — | PLAYERS countdown | countdown cancelled (pause G06) |

## Interaction charters
| Charter | Time box | Focus | Pass bar |
|---|---|---|---|
| **C1 Revive chaos** | 60 min | 4P on Lockdown and Warden: revives under fire (Q-151), dash in/out of the ring, overlapping markers, Bulwark tanking a channel, revive across doors, markers in gas, last charge races, a revive on the objective tick | no charge lost to a same-tick order; no stuck marker; nobody revived at 0 charges |
| **C2 Money and griefing** | 45 min | buy → pass → sell loops, holds to freeze a teammate's shopping, 3 incoming requests at once, pool with full slots, every expiry/hard-cap path, rates at range ends (G08) | team money is conserved minus tax/fee; no move beats a gift; any grief ends within 15 s or one press |
| **C3 Ownership chains** | 45 min | P1 Cryo + P2 Shock with drones, mines and zones; out and left appliers; DoT kills at wave end; on-kill economy and heal-drop stats; 4 players on one boss | overlay credit = sim credit; no self-effect while out; no `on-X` from a left owner |
| **C4 Leave the run** | 30 min | continue without from the overlay and PLAYERS at every phase (wave, break, vote, boss, Escape, mid-channel, mid-trade, the last unready); then RESTART / ABANDON | every pending thing cancels cleanly; the run ends only when G14 says; replays verify |

## Automation candidates
**Sim tests (xUnit), by name.**
| Iss. | Class | Tests |
|---|---|---|
| 2 | `MarkerReviveTests` | `Channel_CompletesAfterChannelTicks_AndSpendsOneChargeOnCompletion` · `TwoRevivers_FillAtGroupSpeed_ThreeDontAddMore` · `LandedHit_PausesTheChannel_DodgedHitDoesnt` (Q-151) · `EmptyRing_HoldsForGrace_ThenResets` (Q-151) · `NoCharges_LocksTheMarker_ReturnAtWaveEnd` · `LastCharge_StopsOtherChannels` · `SameTick_ObjectiveAbortsTheChannel_NoCharge` · `SameTick_ChannelBeatsTheWipe` · `WaveEnd_MidChannel_SpendsNothing` · `Marker_SlidesOffHazards_KeepsProgress` · `OverlappingRings_ChannelTheNearest` · `ExitedOutLeftAndSoloDown_NeverChannel` · `RevivedPlayer_GetsHalfHpInvulnAndWakesSummons` · `AtTwoToFourPlayers_EveryoneOut_IsAWipe` |
| 3 | `ChargeBuyTests` | `Price_MatchesTheFormula_ExactHalfUp` (vectors 25) · `Split_EvenWithRemainderInSlotOrder` · `Shortfall_ReSplitsUntilCovered` · `Holds_BlockSpending` · `Decline_Cancel_Expiry_BreakEnd_Leave_PayNothing` · `Ready_NeverAnswersOrBlocks` · `MaxPerBreak` (G10) · `Solo_OnePress` |
| 4 | `CoopCreditTests` | `Reaction_CreditsTheTrigger_ScalesWithTheirStats` · `AllyFirst_TrueIfAnyConsumedStackIsSomeoneElses` · `SummonZoneAuraTrigger_CreditsTheOwner` · `DotKill_MostDamageThenNewest` · `OutOwner_FiresOutwardOnly` · `LeftOwner_CreditsDropsNoTriggers` · `EnvironmentKills_HaveNoCredit` · `ProcLog_NeverChangesTheHash` |
| 5 | `AdaptiveRequirementTests` | `[Theory]` over every Biome 1 row × A = 4/3/2/1: `Requirement_IsMinOfRequiredAndUp` · `Drop_RecomputesAndMayComplete` · `Revive_LatchesUntilNextCycle` · `DownedBody_NeverCounts` · `NScaledNumbers_NeverMove` · `Timers_NeverShorten` |
| 6–7 | `ExchangeTests` | `Gift_ReceiverGetsXMinusTax` · `Gift_BlockedBelowMinOrAboveFree` · `Request_EndsWithNothingMoved` (decline, cancel, expiry, break end, leave) · `Queues_OneOutThreeIn` · `Pool_ContributorsPayShareAndTax_InitiatorUntaxed` · `Pool_OneDeclineCancelsAll` · `Pass_FeeIsAtLeastTax` · `Pass_MovesTierLevelFeed_DropsFill` · `Pass_BlockedOnFullSlotsRestrictionLastWeapon` · `Confirm_RecheckedAtAccept` · `PassNeverBeatsGift` (property) · `Tax_IsExactForEveryRateStep` (G08 property) |
| 8 | `ContinueWithoutTests` | `Leave_AppliesNextTick_AndIsReplayed` · `Leave_KeepsScaling_FreezesWallet` · `Leave_VotesConditionsAndAExcludeThem` · `Leave_WipeCountsPlayersStillIn` · `Leave_CancelsPendingTradesAndBuys` · `Leave_DespawnsSummons_PersistsDeployables_NoTriggers` · `Leave_LastUnreadyEndsTheBreak` (G14) |

**Bot-harness assertions** (`CoopHarnessTests`, `evolve-runner run --run run/biome-1 --players 2..4 --profile novice|human-normal`). Already: run reaches its end; downs by slot sum to downs; revives ≤ downs; revives == charges spent; wipe ⇒ failed; solo second wind = 1 revive.
| ID | After | Add |
|---|---|---|
| H2 | Issue 2 | over 10 seeds, 2P+ **revives > 0**; `ChargesLeft == start + bought − spent`; `ChargesSpent ≤ start + bought`; no revive at 0 charges; new fields `ChannelsStarted`, `ChannelsAborted` (wave end / objective) with `revives ≤ started`; 1P rows unchanged |
| H3 | Issue 3 | with a bot buy policy, `ChargesBought > 0` at Special shop / Exchange breaks only (Q-150); Σ wallet drops per buy == price; no wallet < 0; bought ≤ `maxPerBreak` × eligible breaks. Note: `bought` counts any pool rise today (debug, future bonuses); count purchase events instead |
| H4 | Issue 4 | Σ kills credited per slot == kills − no-credit kills; proc overlay on: same final hash |
| H5 | Issue 5 | `--force-out <slot>@<wave>` for 1–3 slots at 4P: every wave and both bosses finish (no stall, the hard limit never hit by a requirement); N-scaled boss HP equal across force-out runs |
| H6 | Issues 6–7 | bot trade policy: Σ team money conserved minus Σ tax + fees; no move by a left slot; trades > 0 at Exchange breaks at 2P+ |
| H8 | Issue 8 | `--leave <slot>@<tick>`: run completes; left slot's wallet and downs constant after the leave; `Wiped` computed over players still in; replay of the run verifies |
| H9 | Issue 9 | per-player-count curves (levels and ◎ per player per wave, charge use, wipe rate) into `docs/balance/` |

**Data lints (V):** `passFeeRate ≥ taxRate × sellFraction`; revive numbers > 0, `groupSpeed ≥ 1`, `hitPauseSeconds ≤ channelSeconds`; `teamPriceMult` has 4 entries, non-decreasing; every `sellsReviveCharge` row exists; `requestSeconds`, `confirmSeconds` within ranges; rates stored as integer per-mille (G08).
**Self-test / screenshots (S, P):** marker states, counter, corner panel, charge-buy modal and banner, TRADE tab and composers, PLAYERS page and confirm card, LEFT panels; × 2P/3P/4P × 100/130% text in the fit probe (banner × request kind per §22.5).

## Debug tooling needed
| Tool | For | Cases |
|---|---|---|
| Console `force out <slot>`, `set charges <n>`, `revive <slot>` (Issue 2) | revive cases without dying | 07–09, E22 |
| Console `leave <slot>`; `trade gift\|pool\|pass …`, `trade answer <slot> yes\|no`, `chargebuy start\|answer` | Exchange and leave without UI | 55–80 |
| Runner `--force-out <slot>@<wave>[:<tick>]`, `--leave <slot>@<tick>`, `--fake-disconnect <slot>@<tick>` | H5, H8, E06 | 46–54, 72–85 |
| Runner bot policies `--buy-charges`, `--trade` | H3, H6 | 20, 24–31, 55–71 |
| Runner `--force-branch exchange\|special-shop` at a given wave (extend `--force-branch`) | reach the right break | 24, 55 |
| `overlay procs [Pn]` (Issue 4) + an event dump to file for tests | credit oracle | 35–45 |
| F3 rows: A per tick, latched need per mechanic, channel progress / paused / grace per marker, holds per wallet | read what the sim decided | 05, 06, 23, 46–53, 28 |

## Regression: co-op features that already exist (re-check at 1–4P)
| ID | Feature | Check | P | Verify |
|---|---|---|---|---|
| TP-m5-R01 | Join at select | 1–4 devices join; a 5th refused; pad + KBM both pressed in a menu join (BUG-0007); mouse in select (BUG-0009 known) | 1–4 | ✓ `AFifthJoin_IsRefusedWithANotice`, `FifthDevice_CannotJoin`; M |
| TP-m5-R02 | Player count locked | count locked at run start; a leave keeps it | 1–4 | ✓ `PlayerCount_LocksAtRunStart` + 73 |
| TP-m5-R03 | Per-kill XP / currency scaling | every player gets ÷ spawnMult(n) XP; currency × n ÷ spawnMult(n), fraction carries | 1–4 | ✓ `Kill_GivesEveryPlayerScaledXp`, `Kill_DropsScaledCurrency_AndTheFractionCarries` |
| TP-m5-R04 | Nearest pickup, pull-in split | nearest player only; even split, remainder in slot order | 2–4 | ✓ `Pickup_GoesToTheNearestPlayer_WhoTouchesIt` + 79 |
| TP-m5-R05 | Simultaneous break panels | 4 panels shop, pick, fuse at once; no shared focus leak | 2–4 | ✓ `Bots_TakePicks…`; S, M |
| TP-m5-R06 | Nudge | counts down, never forces the last player (BUG-0003) | 2–4 | ✓ `Nudge_CountsDown_ButNeverForcesTheLastPlayer` |
| TP-m5-R07 | Branch vote | majority, ties random, default, grace ends when all voted | 2–4 | ✓ `ChoicePointTests`, `TheGrace_EndsAsSoonAsEveryoneHasVoted` |
| TP-m5-R08 | Disconnect pause | full overlay (BUG-0010), sim + presentation frozen, replug resumes | 1–4 | ✓ TP-pause-07; M |
| TP-m5-R09 | Identity | colours + shapes on panels, rings, markers, banners; colour-blind lint | 1–4 | ✓ `ShippedPalette_PassesTheColourBlindLint`, `ShippedRules_UseTheDecidedShape`; P |
| TP-m5-R10 | Team charge pool | 1/2/3/4 + difficulty bonus | 1–4 | ✓ `RevivePool_AddsTheBonus` |
| TP-m5-R11 | Solo second wind | spend on return; objective tick keeps the charge (BUG-0006); second death ends the run | 1 | ✓ `SecondWindTests`, `SameTick_TheObjectiveBeatsTheWipe` |
| TP-m5-R12 | Boss HP / budget by count | boss HP and add budget scale by N, and by difficulty on top | 1–4 | ✓ `BossHp_ScalesByThePlayerCount`, `Budget_ScalesByPlayerCount` |

## Pause checks deferred from pause Issue 8 (run in the Issue 10 couch session)
| ID | From | Check | Pass |
|---|---|---|---|
| TP-m5-P01 | TP-pause-08, M06 | close the pause with RESUME, B and Start mid-wave at 2–4P | "READY" 1 s, sim held; first frame ≤ 1 tick; nobody takes a hit they blame on resuming (Q-131) |
| TP-m5-P02 | TP-pause-10, E19 | hold RT and LT through pause and resume; close the pause over a shop card | no shot or dash until re-pressed; the closing press never buys or closes a modal |
| TP-m5-P03 | TP-pause-24, 31 | ABANDON and RESTART: hold A 0.5 s; tap twice inside 0.3–1.5 s; one tap and wait | hold and double tap act; a single tap resets |
| TP-m5-P04 | TP-pause-25, 32 | 2P+: P1 holds ABANDON / RESTART, P2 / P3 press B in the 2 s countdown | any B cancels, still paused; other inputs locked |
| TP-m5-P05 | TP-pause-23, E18 | B on the confirm card; tap once, resume, reopen, tap once | back to the root; never a double tap across a close |
| TP-m5-P06 | E06, E08, M09 | pull a pad while paused, in READY, and during the countdown | overlay on top; countdown cancelled; back to paused on replug |

## Issue 10 couch-playtest script (2–4P, ~30–45 min, exported build)
| Step | Min | Do | Watch for (note the case ID) |
|---|---|---|---|
| 0 | 3 | Export passes `--selftest`. Join with mixed pads (+ KBM if 4P); Normal | R01, R09 |
| 1 | 8 | W1–W2: someone goes down on purpose; revive on the marker; try a hit mid-channel and stepping out (Q-151) | 02, 05, 06, 18; does the arc read? |
| 2 | 3 | Break: everyone shops at once; one player readies last; P1 pauses, then P2 resumes | R05, R06, P01, P02 |
| 3 | 6 | W3–W4 (Hold): spend charges to 0; let a player stay out to wave end; Q-157 camera | 07, 19, 52 |
| 4 | 5 | Vote Special shop (or `--force-branch`): buy a charge with one short wallet; one player says no first | 24–31, R07 |
| 5 | 6 | Vote Exchange: gift, pool a buy, pass a weapon; let one request expire | 55–67 |
| 6 | 3 | Pause: ABANDON hold + B cancel from another player; RESTART double tap then B | P03–P05 |
| 7 | 6 | Lockdown AI: two players go down, the rest finish phases; revive across doors | 16, 46, 54 |
| 8 | 4 | Pull a pad mid-wave → continue without; one vote with the rest; finish to results | 72–85, P06 |
| 9 | 3 | Debrief: per player, "what did a teammate do that helped you?", "anything you couldn't read?" | → `/playtest-debrief` |

## Regression additions
Add to `regression.md` when each issue ships.
| ID | Area | Check | Automated? |
|---|---|---|---|
| TP-m5-02/09, E01/E02 | Revives | charge on completion; same-tick objective and wipe | `MarkerReviveTests` |
| H2 | Revives | 2P+ bot revives > 0; revives == charges spent | `CoopHarnessTests` |
| TP-m5-25–27 | Charge buy | price vectors, split, shortfall | `ChargeBuyTests` |
| TP-m5-35–39 | Credit | reaction, DoT, out owner | `CoopCreditTests` |
| TP-m5-46–50 | Adaptive | min(required, A) per row; N numbers fixed | `AdaptiveRequirementTests` |
| TP-m5-55–57, 62–69, E29 | Exchange | tax, pool, pass, fee ≥ tax, exact rounding | `ExchangeTests` + lint |
| TP-m5-72–80, 83 | Leave | scaling, votes, wipe, cancels, replay | `ContinueWithoutTests`, H8 |
| E18 | Replay | 4P run with every M5 command verifies | runner verify |
| M02, M08, M20, M26 | Input | unplug mid-channel, mid-buy, mid-handshake, continue without | manual |
