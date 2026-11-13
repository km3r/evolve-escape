# Co-op

Status: Draft (direction decided 2026-11-03). **"Heal pickups" and the starting-picks row: Proposed 2026-11-13** (Q-108, Q-110) · Owner: systems-designer · Last updated: 2026-11-13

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
| Wave-end pull-in | Uncollected currency is pulled in and **split evenly** among all players (out players included) | all to you | even split |
| Shared pickups | **Heals** (rare drops; heal every up player near the pickup; full rules below, Q-108); rerolls (one free reroll token each, proposal) | the collector only | everyone up within the radius |
| Starting picks (Q-110) | Each player picks an implant, then a serum, in the prep break before W1 (`progression.md` §2.1); 1 free reroll token each | your picks | simultaneous, per player |
| Revives | Run-wide team pool (1/2/3/4, Q-061); **stand on the marker** to channel (Q-055); otherwise back at wave end at 50% HP | **automatic second wind** (Q-054) | channel |
| Buying charges | Cost **split evenly across all wallets** (Q-054): any player starts it; every other player confirms in their own panel; anyone can decline. A player short of their share pays what they have; the rest is split among the others (decided, Q-065) | you pay all | split |
| Choice points | Vote in the break panel; ties random | your pick | majority |
| Shop | Everyone shops at once in their own panel | — | same |

## Heal pickups (Proposed 2026-11-13; decided direction Q-108, Q-028)
Rare in-wave drops that heal everyone near them. Shared on purpose: grabbing one is a team moment, not a race. Numbers are proposals (data: `progression.json` `healPickups`); balance-analyst and difficulty-designer tune.

| Topic | Rule (proposal; range) |
|---|---|
| **Who drops them** | Any enemy death that drops currency rolls once (same deaths as currency: no drops from wave-end despawns, environment kills (gas, live floor), objective targets, Hunt-target escapes). Normal enemy **1.2%** (0.8–2%), elite **20%** (15–30%) per death |
| **Drop chance** | `base × (1 + killer's stat/heal-drop-chance) × chanceMultiplier[n] × difficulty`, clamped to **≤ 50%**. Killer = the kill-credit owner (`interactions.md` §5.7: DoT and summon kills count for their owner); no credited player = stat 0 |
| **Player count** | `chanceMultiplier` **[1.0, 0.81, 0.76, 0.73]** for 1–4P = the shared-pickup row (1.0 / 1.3 / 1.6 / 1.9 per wave, `difficulty.md`) ÷ spawnMult (1.0 / 1.6 / 2.1 / 2.6). One heal hits several players, so less than linear |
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

**Stats for later items and picks** (registered now, not in the stat-pick pool for M3): `stat/heal-drop-chance` (your kills drop heals more often) and `stat/heal-pickup-power` (heal pickups heal you more). TBD (balance): whether Luck adds to `stat/heal-drop-chance` (characters.md says Luck affects drops).

## Ownership and credit
- **Kill credit:** the player whose hit (or reaction trigger) dealt the killing damage. DoT and lingering patches credit the player who applied them, even if that player is out (`interactions.md` §5.7).
- **Reactions:** credit and `trigger:on-reaction` go to the **triggering** player; reaction damage scales with the triggering player's stats. Bonuses like "an ally applied the first element" check the owners of the consumed stacks.
- **Statuses** stack per element per enemy with a per-stack owner, so teammates never overwrite each other's DoT.
- **Player out:** their summons act for a **5 s grace period**, then go **dormant** and return with them (one rule for all summon sources, incl. Swarm Host and Hive Spine). Auras stop at once. Applied DoT keeps ticking for them.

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

### 4. Sharing and trading (decided: only at the Exchange, with a cost; Q-044)
| Action | Rule (amounts are proposals) |
|---|---|
| **Gift currency** | ~20% is lost as tax |
| **Pool for a buy** | Initiator marks an offer in their shop; others chip in; tax applies to every share except the initiator's; the item goes to the initiator |
| **Pass a weapon** | Giver pays a fee **≥ gift tax × the weapon's sell value** (proposal: 20% of its shop price), so buy → pass → sell never beats a gift |
| **Team upgrades** | Rare shop offers that buff everyone (bought by one player) |

**Exchange handshake:**
1. The **initiator** selects the action, the item or amount, and the receiver, in their own panel; the panel shows the tax or fee.
2. The **receiver** gets a prompt in **their own panel** and confirms or declines (one button each).
3. **Blocked** (greyed out before sending) if the receiver can't equip it (character restriction, `interactions.md` §5.2) or has no free slot. No auto-sell.
4. A pending request expires when the receiver readies up, after ~15 s (proposal), or when a hard break cap ends the break. Nothing moves until both confirm.

## Balance rules
- No effect may make co-op **strictly better per player** than solo without a reason; co-op scaling (`difficulty.md`) compensates.
- Watch "one player carries": support and tank roles must feel impactful, not like passengers.
- Stacking guards live in `interactions.md` §5.

## Open / TBD
- Exact tax rate, pass fee, pool rules (balance-analyst).
- Friendly fire: off; an ascension level turns it on (Q-042, decided).
- *Decided (Q-064):* a player who must leave for good → **"continue without Pn"**: their character stays out for the rest of the run, scaling keeps the run count, their wallet is frozen.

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

**Revision 2026-11-04 (M1 QA gap G20):** added "Out before revives exist": M1–M4 builds use Q-011 without the revive (out until wave end, back at 50%, everyone out = run over, camera frames alive players). No open question.
