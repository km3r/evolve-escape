# Core loop

Status: Draft (direction decided 2026-11-03; numbers are proposals). **Prep break, shop fuse/feed and heal pickup lines: Proposed 2026-11-13** (Q-108 to Q-110). **Revive line and pull-in step: Proposed 2026-11-17 (M5 Issue 1)** · Owner: systems-designer · Last updated: 2026-11-17

## Setting in one line
You are escaped **test subjects** fighting your way out of a research facility: through Containment, the Overgrown Labs and the Core (names are placeholders). Mutations are serums and implants; weapons are stolen guns, lab tools, bio-weapons and tech.

## Loops at every scale
| Scale | Loop | Length |
|---|---|---|
| Moment | move, dash, aim / let autos work, read telegraphs, grab currency | seconds |
| Wave | one objective against ramping spawns | **~50 s average** (Q-050), variable by type |
| Between waves | one panel per player: queued picks + shop + fusion (+ trade, + vote) → ready | **~30–45 s** (Q-050) |
| Biome | 6 waves with 2 choice points (Q-037): a fixed mini-boss wave and a biome boss | ~11–12 min |
| Run | 3 biomes; the third biome's boss is the final boss | **~35 min** (Q-050) |
| Between runs | unlocks only: **no permanent power** | — |

## Run outline (decided, Q-037)
```
PREP BREAK  each player: implant pick, then serum pick (Q-110; progression.md §2.1)
BIOME 1  Containment
  W1  W2  [CHOICE]  W3  MINI-BOSS WAVE  W4  [CHOICE]  W5  BIOME BOSS
BIOME 2  Overgrown Labs   (same shape)
BIOME 3  Core             (same shape; biome boss = FINAL BOSS)
Shop after every wave. Special shops appear as choice-point rewards.
```
The **mini-boss wave is a fixed slot, never a branch** (Q-037).

Time budget (proposal, balance to check): 18 waves × ~50 s ≈ 15 min · 3 biome bosses × ~2.5 min ≈ 7.5 min · ~20 breaks × ~37 s ≈ 12.5 min · **≈ 35 min**.

## Wave types (mixed objectives, decided)
Each wave has one objective. Untimed types have a **soft limit** (see below).

