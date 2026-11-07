# Mechanic: Branch rewards (choice points)

Status: Approved (user, 2026-11-07) · Owner: systems-designer · Last updated: 2026-11-07

Choice-point rewards for M3 Issues 9–10 (story 27, story 61). Frame: `core-loop.md` choice points and wave-end order; Q-024, Q-025, Q-037, Q-044, Q-063. Numbers are **ranges + intent** for `balance-analyst`; data holds the values (rule 6). Wave index `w` = 1–18 over the run; choice waves are W3 and W5 of each biome = **w 3, 6, 9, 12, 15, 18**. Interactions: `interactions.md` §11.6.

## Problem it solves
A choice point needs a reason to pick each branch. Every reward should be worth something to some build at some moment, and none should be the automatic pick (pillar 3, "every shop is a real choice"). Voting has to stay fast and fair for 1–4 players on one screen (pillar 5).

## 1. Rules
### 1.1 What a choice point is
- A biome choice slot lists **2–3 branches**. Each branch = **one wave** (type + layout) **+ one reward** (an ID from the `branch-rewards` registry). The card shows both.
- The vote happens in the break **before** the chosen wave (after W2 and after W4). The reward is paid **at the end of the chosen wave** (§1.3), so it's earned by clearing that wave.
- **No duplicate rewards** at one point (proposal). Branch **pools** (which wave + reward pairs can roll) belong to the biome data (`level-boss-designer`, `difficulty-designer`). Pairing a strong reward with a harder wave is the main dominance lever (§4).
- **Validity filter** (§2) runs when the break opens. Invalid branches never show. If fewer than 2 remain, the slot's `fallback` branch fills in (data, normally Normal + Survive). A point never shows fewer than 2 branches, except where an ascension rule says so (`difficulty.md` Rigged Routes).
- Branches are rolled when the break opens, from the run's **choice RNG stream** (deterministic, replay-safe).
- One branch per slot is the **`default`** (data flag; Issue 2). It plays if nobody votes.

### 1.2 The rewards
| Reward (ID `branch-reward/…`) | What you get | Numbers (proposal; range) | Paid when | Usually paired with |
|---|---|---|---|---|
| **Normal** (`normal`) | Nothing extra; the safer wave is the reward | — (pair with a lower budget, e.g. ×0.85–0.95, `difficulty-designer`) | — | Survive |
| **Extra money** (`extra-money`) | A fixed currency grant to **each** player | ≈ **0.6× a wave's expected per-player income** (0.5–0.8): w3 **25**, w6 **32**, w9 **45**, w12 **57**, w15 **80**, w18 **100** (±25%; data `amountByWave`, linear in between). From `economy-m2.md` §1 income | Wave-end step 2b | Purge |
| **Extra XP** (`extra-xp`) | An XP grant to each player | **0.6 × xpToNext(L)** (0.5–1.0), L = the player's level at payout. Can add a level-up to this break's queue | Wave-end step 2b (before level-ups queue, step 6) | Survive + a harder wave (modifiers from M4) |
| **Bonus item** (`bonus-item`) | A free item from a **small pick** (§1.4) | 3 cards (2–3); value target ≈ one rarity-2 item at `w` (30–55 base × inflation) | Queued at wave-end step 6, **after** the level-up picks | Hunt or Lockdown |
| **Special shop** (`special-shop`) | This break's shop uses the special rules (§1.5): rare stock + fusion discount | fee −40% (−30 to −50%), +1 card, tier odds shifted | The break after the wave (that break only) | A tougher wave |
| **Exchange** (`exchange`) | A normal shop **plus trading** (taxed; `coop.md` §4) | tax and fees: `coop.md` | The break after the wave | Any |

**Not player-scaled:** every grant above is paid in full to each player at every player count (`difficulty.md` "fixed currency rewards ×1.0"). Income per kill is already flat per player (Q-052), so these stay flat too.

### 1.3 Payment and the wave-end order
Inserted into `core-loop.md`'s wave-end order as **step 2b**, after pull-in, only if the wave **succeeded** (the Exchange is the one exception, §5):
1. Objective met → stop (unchanged).
2. Pull-in of floor currency (unchanged).
**2b. Wave payouts:** first the fast-clear **time bonus** (Q-099; numbers in `m3-wave-types.md`, rules in `interactions.md` §11.9), then the **branch reward**: Extra money credited; Extra XP added; Bonus item pick marked for queueing; Special shop / Exchange flag set for this break.
3. Out players return · 4. partial heal · 5. `on-wave-end` (Lockbox interest **does** see Extra money and the time bonus; its 15 cap bounds it) · 6. level-ups queued (Extra XP levels included), **then the Bonus item pick** · 7. break opens (special rules / trading active).

