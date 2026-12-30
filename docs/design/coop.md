# Co-op

Status: Draft (direction decided 2026-11-03). **"Heal pickups" and the starting-picks row: Proposed 2026-11-13** (Q-108, Q-110). **M5 sections ("Revives at 2P+", "Buying revive charges", "Credit details", "Sharing and trading", "Continue without Pn") and the revive, buying and pull-in rows: Proposed 2026-11-17 (M5 Issue 1)**. **"Cross-player combos" readout and 1–4P rows: Approved (user, 2026-12-10) (N1 elements pass 1)** · Owner: systems-designer · Last updated: 2026-11-24

## Direction (decided)
- **Medium depth.** Each player mostly plays their own build, plus a solid set of ally-affecting effects for players who want them. The game works fully solo.
- **All four interaction types:** proximity bonuses, support and healing, cross-player combos, sharing and trading.
- 1–4 local players on one shared screen; one team difficulty (`difficulty.md`). The camera has a hard wall at max zoom-out: nobody leaves the frame (Q-059).

## Shared systems (decided)
| System | Rule | 1P | 2–4P |
|---|---|---|---|
| Player count | **Locked at run start**; an unplug pauses until the pad reconnects; scaling uses the run count (Q-053) | — | same |
| XP | Every player gets each kill's XP; XP per kill scales by player count (Q-052) | full | ÷ spawnMult(n) (proposal) |
| Currency | Per player; whoever touches it. Currency per kill scales so per-player income stays flat (Q-052) | full | × n ÷ spawnMult(n) (proposal) |
| Pickup range | Pulls a drop only toward the **nearest** player, so a big magnet never steals a teammate's currency | — | same |
| Wave-end pull-in | Uncollected currency is pulled in and **split evenly** among all players **still in** (out players included; "continue without" players excluded). Remainder: 1 each in slot order (as built). *Proposed 2026-11-17 (M5 Issue 1)* | all to you | even split |
| Shared pickups | **Heals** (rare drops; heal every up player near the pickup; full rules below, Q-108); rerolls (one free reroll token each, proposal) | the collector only | everyone up within the radius |
| Starting picks (Q-110) | Each player picks an implant, then a serum, in the prep break before W1 (`progression.md` §2.1); 1 free reroll token each | your picks | simultaneous, per player |
| Revives | Run-wide team pool (1/2/3/4, Q-061); **stand on the marker** to channel (Q-055); otherwise back at wave end at 50% HP. Full rules: "Revives at 2P+" *(Proposed 2026-11-17, M5 Issue 1)* | **automatic second wind** (Q-054) | channel |
| Buying charges | Cost **split evenly across all wallets** (Q-054): any player starts it; every other player confirms in their own panel; anyone can decline. A player short of their share pays what they have; the rest is split among the others (decided, Q-065). Full rules: "Buying revive charges" *(Proposed 2026-11-17, M5 Issue 1)* | you pay all | split |
| Choice points | Vote in the break panel; ties random | your pick | majority |
| Shop | Everyone shops at once in their own panel | — | same |

## Heal pickups (Proposed 2026-11-13; decided direction Q-108, Q-028)
Rare in-wave drops that heal everyone near them. Shared on purpose: grabbing one is a team moment, not a race. Numbers are proposals (data: `progression.json` `healPickups`); balance-analyst and difficulty-designer tune.