| Type | Goal | Ends when | Co-op angle |
|---|---|---|---|
| **Survive** | stay alive | timer (30–60 s) | baseline |
| **Purge** | kill a quota (horde) | quota met | rewards wide auto builds |
| **Hunt** | kill a marked elite (or several) | target(s) dead | rewards burst / aimed builds |
| **Hold** | stand in a zone that charges up | zone full (only players who aren't out charge it) | split up or stack: positioning |
| **Lockdown** | close spawn vents by damaging them | all vents shut | aimed weapons close vents from range |
| **Escape** | reach the exit while the arena seals | **everyone exits** (every player who isn't out; out players come along), or timer | move as a group |

**Soft limit (Q-091):** past it, spawns ramp gently (+10% per full 10 s, cap +30%; difficulty-designer tunes). **XP and currency never shrink.** The hard limit then fails the wave (Q-063, Q-092). **Time bonus (Q-099):** clearing an untimed wave fast pays a small bonus at wave end (numbers: `content/waves/m3-wave-types.md`), so farming spawns before the soft limit isn't free.

Wave **modifiers** (fog, alarms, power cuts, double currency) can roll on top of any type.

## Choice points (decided: fixed points; vote, ties random)
At fixed points, players vote between 2–3 branches. Each shows its **wave type** and **reward**:

| Branch reward | What you get | Usually paired with |
|---|---|---|
| **Special shop** | rare stock / fusion discounts after the wave | a tougher wave (elite modifier) |
| **Bonus item** | a free item (from a small pick) | Hunt or Lockdown |
| **Extra money** | +currency this wave | Purge |
| **Extra XP** | +XP (more mutation picks) | Survive with a modifier |
| **Normal** | nothing extra, but a safer wave | Survive |
| **Exchange** | a normal shop **plus trading** (taxed; `coop.md`) | any |

**Full rules: `content/branch-rewards.md`** (Proposed 2026-11-06): reward numbers and payout timing, validity by player count (Exchange hidden in solo), the fail rule, voting and the dominance check. Branch rewards are a data registry (`branch-rewards`).

Voting (proposal): vote cards sit in each player's break panel, so voting happens while shopping. The vote is a break command and resolves the tick the break ends (it never delays the wave; the earlier "~10 s for non-voters" is dropped); majority of cast votes wins, ties are random, non-voters don't count, no votes = the default branch. TBD (balance): check that Extra XP and Special shop don't dominate (`branch-rewards.md` §4).

## Wave end and the break (Q-051)
### Wave-end order (proposal)
1. Objective met: spawns stop; remaining enemies despawn without drops; the event queue is cleared (details below).
2. **Pull-in:** uncollected currency on the floor is pulled in and **split evenly among all players still in** (out players included; "continue without" players excluded, *Proposed 2026-11-17, M5 Issue 1*).
2b. **Wave payouts** (only if the wave succeeded): first the **time bonus** for a fast clear (Q-099; `interactions.md` §11.9), then the **branch reward**: Extra money and Extra XP credited, the Bonus item pick marked, Special shop / Exchange set for this break (`content/branch-rewards.md` §1.3). A failed wave skips 2b and costs nothing else (Q-092: "Only survival is needed to move on, but reward based on success of wave type"); **the Exchange still opens** (Q-093).
3. **Out players return at 50% HP.**
4. **Partial heal:** everyone heals 35% of max HP (Q-232; clamped).
5. `trigger:on-wave-end` effects resolve (all players).
6. **Level-ups** earned this wave are queued in each player's panel, in level order (stat, mutation, stat …), then a Bonus item pick if earned.
7. The break opens.

### Same-tick order (Proposed, G19)
The sim checks the wave **at the end of each tick**, after all damage, deaths and that tick's event-queue budget:
1. **Objective first.** If the objective is met this tick (Survive timer reaches 0, quota met, last vent shut…), the wave **succeeds**, even if every player went out in that same tick. Out players return at step 3 as usual.
2. **Then the wipe check:** everyone out (and the objective not met) = run over. Solo with a charge left: second wind instead (from M3).
3. **Then the hard limit:** a wave still running at its hard limit fails (Q-063).

Why: ties go to the players (pillar 1, the game never takes a win on a coin flip), and one fixed order makes replays identical.

### What stops at wave end (Proposed, G18)
Step 1 in detail. Nothing below fires an effect, deals damage or gives credit:
| Thing | At wave end |
|---|---|
| Enemies, husks mid-fuse, enemy bullets | despawn; no burst, no drops, no XP |
| Player projectiles in flight (bullets, grenades, lobs) | despawn, no impact |
| Deployables, zones, Frostbite patches (`interactions.md` §5.6) | despawn, no burst |
| Statuses and DoTs | gone with their enemies; no ticks |
| **Event queue** (incl. carry-over from the per-tick budget) | **cleared**, logged in the proc log. Kills that already happened keep their credit and the `on-kill` effects resolved in their tick |
| Summons | despawn; they return at the next wave start |
| Heal pickups on the floor (Q-108) | vanish, no heal (only currency is pulled in) |
| Dash, i-frames, aim grace, vent (incl. its warning), heat | end; dash ready, heat 0 (Overclocked) |
| Revive channel | aborts, no charge spent (`combat-and-controls.md`) |

Then step 2 (pull-in). Rule for future effects: an effect that should pay out at wave end uses `trigger:on-wave-end` (step 5), never a pending queue event.

### The break
- One panel per player: **queued picks inside the shop panel** (Q-051), shop (buy, sell, reroll, lock, **fuse**), Exchange trading if earned, the vote at choice points.
- Picks don't block ready-up: unfinished picks carry over to the next break ("2 picks pending — ready anyway?").
- **Nudge (2P+):** when all but one player are ready, a countdown (proposal: 20 s) **nudges** the last player but never forces. No countdown at 1P.
- **Optional hard cap** in settings (off by default; proposal values 45 / 60 / 90 s). When it ends: pending picks carry over, open trades cancel, currency stays.
- Then `trigger:on-wave-start` and the next wave.

### The prep break (Proposed 2026-11-13, Q-110)
- Opens once at run start, before slot 0. The same break screen with **only the picks panel**: the starting implant pick, then the starting serum pick (`progression.md` §2.1). No shop, sell or fuse (nobody has currency); the vote appears only if slot 0 is a choice point.
- None of the wave-end steps run (no payouts, heals or `on-wave-end`). Ready, nudge, hard cap and carry-over work as in any break. Target ≤ 15 s.
- Prices and reroll costs read wave 1 (the price wave is never below 1).

## Shop (decided: every wave + special shops)
- Every player shops at once in their own panel, with their own wallet.
- Actions: buy, sell, reroll (cost rises with each use), lock an offer, **fuse** two owned weapons, **buy and fuse** a recipe partner card into a held weapon, **feed** a parent copy into its Evolved weapon (from the loadout or a card). Fuse and feed need no free slot (Q-109; `progression.md` §4.1–4.2).
- **Special shops** have rare stock and cheaper fusions.
- **Stock (Q-016):** weapons plus a moderate number of items, plain stat items and build-defining rule items.
- Trading happens only at the **Exchange** (`coop.md`).

## Drops and progression inside a run (decided)
- **XP:** every player gets each kill's XP, nothing to pick up. **XP and currency per kill scale by the run's player count** (Q-052), so each player still reaches ~20 levels and per-player income stays flat. Proposal: XP per kill ÷ spawnMult(n); currency per kill × n ÷ spawnMult(n) (spawnMult from `difficulty.md`).
- **Currency drops as pickups**, per player (whoever touches it). Pickup range only pulls toward the nearest player (`coop.md`).
- **Shared team pickups:** heals for everyone nearby (rare: ≈ 1.2% per kill, 20% per elite, max 2–4 per wave by player count; full rules `coop.md` "Heal pickups", Q-108); rerolls (each player gets a free reroll token, proposal). Revive charges are never dropped.
- Level-ups alternate stat pick / mutation pick (`progression.md`); on Easy to Hard a free item instead of the mutation (Q-231).

## Player count (Q-053)
- **Locked at run start.** No mid-run join or leave.
- A player who must leave for good: **"continue without Pn"** (Q-064). Their character stays out for the rest of the run; scaling keeps the run count; their wallet is frozen.
- Wave and boss **mechanics** adapt to players still up (requirements = min(required, players up)); **numbers** (HP, spawns) keep the run count (Q-060).
- **An unplug pauses** the game until that pad reconnects (or is reassigned from pause).
- All scaling uses the run's player count, never the alive count.

## Healing (decided: all four sources)
1. **Stats:** HP regen and lifesteal.
2. **Heal pickups:** rare drops, more from elites; shared by everyone up near the pickup; chance and amount are stats (`stat/heal-drop-chance`, `stat/heal-pickup-power`) for later items and picks (Q-108; `coop.md`).
3. **Partial heal between waves:** 35% of max HP (Q-232), step 4 of the wave-end order.
4. **Support builds** heal teammates (`coop.md`).

## Going down and reviving (decided)
- At 0 HP a player is **out** (spectates, Q-017).
- **Mid-wave revive (co-op):** a teammate **stands on the revive marker** to channel (~2 s, proposal; no button, Q-055). The team charge is spent when the channel completes. The revived player comes back at 50% HP with ~1.5 s invulnerability (proposal). *Proposed 2026-11-17 (M5 Issue 1):* full rules, incl. what damage and leaving the ring do (TBD Q-151), are in `coop.md` "Revives at 2P+"; this line no longer sets them.
- **Solo:** the charge triggers an **automatic second wind** (Q-054): back up at 50% HP after ~2 s, with ~2 s invulnerability (proposal).
- **Charges:** run-wide team pool, no refill (Q-038): 1 / 2 / 3 / 4 for 1 / 2 / 3 / 4 players (Q-061). Extras are expensive buys (mainly special shops; Special shop breaks only, Q-150); **the cost is split across all wallets** (Q-054); a player who can't afford their share pays what they can and the others cover the rest (Q-065; flow in `coop.md`).
- **Fallback:** anyone not revived returns at wave end (step 3 above).
- **Wipe:** everyone out at the same time ends the run.

## Run economy levers (tuned by balance-analyst)
Currency and XP per kill (and player-count scaling) · per wave type · shop price growth · reroll cost growth · sell-back ratio · fusion fee · Evolved level points and multipliers (replaces the high-tier fusion refund) · heal drop chance, amount and caps · starting free reroll tokens · revive charge price · branch reward sizes · partial-heal amount · soft-limit spawn ramp · fast-clear time bonus.

## Review notes

### 2026-11-03 whole-design review: **Revise** (full report: `docs/reviews/2026-11-03-whole-design.md`)
- Run length is ~35–41 min vs ~30 (Q-050). Between-wave flow is overloaded for 4 players: no pick order, slow-player rule or cap (Q-051).
- Co-op XP/currency: full XP × 2.6× spawns → ~28 levels at 4P; currency ≈ 0.65× (Q-052).
- "Everyone out" in Escape collides with Out = 0 HP; rename to "everyone exits". Do out players count toward Escape/Hold completion?
- Define wave-end order: returning player's HP, partial heal, uncollected currency, several level-ups from one wave.
- Soft limits that ramp hard create death spirals; prefer shrinking rewards. Check whether Extra XP / Special shop branches dominate.
- Solo revive charge has no use; who pays for bought team charges; shared reroll pickups (Q-054).

**Revision 2026-11-03:** resolved ~35 min budget (Q-050), break flow with queued picks, nudge and hard cap (Q-051), per-kill scaling (Q-052), locked player count and unplug pause (Q-053), solo second wind and split charge cost (Q-054), stand-on-marker revive (Q-055), wave-end order, "everyone exits", out players vs Hold/Escape, soft limit shrinks rewards, mini-boss fixed slot; still open: branch dominance check (balance), all numbers, permanent player leave mid-run (user question).

**Revision 2026-11-13 (M3 playtest; Q-108 to Q-110):** prep break before W1 for the starting picks; shop actions gain buy-and-fuse and feed; heal pickups detailed and added to "What stops at wave end"; economy levers updated. Proposed.

**Revision 2026-11-17 (M5 Issue 1), systems-designer:** the mid-wave revive line now points to `coop.md` "Revives at 2P+" (it had said damage doesn't interrupt and leaving pauses, against `combat-and-controls.md`; the user decides in Q-151); invulnerability ~1.5 s (combat's 90 f). Pull-in splits among players still in ("continue without"). Proposed.

**Revision 2026-11-04 (M1 QA gaps G18, G19):** added the same-tick order (objective before wipe before hard limit; ties go to the players) and what stops at wave end (projectiles, deployables, DoTs, the event queue incl. carry-over are cleared with no effect; dash, vent and heat reset). Routine calls inside Q-011/Q-063, so no open question.

**Revision 2026-11-06 (M3 Issue 1):** choice points now point to `content/branch-rewards.md`; wave-end step 2b (branch reward) added; the vote resolves when the break ends (the ~10 s grace is dropped). M3 interactions (objectives, vents, Hold, Escape, doors, boss breather, soft/hard limits, second wind): `interactions.md` §11. TBD (difficulty-designer): this doc's soft limit (currency only, floor 50%, +10%/10 s) and second wind (50%, ~2 s) disagree with `difficulty.md` (XP + currency, floor 30%, +5%/10 s cap ×1.3; 40%, 1.5 s + pulse). Recommendation in §11.9–11.10: currency and XP, floor 0.5, difficulty's ramp; difficulty-designer owns the second-wind numbers.

**Revision 2026-11-06 (Q-091 to Q-093, Q-099):** soft limit now ramps spawns only, XP and currency never shrink (Q-091); step 2b is "wave payouts": time bonus for a fast untimed clear (Q-099), then the branch reward; a failed wave loses only that (Q-092) and the Exchange still opens (Q-093). Economy levers updated. Still TBD: time-bonus numbers (difficulty-designer).

### 2026-11-06 qa-lead (M2 QA plan, `docs/qa/test-plans/m2-build-craft.md`)
- **G01 (user decision):** the build force-readies the last player when the 2P+ nudge ends; Q-051 and "The break" say it never forces (BUG-0003). Proposal: fix the build; the optional hard cap stays the only forcing rule.
- **G03:** "What stops at wave end" doesn't list effect cooldowns (`cooldownFrames`: Myo 3, Cryo-Lattice), timed self-buffs (Reactive Plating) or the Targeting Eye focus. The sim tick keeps running in the break, so they expire on break wall time and a fast ready carries them into the next wave. Proposal: clear them with the dash reset.
- **G05:** can a ready player still buy, pick or fuse? The build allows it and they stay ready; unspecified. Proposal: allowed, stays ready; the wave starts on the first tick everyone is ready.

### 2026-11-06 game-director (M3 specs digest: `docs/reviews/2026-11-06-m3-specs-digest.md`): M3 changes **Approve**
- Step 2b and "the vote resolves when the break ends, no votes = default" stand; ui-ux §12's grace is dropped (Q-100).
- Soft-limit line: XP shrink → Q-091; the floor of 50% and the +10%/10 s cap +30% ramp are settled. Second wind: 50% / ~2 s / ~2 s settled (digest C1).
- Failed-wave cost → Q-092; Exchange on fail → Q-093.

### 2026-11-06 qa-lead (M3 QA plan, `docs/qa/test-plans/m3-run-structure.md`)
- Same-tick order: the build spends a solo charge at damage time, so a 0 HP on the winning tick loses the charge even though the objective goes first ([BUG-0006](../qa/bugs/BUG-0006-second-wind-charge-spent-on-winning-tick.md), plan G01).