Each reward applies **once** (Issue 9 test). Out players at wave end get the full reward (they return at step 3). "Continue without Pn" (Q-064): frozen wallet, no grants, no pick.

### 1.4 Bonus item: the small pick
| Rule | Proposal |
|---|---|
| Cards | **3 item cards** (2–3), per player, from the player's own offer RNG stream |
| Pool | The shop's item pool (Q-016): owned `unique` items excluded, dead-offer filter applied (`economy-m2.md` §6), character restrictions apply |
| Rarity weights | rarity 1 / 2 / 3 = **40 / 45 / 15** (shop odds shifted up); **at least one card rarity ≥ 2** |
| Reroll | **None** (keeps the 4P break fast; it's a bonus). TBD: allow a free reroll token? |
| Price | Free. Takes no weapon slot (items only, never weapons) |
| Carry-over | A pending pick carries over like level-up picks (Q-051); "1 item pick pending — ready anyway?" |
| Empty pool | If fewer than 3 valid items exist, show what's left; if none, pay that wave's Extra money amount instead |

### 1.5 Special shop: rare stock and fusion discount
Data block `specialShop` in `shop.json` (Issue 10). Applies to **every player's** shop for **that one break**; the next break is normal again.
| Rule | Proposal (range) |
|---|---|
| Cards | **5** instead of 4 (4–6) |
| Weapon tier odds | Use the tier-odds row for **w + 3** (3–6); past the last band use **5 / 35 / 40 / 20** |
| Recipe card | **1 card guaranteed** to be a fusion partner of a weapon you hold at tier 2+ (one your character can hold), at a random tier ≥ 2, at the normal price. None possible → a normal card |
| Items | rarity 3 weight ×2; at least one item card of rarity ≥ 2 |
| Fusion fee | **−40%** (−30 to −50%) into `stat/fusion-fee` (additive with Recipe Scanner), **floor 25%** of the base fee (`interactions.md` §5.1) |
| Prices | Normal prices and inflation (no markup); sell 40% as usual |
| Rerolls | Normal curve; rerolled cards follow the special rules |
| Locks | A locked special card keeps its card and price into the next break (normal lock rule). The **fee discount never carries** |
| Revive charge card | A team revive charge (Q-038 "mainly at special shops"): ≈ **1.5× a T3 weapon** at `w` (1–2×), × the co-op price row in `difficulty.md`, split across wallets (Q-054, Q-065). **M5** for co-op; TBD whether the M3 solo build sells it (Issue 10 scope) |

### 1.6 Exchange
- A normal shop plus the trading actions of `coop.md` §4 (gift, pool, pass), for that break.
- **Opens even after a failed wave** (Q-093: "failing doesn't close the shop"); tax and fees as usual.
- **M3:** the row and its validity rule ship (so story 61 is testable); the reward plug-in is a stub that opens a normal shop and logs "trading: M5".

## 2. Valid rewards by player count (story 61)
Validity is a list of **condition IDs** on each reward row (`branch-condition/…` plug-ins), checked when the break opens.

| Reward | 1P | 2P | 3P | 4P | Condition |
|---|---|---|---|---|---|
| Normal, Extra money, Extra XP, Bonus item, Special shop | ✓ | ✓ | ✓ | ✓ | — |
| **Exchange** | **hidden** | ✓ | ✓ | ✓ | `branch-condition/min-active-players` 2: counts run players **minus** "continue without Pn" players (out players count: they're back for the break) |

A 2P run where one player left for good therefore never sees the Exchange again.

## 3. Voting (a break command)
**Command:** `vote(player, choiceSlotId, branchId | null)`. A sim break command like buy and ready: logged, replayed, validated (unknown branch, a resolved vote or a departed player → rejected, nothing changes). `null` clears your vote. Debug console: `vote <p> <branch>`, `branch force <branch>`.

| Rule | Proposal |
|---|---|
| Who votes | Every run player except "continue without Pn". One vote each, changeable until resolution |
| Where | The vote cards sit in each player's break panel (a section next to the shop; `ui-ux.md`). Every card shows live **vote pips in player colours** (couch play: you see your friends' picks) |
| When it resolves | **The tick the break ends** (everyone ready, or the optional hard cap), **after a ~10 s last call** when someone hasn't voted at 2P+ (Q-100, user: "Keep the grace for now"; ends early once everyone has voted; solo: none, run data `voteGraceSeconds`). It never forces a ready (Q-051) |
| Ready without a vote | Allowed, after a one-time prompt "No vote — ready anyway?" (like pending picks). That player doesn't count |
| Winner | Most votes among the votes cast. **Tie** at the top → random among the tied branches (choice RNG stream; Q-025). **No votes at all** → the `default` branch (Issue 2) |
| 1P | Your vote decides; no vote → default |
| 2P | 2–0 or 1–0 wins; 1–1 → coin flip |
| 3P | 2+ wins; 1–1–1 → random of three |
| 4P | 3+ or 2–1–1 wins; 2–2 → random of the two |
| Bots | Runner flag `--bot-vote random\|default\|reward/<id>` so the economy sim can force "always pick X" policies (§4) |

## 4. Anti-dominance check
**Intent:** every non-Normal reward is worth about the same in a typical run (≈ 0.5–0.8 of a wave's income, in currency-equivalents), with value that depends on the build's state, so the right pick changes from point to point. Normal pays for itself with a safer wave.

**TBD (balance): Extra XP and Special shop don't dominate.** Proposed checks for `balance-analyst` (economy sim, `--bot-vote` policies, 50 seeds × 1P/4P):
| Check | Pass if |
|---|---|
| Always-X policy vs a mixed policy | No "always X" beats the mix by > 10% on final-boss eDPS or win rate |
| Always Normal | Win rate within −10% of the mix (the safer waves must matter) |
| Always Extra XP | Run-end level ≤ **23** and ≤ **12** mutations (vs ~20 / ~10); else lower the fraction toward 0.5 |
| Always Special shop | Evolved count and mid-run fusion timing within +1 weapon / −2 waves of the mix; Evolved must stay reachable without it |
| Branch income share | Always Extra money ≤ **20%** of run currency (`economy-m2.md` assumes ~10% from branches + bosses on a mix) |
| Playtest pick rate | Each reward picked 15–60% when offered (`difficulty.md` watch list: "always or never picked") |

**Levers, in order:** pairing (a stronger reward rides a harder wave), then amounts, then pool rules (e.g. Extra XP never at the last point before a boss). Why Extra XP is the main risk: an extra mutation pick is a turning point; three of them change the run more than currency does.

## 5. Failing at the hard limit (Q-063, Q-092, Q-093)
User: "Only survival is needed to move on, but reward based on success of wave type."
- A wave still running at its hard limit **fails** (same-tick order: objective → wipe → hard limit). The run continues; the break opens.
- **Lost (Q-092), and nothing else:** the branch reward, all or nothing (a Hunt with 1 of 2 targets dead still fails), and an escaped Hunt target's reward. Step 2b is skipped: no time bonus (a failed wave is never fast), no Extra money, no Extra XP, no item pick, and the Special shop opens as a **normal** shop. The wave-end banner shows the reward as "lost".
- **Kept:** everything earned by kills (collected currency, the pull-in of floor currency, XP and the levels it gave), `on-wave-end` effects (Lockbox), the partial heal, out players returning.
- **Exchange: still opens** (Q-093). Failing never closes the shop, and trading moves power between players without adding any. The banner shows "Exchange open". Data: the row's *paysOnFail* `true` (§8).

## 6. Player-facing explanation
"Vote for the next fight. Each card shows the wave and its prize. Survive to move on; complete the wave's goal to get the prize. (The Exchange opens either way.)"

## 7. Co-op summary
| Thing | Per player / shared | 1P | 2–4P |
|---|---|---|---|
| Vote | one per player, majority | your pick | majority, ties random |
| Extra money, Extra XP | per player, full amount | full | full each |
| Bonus item pick | per player (own cards) | one pick | one pick each |
| Special shop | per player shop, same rules for all | yes | yes |
| Exchange | shared break feature; opens on a failed wave too | hidden | shown |
| Out at wave end | full reward | — | yes |
| Continue without Pn | no vote, no reward | — | — |

## 8. Data: the `branch-rewards` registry (rule 9)
`game/content/base/registries/branch-rewards.json` (sketch; values are the proposals above):
```json
{ "branchRewards": [
  { "id": "branch-reward/normal",       "display": "Normal",       "logic": "reward/none" },
  { "id": "branch-reward/extra-money",  "display": "Extra money",  "logic": "reward/grant-currency",
    "params": { "amountByWave": [[3,25],[6,32],[9,45],[12,57],[15,80],[18,100]] } },
  { "id": "branch-reward/extra-xp",     "display": "Extra XP",     "logic": "reward/grant-xp",
    "params": { "fractionOfLevel": 0.6 } },
  { "id": "branch-reward/bonus-item",   "display": "Bonus item",   "logic": "reward/item-pick",
    "params": { "cards": 3, "rarityWeights": [40,45,15], "minRarityCard": 2, "rerolls": 0 } },
  { "id": "branch-reward/special-shop", "display": "Special shop", "logic": "reward/shop-rules",
    "params": { "rules": "specialShop" } },
  { "id": "branch-reward/exchange",     "display": "Exchange",     "logic": "reward/exchange",
    "paysOnFail": true,
    "conditions": [ { "id": "branch-condition/min-active-players", "min": 2 } ] }
] }
```
- `logic` = a **reward plug-in** registered by ID (`reward/…`), with a contract test: it pays at step 2b, step 6 or "this break" and is skipped on a failed wave unless its row sets *paysOnFail* (default `false`; only the Exchange, Q-093). A new reward = a new row (+ a plug-in only if its logic is new).
- `conditions` = **condition plug-ins** (`branch-condition/…`). Future ones (e.g. "needs a fusable pair") are new IDs, not code edits in the vote.
- Biome slots refer to rewards by ID: `{ "wave": "wave/…", "reward": "branch-reward/extra-money", "default": true }`. Lint: unknown reward ID; slot with no `default`; two branches with the same reward.
- Special shop numbers live in `shop.json` → `specialShop` (`offers`, `tierWaveShift`, `lastBandWeights`, `recipeCard`, `itemRarity3Mult`, `fusionFeeDiscount`, `reviveCharge`).

## 9. Cost
Code M (vote command, registry, 4 plug-ins + 1 stub, special shop rules) · UI M (vote cards, pips, item pick card, banner) · testing M (vote matrix 1–4P, fail path, solo hide) · content S.

## 10. Smallest test
Bot runner over Biome 1 with `--bot-vote reward/<id>` per reward at 1P and 4P: income per wave, level per wave, Evolved count. Then one couch playtest watching which cards get votes.

## 11. Alternatives considered
- **Extra money as ×1.5 currency per kill this wave:** rejected; it favours wide builds and rewards stalling until the soft limit.
- **Extra XP as ×XP per kill:** rejected for the same reason; a fraction of a level is flat and readable.
- **A 10 s vote timer after everyone is ready:** dropped; it delays the wave, and readying without a vote is already a choice.

## Open / TBD
- ~~OQ-1: does a failed wave close the Exchange?~~ **Decided (Q-093, 2026-11-06): no**, trading still opens (fees and tax apply). Folded into §1.6, §5, §8.
- TBD (balance): every number above; the §4 checks; Extra money vs `economy-m2.md`'s ~10% branch share.
- TBD (`difficulty-designer`, `level-boss-designer`): branch pools and pairings for Biome 1's two points (`content/waves/m3-wave-types.md`, biome spec); the Normal branch's lower budget.
- TBD (Issue 10 scope): revive charge card in the M3 solo special shop.
- TBD (`ui-ux-designer`): vote section, pips, "reward lost" banner, item pick card.

## Review notes

**Revision 2026-11-06 (Q-092, Q-093, Q-099), systems-designer:** §5 now follows Q-092 (a fail costs only the branch reward and a Hunt target's reward) and Q-093 (the Exchange still opens after a fail; new row field *paysOnFail*, §8). OQ-1 closed. §1.3 step 2b pays the fast-clear time bonus first, then the branch reward; Lockbox sees both. §6 wording follows the user's "only survival is needed to move on". Still TBD: time-bonus numbers (difficulty-designer).

### 2026-11-06 game-director (M3 specs digest: `docs/reviews/2026-11-06-m3-specs-digest.md`): **Approve**
- OQ-1 (Exchange on a failed wave) → Q-093; game-director recommends (a) "closes" against this spec's (b), so "clear the wave to get the prize" has no exception. M5 only.
- §3 vote rules (no grace, no votes = `default`) win over ui-ux §12 (digest C5, Q-100).
- Watch: Extra XP and Special shop both sit at Containment Choice 2, the last point before the boss, which is the spot §4's levers flag. The `--bot-vote` sim decides.
### 2026-11-06 qa-lead (M3 QA plan, `docs/qa/test-plans/m3-run-structure.md`)
- **G09:** say the order when a `vote` and the last `ready` land on the same tick (proposal: commands in slot order, then resolve), and that the tie roll draws from the choice stream only on a tie. TP-M3-84.
- **G04:** §4's income share and `interactions.md` §11.9 assume boss rewards exist; nothing defines them yet.
- Issue 10 scope: if the M3 solo Special shop sells the revive charge card, a second second wind must work (TP-M3-45).