| Topic | Rule (proposal; range) |
|---|---|
| **Who drops them** | Any enemy death that drops currency rolls once (same deaths as currency: no drops from wave-end despawns, environment kills (gas, live floor), objective targets, Hunt-target escapes). Normal enemy **1.2%** (0.8–2%), elite **20%** (15–30%) per death |
| **Drop chance** | `base × (1 + killer's stat/heal-drop-chance) × chanceMultiplier[n] × difficulty`, clamped to **≤ 50%**. Killer = the kill-credit owner (`interactions.md` §5.7: DoT and summon kills count for their owner); no credited player = stat 0 |
| **Player count** | `chanceMultiplier` **[1.0, 0.93, 0.91, 0.9]** for 1–4P = the shared-pickup row (1.0 / 1.3 / 1.6 / 1.9 per wave, `difficulty.md`) ÷ spawnMult (1.0 / 1.4 / 1.75 / 2.1; was 0.81 / 0.76 / 0.73 ÷ 1.6 / 2.1 / 2.6 before 2026-12-04). One heal hits several players, so less than linear |
| **Caps** | **Per wave** `maxPerWave` **[2, 3, 3, 4]** for 1–4P (counts drops, collected or not); **on the floor** `maxOnFloor` **3**. A roll past a cap drops nothing (nothing is absorbed or saved) |
| **Difficulty** | One multiplier on the chance and on `maxPerWave` (rounded, min 1), read from the difficulty row once the difficulty registry exists (difficulty-designer). Proposal Easy 1.3 / Normal 1.0 / Hard 0.7 ("fewer heal drops", `difficulty.md`). Until then: 1.0 |
| **Where** | At the death point; if that's inside a hazard, a sealed Escape area or a closed door cell, at the nearest open cell. It **stays put**: no magnet drift (it's a place to go, not a stream like currency). No lifetime inside a wave |
| **Collect** | An **up** player touches it: `collectRadius` 0.9 u × (1 + their `stat/pickup-range`) (Magnet Glove's assumption). It is collected **only if at least one up player within the heal radius is below max HP**; otherwise it stays on the floor, so a full-HP teammate never wastes it |
| **Heal** | Every **up** player within **5 u** (4–6) of the pickup heals **15%** (10–20%) of **their own** max HP × (1 + **their own** `stat/heal-pickup-power`), clamped to 40% of max HP per pickup. Not `effect:support`: no Support power, no Taunt-style no-stack rule (it's one pickup, one heal) |
| **Never** | Out players (only a revive brings them back), a solo player in the second-wind down, exited Escape players: can't collect, aren't healed. Never revives |
| **Wave end** | Uncollected heals vanish with no effect (no pull-in; the 25% wave-end heal covers it) |
| **1P** | The collector is the only one healed; caps 2 per wave |
| **2–4P** | Everyone up inside 5 u heals from one pickup, so grouping up for a heal is a real choice (pillar: proximity). Caps 3 / 3 / 4 |
| **Camera** | No camera effect. A heal off-screen can be reached (the camera follows); the hard wall still applies |
| **Readability** | A shape and colour that no player colour, currency or enemy uses (art-director, ui-ux). TBD (audio): a team-audible pickup sound |

**Stats for later items and picks** (registered now, not in the stat-pick pool for M3): `stat/heal-drop-chance` (your kills drop heals more often) and `stat/heal-pickup-power` (heal pickups heal you more). Luck adds to it: +5% per point of the killer's Luck (2026-12-23, `progression.json` `healPickups.luckPerPoint`; characters.md says Luck affects drops).

## Revives at 2P+ (Proposed 2026-11-17, M5 Issue 1)
Builds on `combat-and-controls.md` "Revive" (combat owns feel) and `core-loop.md` "Going down and reviving". Where those two disagreed (damage, leaving the ring, i-frames), this table is the build rule (Q-151 decided (c), 2026-11-17). New data block **`combat.json` `revive`** (all new fields). Frames at 60 ticks/s.

**Numbers** (proposal; range; data)
| Number | Proposal (range) | Data home |
|---|---|---|
| Revive radius (body centre inside) | **1.5 u** (1.2–2.0) | `combat.json` `revive.radius` (new) |
| Channel time, 1 reviver | **2.0 s** = 120 ticks (1.5–3.0) | `revive.channelSeconds` (new) |
| One player's own revive speed (Q-236, 2026-12-30) | × (1 + `stat/revive-speed`), the fastest reviver in the ring; Triage +100% | `registries/stats.json` |
| Speed with 2+ revivers (no further gain) | **×1.5** → 80 ticks (1.0–1.5) | `revive.groupSpeed` (new) |
| Pause per damage taken by a reviver (Q-151) | **0.5 s** (0–0.5) | `revive.hitPauseSeconds` (new) |
| Grace with nobody in the ring before progress resets (Q-151) | **1.0 s** (0–1.5) | `revive.leaveGraceSeconds` (new) |
| Return HP | **50%** of max (35–60%; difficulty's returner check) | `revive.hpFraction` (new) |
| Invulnerability after the revive | **1.5 s** = 90 ticks (1.0–2.0); full, same kind as the built second wind | `revive.invulnSeconds` (new) |
| Wave-end return (no revive) | 50% (existing) | `runs/<run>.json` `returnHpFraction` (existing) |
| Start pool | 1/2/3/4 (+ difficulty bonus) (existing) | `combat.json` `reviveCharges` (existing) |

**Rules**
| Topic | Rule |
|---|---|
| **Marker** | Created the tick a player goes out (2P+ only), at their position; the body doesn't drift. Not an entity: no HP, never targeted, blocks nothing, enemies and their attacks ignore it. Draws above hazard floors (`levels-and-bosses.md` layer order); the camera frames it (combat) |
| **Marker on bad ground** | Created or later covered by a hazard floor, gas, a sealing Escape cell or a closed Lockdown door cell → slides to the nearest safe walkable cell; **progress kept**. Doors across the reviver's path: `levels-and-bosses.md` "Revive across doors" |
| **Who channels** | Any player who is **up** (not out, not in a second-wind down, not exited, not left) with their body centre inside the radius. No button, free movement and firing inside the ring. Dashing counts by position (a dash ending inside still counts) |
| **Progress** | Rises every tick at least one reviver is inside: 1/channelTicks, ×`groupSpeed` with 2+. Several revivers share one progress bar and one charge |
| **Damage on a reviver** (Q-151) | Any damage instance that lands (≥ 1 after §5.10; dodged and i-framed hits don't) freezes progress for `hitPauseSeconds` (restarts on each hit; doesn't stack). Nothing is lost |
| **Nobody inside** (Q-151) | Progress holds for `leaveGraceSeconds`, then resets to 0. A reviver who goes out stops counting at once |
| **Overlapping rings** | A reviver channels **one** marker: the nearest centre, ties to the lower slot. Two markers can still progress at once with two revivers |
| **Charge** | Spent on **completion** only. Nothing is reserved at start. Two channels completing on one tick resolve in slot order; when the pool hits 0, other channels stop and reset |
| **0 charges** | Marker shows it (crossed ⚕, ui-ux); standing on it does nothing; the player returns at wave end |
| **On completion** | Up at `hpFraction` on the marker's cell, `invulnSeconds` of invulnerability, dash ready, weapons fire at once, heat 0, auras resume, dormant summons wake at their side. **No push-out pulse in M5** (as the built second wind; the pulse stays on file in `interactions.md` §11.10). Requirement counts (A) rise that tick (Q-060; bosses at the next mechanic cycle) |
| **Same tick as the objective** | Wave succeeds; the channel aborts, **no charge spent** (back at wave-end step 3, like the second wind, BUG-0006) |
| **Same tick as a wipe** | A channel that reaches full on the tick its last reviver went out **completes** (ties go to the players), then the wipe check runs |
| **Wave ends mid-channel** | Aborts, no charge spent; everyone out returns at wave end at `returnHpFraction` |
| **Wipe** | Everyone still in is out (markers and channels don't count as up) = run over (`core-loop.md` same-tick order) |
| **Escape** | Exited players are locked on the pad, so they can't channel. Out players come along when every up player has exited |
| **Hold** | A reviver inside a Hold zone charges it; markers never do (§11.4) |
| **Boss waves** | Works in every phase, the breather included. Downed bodies never count for plates or zones (Q-060) |
| **Pause** | Freezes the channel with every other sim clock (`interactions.md` §14) |
| **1P** | Unchanged: automatic second wind, no marker (`interactions.md` §11.10) |
| **2–4P** | As above; 2P has only one possible reviver, so a 2P "both out" is always a wipe |

## Buying revive charges (Proposed 2026-11-17, M5 Issue 1; Q-038, Q-054, Q-065)
**Where (decided Q-150, 2026-11-17):** as a team card in **Special shop breaks only** (not the Exchange), via a new branch-reward row field **`sellsReviveCharge`** (`branch-rewards.json`, new), so a new break kind opts in with data.

**Numbers** (new block **`shop.json` `reviveCharge`**)
| Number | Proposal (range) | Data home |
|---|---|---|
| Base price | **1.5×** a T3 weapon's price at this wave, inflation included (1.0–2.0×). W4: 90 × 1.21 × 1.5 ≈ 163 | `reviveCharge.t3PriceMult` (new) |
| Team multiplier by **paying players** (players still in) | **1.0 / 1.6 / 2.1 / 2.6** (`difficulty.md` row; share ≈ 1.0 / 0.8 / 0.7 / 0.65) | `reviveCharge.teamPriceMult` (new) |
| Rise per charge already bought this run | **+25%** of base each (0–50%) | `reviveCharge.risePerBuy` (new) |
| Max per break | **1** (1–2). No run cap (the rise is the limit) | `reviveCharge.maxPerBreak` (new) |
| Confirm window | **15 s** = 900 ticks (10–20) | `reviveCharge.confirmSeconds` (new) |
| Ascension "Costly Lives" | ×2 on the final price (existing rule) | ascension row (`difficulty.md`) |

Price = `round(t3Price(w) × t3PriceMult × teamPriceMult[k] × (1 + risePerBuy × bought))`, k = paying players.

**Flow**
| Step | Rule |
|---|---|
| **Start** | Any player presses Buy on the card. Blocked (greyed) if the team's total free money < price, a purchase is already pending, or `maxPerBreak` is reached |
| **Split** | Even share `floor(price / k)`; remainder 1 each in slot order (the pull-in rule). A player whose free money < share pays all of it; the gap is re-split the same way among the others, repeated until covered. Shown in every panel |
| **Hold** | At start, every payer's share is **held** (can't be spent; shown as held) |
| **Confirm** | Every other player still in gets a one-button confirm / decline in their own panel. The initiator counts as confirmed |
| **Done** | Last confirm: shares are paid, +1 charge to the pool at once |
| **Cancel** (nothing paid, holds released) | Anyone declines; the initiator cancels; `confirmSeconds` pass; the break ends (everyone ready or the hard cap); **any player leaves** ("continue without", even mid-confirm; the initiator may start again with the new split) |
| **Ready** | Readying doesn't confirm, decline or block. A pending purchase never delays the wave |
| **1P** | One press, pays all, no prompt (Special shops sell it in solo too: a bought charge is another second wind, Q-150) |

## Ownership and credit
- **Kill credit:** the player whose hit (or reaction trigger) dealt the killing damage. DoT and lingering patches credit the player who applied them, even if that player is out (`interactions.md` §5.7).
- **Reactions:** credit and `trigger:on-reaction` go to the **triggering** player; reaction damage scales with the triggering player's stats. Bonuses like "an ally applied the first element" check the owners of the consumed stacks.
- **Statuses** stack per element per enemy with a per-stack owner, so teammates never overwrite each other's DoT.
- **Player out:** their summons act for a **5 s grace period**, then go **dormant** and return with them (one rule for all summon sources, incl. Swarm Host and Hive Spine). Auras stop at once. Applied DoT keeps ticking for them.

### Credit details (Proposed 2026-11-17, M5 Issue 1; built in Issue 4)
Same rule as `interactions.md` §5.7 and §4.2 (checked: they match); the cases the build needs:
| Case | Credit and trigger |
|---|---|
| **Killing instance** | The first damage instance, in resolution order, that takes HP to ≤ 0 |
| **Reaction kill** | The triggering player. The reaction's damage = fraction × the triggering hit after step 4, with that player's `stat/reaction-damage` |
| **Trigger is a summon, deployable, zone tick or aura tick** | The thing's owner is the triggering player: credit, `on-reaction`, `on-kill`, and the reaction scales from that hit (summons and deployables: owner's live stats, §5.6) |
| **DoT kill** | Owner of the stacks that dealt most in the killing tick; ties to the newest stack (§5.7) |
| **Owner out** | Credit still goes to them. Their `on-X` effects still fire **outward** (damage, statuses); effects on **themselves** (heals, self-buffs, currency) do nothing while out |
| **Owner left** ("continue without") | See "Continue without Pn": credit counts for drops and quotas, their `on-X` effects never fire |
| **"An ally applied the first element"** | True if **any** consumed stack of the status already on the target has an owner ≠ the triggering player. Nothing in content reads it yet (TBD balance if a mutation makes "any" too cheap at 4P) |
| **No credit** | Environment kills (gas, live floor), objective targets, passive hazards, marks and Brittle (no credit, `interactions.md` §11) |
| **Payloads** | `on-kill` and `on-reaction` payloads and the proc-chain log fields: `interactions.md` §15.2 |

## Out before revives exist (Proposed, G20; builds before M5)
Revives land in M5 and solo second wind in M3, but M1–M4 already run 2–4 slots (bots fill the rest). Those builds use **Q-011 without the revive**, so nothing new is invented and M5 only adds the marker:
| Topic | Rule (1–4 slots) |
|---|---|
| At 0 HP | Out: spectates, input does nothing (move, aim, fire, dash, pause still works), never a target; enemies re-pick at once. Summons 5 s grace then dormant; auras stop; their DoTs, zones and deployables keep working and crediting |
| Coming back | At wave end, at 50% max HP (core-loop step 3) |
| Everyone out | Run over (same-tick order: `core-loop.md`). Solo before M3: 0 HP = run over |
| Camera | Frames alive players only (no marker before M5) |
| Scaling | Run count, unchanged when a slot is out (Q-053) |
| Single-wave builds (M1) | A wave that succeeds with players out counts as a success; the bot runner reports each out slot and its death frame |

Plan scope (game-director check): no plan change needed; Issues 3 and 22 tests can assert these rules with bots. M5 Issue 3 adds the marker and charges on top.

*From M5 (Proposed 2026-11-17):* "Revives at 2P+" adds the marker on top; this table stays the rule for an out player who isn't revived. Camera: alive players **plus markers**.

## Interaction types
### 1. Proximity
Being close or far apart should be a real choice, not a constant "stack up".
| Effect idea | Rewards | Stacking |
|---|---|---|
| **Link beam** between two players damages enemies crossing it | spreading out at the right distance | one beam per player pair |
| **Shared shield** when within range of an ally | staying close | `effect:support`: same source type doesn't stack |
| **Pack bonus:** +X% stat per ally within range | grouping | counts allies (max 3); a self-buff, so the no-stack rule doesn't apply; two pack effects of the same type on one player don't stack |
| **Lone wolf:** +X% when no ally is near | splitting up (Hold/Lockdown) | solo: always on, so tune for solo first |

### 2. Support and healing
- Heals, shields and buffs on allies scale with **Support power** (`characters.md`).
- Sources: support weapons (healing beam, buff drones), mutations, character rules.
- **Solo fallback:** every support effect has a self-version or a reduced solo effect (proposal: 50% on self); Support power also scales self-heals at half rate.
- `effect:support` buffs from the same source type don't stack across players; the strongest applies.

### 3. Cross-player combos
- Built on **elements and reactions** (`interactions.md` §4). One player applies an element, another's hit triggers the reaction (P1 applies Cryo, P2's Shock hit **Shatters**).
- The reaction cooldown is per target **per reaction type**, shared across players (0.5 s, proposal): it limits frequency without blocking who triggers.
- **Shared-debuff guard:** with 4 players on one enemy, armor shred can't take armor below 0, vulnerability caps at +60%, and the same debuff from several players doesn't stack (`interactions.md` §5.5).

**Elements pass 1 (Approved (user, 2026-12-10); full rules `interactions.md` §16)**
- **See the combo:** a reaction that uses an ally's stacks shows the contributors' colour pips on the name popup ("SHATTER ●●", outlined in the trigger's colour) and adds a short combo cue. Presentation only; credit stays with the triggering player.
- **Statuses carry no owner colour:** one look per element, whoever applied it, so 4P stays readable.
- **Toxic is a team element:** corrode **Weaken** (+3% damage taken per stack, ≤ +15%) helps every player's hits, inside the +60% pool.
- **Help text fix:** reactions across players already work; the Help line saying otherwise is corrected.

| | 1P | 2P | 3–4P |
|---|---|---|---|
| Route to a reaction | your own two sources (two element weapons, a fill, a dual-element Evolved); shop affinity favours a second element while you hold one | + a partner's element (main route) | same |
| Readout load | low | combo pips appear | spark throttle and popup merge carry it (`interactions.md` §16.3–16.4) |
| Reaction rate | your two sources | 0.5 s per type per target, shared | same: more players means more types, not more of one |
| Hints | per player, once per profile | own panel, never pauses | same |

### 4. Sharing and trading (decided: only at the Exchange, with a cost; Q-044. Detail Proposed 2026-11-17, M5 Issue 1; built in Issues 6–7)
Only in the break after an Exchange branch (the shop is normal otherwise). **Hidden in solo** and whenever fewer than 2 players are still in (`branch-condition/min-active-players`, counts players still in). Breaks have no out players (everyone returned at wave end).

| Action | Rule |
|---|---|
| **Gift currency** | Sender picks amount X; X leaves their wallet, the receiver gets **X − tax(X)** |
| **Pool for a buy** | Contributors pay **share + tax(share)**; the share lands on the price in full; the initiator pays the rest untaxed; the item goes to the initiator |
| **Pass a weapon** | The weapon moves; the **sender** pays the pass fee |
| **Team upgrades** | Rare shop offers that buff everyone (bought by one player). Not in M5 |

**Numbers** (new block **`shop.json` `exchange`**)
| Number | Proposal (range) | Data home |
|---|---|---|
| Tax rate; `tax(x) = ceil(taxRate × x)` (so any taxed move costs ≥ 1) | **20%** (10–30%) | `exchange.taxRate` (new) |
| Minimum gift or pool share | **5** (1–10) | `exchange.minAmount` (new) |
| Pass fee: `max(ceil(passFeeRate × price), ceil(taxRate × sellValue))`, price = the weapon's current shop price at its tier (Evolved: T(level+1), as selling) | **20%** of price (10–30%) | `exchange.passFeeRate` (new) |
| Request expiry | **15 s** = 900 ticks (10–20) | `exchange.requestSeconds` (new) |
| Pending requests per player | **1 outgoing, 3 incoming** (ui-ux §5.12) | `exchange.maxOutgoing`, `exchange.maxIncoming` (new) |

**Fee ≥ tax guard** (why the floor): passing an owned weapon instead of "sell it, then gift" moves `sellValue − fee` instead of `sellValue × (1 − taxRate)`. So `fee ≥ taxRate × sellValue` keeps the pass from ever beating a gift; buying a weapon only to pass it costs its full price and never beats a gift either. **Lint:** `passFeeRate ≥ taxRate × sellFraction` (today 0.20 ≥ 0.08), so the floor is a safety net, not the usual price.

**Exchange handshake** (all three actions)
1. The **initiator** picks the action, the amount or weapon or card, and the receiver(s) in their own panel; the panel shows the tax or fee and what the receiver gets.
2. **Hold:** on send, the initiator's money (amount, own part, or fee) and any weapon or card involved are **held**: held money can't be spent, a held weapon can't be sold, fused or fed, a held card behaves as locked.
3. Each **receiver** gets a prompt in **their own panel**: confirm or decline (one button each).
4. **Blocked** (greyed before sending): a receiver who left; amount < `minAmount` or > free money; a pass the receiver can't equip (character restriction, `interactions.md` §5.2) or with no free slot (no auto-sell); the initiator's last weapon (assumption: same as selling); a full outgoing or incoming queue.
5. **Re-checked at confirm:** if it's no longer valid (the receiver filled their last slot), confirm is greyed with the reason; they can free a slot and then confirm.
6. **Ends with nothing moved, holds released:** a decline, the initiator cancels, `requestSeconds` pass, the break ends (everyone ready or the hard cap), or the initiator or a receiver leaves. Readying never confirms, declines or blocks, and a pending request never delays the wave (ready players can still answer, core-loop G05).
7. **Atomic:** on the last confirm everything moves in one break command (logged and replayed).

**Pool for a buy** (detail)
| Topic | Rule |
|---|---|
| **Who starts** | The buyer, on any weapon or item card in **their own** shop (not the revive charge card: it has its own split). Plain buy only (no buy-and-fuse; fuse afterwards as usual) |
| **Shares** | The initiator asks each chosen teammate for an amount (≥ `minAmount`); Σ shares ≤ price. The initiator's part = price − Σ shares, held at send |
| **Answers** | Every asked teammate must confirm; one decline cancels the whole pool |
| **Card** | Held (as a lock) while pending, so a reroll keeps it; its price is fixed at send |
| **Buyer can't take it at completion** (no free slot for a weapon) | Confirm stays greyed for the last receiver until the buyer frees a slot; else it expires. Nothing moves |

**Pass a weapon** (detail)
| Topic | Rule |
|---|---|
| **Travels** | Tier, Evolved level and feed points |
| **Resets** | Per-weapon state (kill counters, charge, stacks). A **filled** element is dropped and the weapon re-checks the **receiver's** fill sources (`progression.md` §3.3 rule 4); native and baked (Evolved) elements stay |
| **Credit** | The receiver owns it from the next wave (nothing persists from it between waves) |

**Co-op by player count**
| 1P | 2P | 3P | 4P |
|---|---|---|---|
| Exchange branch never offered | Trade with the one teammate; if one of the two leaves, trading closes and pending requests cancel | Any teammate still in | Same; up to 3 incoming requests each |

## Continue without Pn (Proposed 2026-11-17, M5 Issue 1; built in Issue 8; decided direction Q-064)
A sim command **`leave(player)`**, logged and replayed. Offered from the disconnect overlay and the pause menu (ui-ux; hidden in solo and when it would leave nobody joined). The pause is client-only (`interactions.md` §14), so the command is applied at the **start of the first tick after resume**, before inputs, and that tick's end checks see it. No rejoin.

| Topic | Rule |
|---|---|
| **Their character** | Out for the rest of the run; removed from the arena; marker removed (a channel on it aborts, no charge). Never a target, never revived. Gets no XP, no level-ups, no rewards (branch, time bonus, heals) |
| **Frozen wallet** | Never earns, spends, pays or receives: excluded from the pull-in split, charge-buy splits, Exchange targets and pools. The number stays for the results screen |
| **Scaling** | Run count unchanged (Q-053): spawns, HP, XP and currency per kill, heal caps |
| **Requirements, votes, conditions** | Count players still in only: Q-060 "A" (Hold, bosses, Lockdown syncs), Escape "every up player exited", vote majority (their vote is removed; never waited on), `min-active-players` |
| **Wipe** | Counts players still in. If everyone still in is out, the run ends at the end of that tick (unless the objective is met). TBD (ui-ux): the confirm should say "this ends the run" in that case |
| **Revive charges** | Pool unchanged (doesn't shrink). Bought-charge price uses the paying players (`teamPriceMult[k]`) |
| **Their summons, auras** | Summons despawn at once (no grace); auras and support buffs on allies stop at once; pack bonus and Lone wolf stop counting them |
| **Their deployables, zones, DoTs, projectiles** | Persist until lifetime or wave end and keep dealing damage. Kills credit them for drops and Purge quotas; their `on-X` effects **never fire** again |
| **As a reviver** | Stops counting at once (the grace rule applies) |
| **In a break** | Their panel greys and counts as ready; their pending Exchange requests and any revive-charge purchase cancel, holds released |
| **1P** | Not offered |

## Balance rules
- No effect may make co-op **strictly better per player** than solo without a reason; co-op scaling (`difficulty.md`) compensates.
- Watch "one player carries": support and tank roles must feel impactful, not like passengers.
- Stacking guards live in `interactions.md` §5.

## Open / TBD
- Tax rate, pass fee, charge price and revive numbers: proposals above; balance-analyst confirms in M5 Issue 9.
- *Decided 2026-11-17 (user):* Q-150 (a) revive charges are sold at Special shop breaks only; Q-151 (c) each landed hit on a reviver pauses the channel 0.5 s, an empty ring holds progress 1 s, then resets.
- TBD (combat-designer): `combat-and-controls.md` "Revive" lists a 2.5 u push-out on revive and second wind; M5 ships none (matches the built second wind and difficulty's check). Please align or object.
- Friendly fire: off on every step (Q-240, decided).
- *Decided (Q-064):* a player who must leave for good → **"continue without Pn"** (rules above).

## Review notes

### 2026-11-03 whole-design review: **Revise** (full report: `docs/reviews/2026-11-03-whole-design.md`)
- Reaction kill credit is TBD here but decided in combat; also who scales reaction damage and owns DoT/spread ticks.
- Exchange: who starts a pool/pass, how the receiver accepts across quadrants, full slots, ineligible receivers (block, no auto-sell).
- Gift-tax dodge: buy → pass → sell if the pass fee < tax; keep the fee ≥ the tax.
- Pickup range steals teammates' per-player currency. Shared debuffs (Cryo-line 3, Thermal shock, corrode) stack across 4 players: add a floor.
- Pack bonus vs the "no stack from the same source" rule; summons stopping when the owner is out vs Swarm Host / Hive Spine.
- Mid-run join/leave, unplug, and the scaling basis (Q-053).

**Revision 2026-11-03:** resolved kill/reaction/DoT credit, Exchange handshake and blocking, pass fee ≥ tax, nearest-player pickup pull + even pull-in split, debuff floor/cap, pack bonus vs no-stack, summons 5 s grace then dormant, locked player count and unplug pause (Q-053), solo second wind and split charge cost (Q-054); still open: tax/fee numbers (balance), permanent mid-run leave (user question).

### 2026-11-03 qa-lead (M1 QA plan, `docs/qa/test-plans/m1-combat-feel.md`)
- **G20 (decision, with game-director for plan scope):** M1 runs 2–4 slots with bots before revives exist (M5). What does "out" do then: out until wave end and back at 50% HP? Does everyone out = run over? Bot runs, Threat retargeting and the 4P input matrix rows (out player at mid-wave, pause and wave end) need one rule.

**Revision 2026-11-13 (M3 playtest F11, F14; Q-108, Q-110):** added "Heal pickups" (rare shared drops, chance and amount as stats, per-wave and floor caps, player-count and difficulty multipliers, full-HP teammates can't waste one) and the starting-picks row. Proposed; numbers to balance-analyst and difficulty-designer.

**Revision 2026-11-17 (M5 Issue 1 specs check), systems-designer:** added "Revives at 2P+" (radius, channel, group speed, damage pause, leave grace, return HP, invulnerability, overlapping rings, charge on completion, same-tick objective/wipe, marker placement; data `combat.json` `revive`), "Buying revive charges" (price formula, rise per buy, per-break max, split and remainder, hold/confirm/cancel flow; data `shop.json` `reviveCharge`), "Credit details" (reaction, summon/zone triggers, out and left owners), Exchange detail (tax, min amount, pass fee and the fee ≥ tax lint, holds, expiry, queues, pool and pass rules; data `shop.json` `exchange`) and "Continue without Pn" (`leave` command, frozen wallet, counts, wipe, persisting things). Pull-in now splits among players still in. Resolved the combat/core-loop disagreement on damage and leaving the ring as a proposal and asked the user (Q-150, Q-151 drafted). Proposed.

**Revision 2026-11-04 (M1 QA gap G20):** added "Out before revives exist": M1–M4 builds use Q-011 without the revive (out until wave end, back at 50%, everyone out = run over, camera frames alive players). No open question.

### 2026-11-17 M5 Issue 2 build note (main session; QA gaps from `docs/qa/test-plans/m5-coop.md`, for systems-designer to fold into the body)
- Built as the QA proposals: **G05** the revive step runs after this tick's damage and downs and before the objective; completions apply after the objective (a win the same tick aborts them, no charge) and before the wipe check. **G09** same-tick completions resolve in the downed player's slot order. **G15** stand-up invulnerability is full (as the second wind). **G16** no push-out ring is drawn. **G19** the ring edge is inclusive (≤ radius).
- Marker revives run in runs only (single test waves keep "out until wave end"); a marker on gas slides out (other hazard cells: TBD with Issue 5's door rules).

### 2026-11-17 M5 Issue 6 build note (main session)
- "Held" money is built as escrow: it leaves the wallet at send and comes back if nothing moves (so no other break spend can touch it); the UI shows it as an outgoing request. Tax is integer per-mille maths (`exchange.taxRate` read as per-mille, QA G08). An answer on the expiry tick wins (G18). The Exchange opens only when ≥ 2 players are still in at wave end (G11: else a normal shop).

### 2026-11-17 M5 Issue 8 build note (main session)
- One command for both entry paths (QA G13): the sim's `leave <slot>` (console line, recorded in replays). The disconnect overlay keeps "hold X 0.5 s" (no countdown: the dropped player can't object); Pause › PLAYERS uses hold A + the 2 s countdown any B cancels (Q-159). The router frees the slot (no rejoin).
- G14: both leaves are allowed; the PLAYERS card says "this ends the run" when everyone else still in is out. A leave by the last unready player ends the break on the next tick.
- Their on-X effects stop at once (the effect runner skips their events); lingering damage still lands. Summons are not modelled as entities yet, so "summons despawn" has nothing to act on.

### 2026-11-17 M5 Issue 7 build note (main session; for systems-designer)
- Pass: the weapon leaves the sender's loadout at send (held) with the fee; confirm re-checks the receiver (free slot, character restriction) and is refused with the reason until they free a slot. Tier and Evolved points travel; per-weapon state resets. Fee = max(ceil(passFeeRate x shop price), tax(sell value)); content lint `passFeeRate >= taxRate x sellFraction` added to the data validator (QA G04 still open: a pass that would combine with a twin is treated as needing a free slot).
- Pool: buyer's part held at send, card locked with its price fixed; each yes holds share + tax; the last yes is refused until the buyer has room (weapons); one no, a cancel, expiry or break end returns everything and restores the card's lock. Built for per-teammate asks in the sim; the greybox UI asks every teammate the same amount (G03 partial pledges and edits not built).


### 2026-11-17 balance-analyst (M5 Issue 9: `docs/balance/2026-11-17-m5-coop.md`, Proposed)
- 2-4P end the biome 9-28% below solo in levels and currency (boss `xp`/`currency` don't scale with the player count; fixed-HP Lockdown waves clear faster); revive numbers, pool, charge price, tax 20% and fee 20% are unchanged by the evidence; the fee guard in section 4 is looser than the real pass-then-sell tie point (0.10 at tax 20%, not 0.08): see the report's F2, F6 and its Proposed data changes (the user approves numbers).
