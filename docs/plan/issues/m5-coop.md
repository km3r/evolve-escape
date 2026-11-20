# M5 Co-op: issues

Parent PRD: `docs/plan/first-playable-prd.md` · Milestone outline: `docs/plan/milestones.md` · Created: 2026-11-17 (breakdown approved by the user 2026-11-17)

Order = dependency order. Much of M5 already exists from M0–M4 and the playtests: joining at select, per-kill XP and currency scaling by player count, simultaneous break panels, the nudge, the branch vote, the disconnect pause, player colours and markers, the team revive-charge pool and the solo second wind, boss HP by player count. Those get no issue of their own; Issue 1's QA plan and the Issue 10 playtest re-check them at 1–4 players. The code marks what's missing: 2P+ marker revives (`World.Revive.cs`), Exchange trading (`ExchangeReward` is a stub), and "continue without Pn" (`World.Choices.cs`, `DisconnectOverlay.cs`).

**Cross-cutting rules for every issue:**
- Content is data; new kinds of things are registries; new logic is a plug-in with a contract test (`docs/tech/extending.md`). Tax, fee, revive-channel time and charge prices live in data.
- **Co-op is the default case:** every rule is specced and tested at 1, 2, 3 and 4 players, with bots filling slots in headless tests.
- Each system ships its debug-console commands and keeps the add-on fixture, the registry lint, the state-coverage guard, the golden hash (updated on purpose), the bot runner and the engine self-test (text fit, flash rules) green.
- Specs that change go through their owners (`coop.md`: systems-designer; `levels-and-bosses.md`: level-boss-designer; `ui-ux.md`: ui-ux-designer). New mechanics are registered in `interactions.md`.

| # | Title | Type | Blocked by | Status |
|---|---|---|---|---|
| 1 | M5 specs check + co-op QA plan + 4P bot harness | HITL | — | Done 2026-11-17 (user answered Q-150, Q-151, Q-155–Q-157, Q-159; QA gaps G01–G19 go to their owners in the issue that needs them) |
| 2 | Marker revives (2P+) | AFK | 1 | Done 2026-11-17 (`MarkerReviveTests`, harness revives; golden hash updated for the new revive state) |
| 3 | Buying revive charges, split cost | AFK | 2 | Done 2026-11-17 (`ChargeBuyTests`; Special shop only, Q-150; request banner §22.5 built for charge prompts and gifts) |
| 4 | Cross-player reaction credit + proc-chain log | AFK | 1 | Done 2026-11-17 (`CoopCreditTests`; credit rules were already built in M1, this adds the ally-first flag, credit/trigger/applier log fields and kill lines) |
| 5 | Adaptive mechanics: requirements follow players up | AFK | 2 | Done 2026-11-20, incl. Lockdown "revive across doors" (`ReviveDoorTests`; `AdaptiveRequirementTests`: Hold by A with revive grace, Q-155 b; Lockdown sync need latched per cycle, HUD matches the sim; Warden never charges the same player twice in a row and a chain spreads over the players up). The doors rule is a Lockdown fight-feel change with no acceptance criterion; deferred to a level-boss-designer decision |
| 6 | Exchange 1: gift currency (tax, handshake) | AFK | 1 | Done 2026-11-17 (`ExchangeGiftTests`; TRADE tab greybox; the §22.5 request banner landed with Issue 3) |
| 7 | Exchange 2: pool for a buy, pass a weapon | AFK | 6 | Done 2026-11-17 (`ExchangeTradeTests`; TRADE composer with GIFT / PASS / POOL; pool asks the same amount of every teammate in the UI, the sim takes any per-teammate asks) |
| 8 | Continue without Pn | AFK | 2 | Done 2026-11-17 (`LeaveTests`; console/sim `leave <slot>`; disconnect overlay hold X; Pause › PLAYERS card, not yet seen in a screenshot) |
| 9 | Balance pass: co-op economy, charges, tax and fees | AFK | 2–8 | Report done 2026-11-17 (`docs/balance/2026-11-17-m5-coop.md`, proposals only: no revive, charge price, tax or fee change; Q-152 (a) applied 2026-11-20: boss rewards by player count) |
| 10 | M5 couch playtest | HITL | 1–9 | Not started |

Issues 2, 4 and 6 can run in parallel once Issue 1 is done.

---

## Issue 1: M5 specs check + co-op QA plan + 4P bot harness

**Type**: HITL
**Blocked by**: None — can start immediately

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

- **Specs check:** the owners confirm `coop.md` (revives, charge buying, credit, Exchange handshake, continue without Pn), `levels-and-bosses.md` (adaptive requirements, Q-060) and `ui-ux.md` (revive marker, Exchange panel, continue-without prompt) cover everything Issues 2–8 need, and fill the gaps. Open numbers (tax, fee, revive channel time, charge price) get ranges; choices for the user become `Q-1xx` entries.
- **QA plan** (`/qa-plan`, `docs/qa/test-plans/m5-coop.md`), including regression cases for the co-op features that already exist (join, scaling, panels, nudge, vote, disconnect pause, identity) and the pause-menu checks deferred from pause Issue 8.
- **4P bot harness:** headless bot runs at 2–4 players where bots go down, revive each other (once Issue 2 lands) and finish runs; the runner reports downs, revives, charges spent and wipes.

### How to verify

- **Manual**: the user reads the spec changes and approves them (or asks for changes).
- **Automated**: the runner plays seeded 2P/3P/4P bot runs to the end.

### Acceptance criteria

- [ ] Given the specs, then every number Issues 2–8 need has a data home and a range, and every user choice is a `Q-1xx` entry.
- [ ] Given the QA plan, then each issue below has cases, a pairwise co-op/input matrix and automation candidates.
- [ ] Given a seeded 4P bot run, then it completes and reports downs, revives and wipes.

### User stories addressed

- User story 54: bots play whole runs headlessly

---

## Issue 2: Marker revives (2P+)

**Type**: AFK
**Blocked by**: Issue 1

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

In 2P+ runs a player at 0 HP leaves a revive marker. A teammate who stands on it (mid-wave) channels a revive that spends one team charge. With no charges left, the downed player spectates until wave end. Everyone out = run over. Solo keeps the second wind. Includes the marker visual and its layer order, the channel progress, the charge count on the HUD, bot revive behaviour, and debug commands (force out, set charges, revive).

### How to verify

- **Manual**: in a 2P run, let P2 go down, stand on the marker, watch the channel finish and a charge go.
- **Automated**: sim tests at 2/3/4P for channel, interrupt, no charges, wipe, wave end during a channel; a bot-run harness check.

### Acceptance criteria

- [ ] Given a downed player and a charge, when a teammate stands on the marker for the channel time, then the player returns and one charge is spent.
- [ ] Given no charges, then the marker shows it and the player returns at wave end.
- [ ] Given every player out, then the run ends.
- [ ] Given the wave ends mid-channel, then no charge is spent.

### User stories addressed

- User story 38: revive by standing on the marker
- User story 30: solo second wind (unchanged, regression)

---

## Issue 3: Buying revive charges, split cost

**Type**: AFK
**Blocked by**: Issue 2

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

Any player can start buying a revive charge in the break (`coop.md`, Q-054/Q-065): every other player confirms in their own panel, anyone can decline; the cost splits evenly across wallets, and a player short of their share pays what they have with the rest split among the others. Solo pays it all. Price in data.

### How to verify

- **Manual**: in a 3P break, P1 starts a purchase, P2 confirms, P3 confirms with too little money; the charge count rises and the wallets drop as specced.
- **Automated**: sim tests for split, shortfall, decline, and a player leaving the break mid-confirm.

### Acceptance criteria

- [ ] Given all players confirm, then the charge is added and the cost splits evenly.
- [ ] Given a short player, then they pay what they have and the rest splits among the others.
- [ ] Given anyone declines, then nothing is charged.

### User stories addressed

- User story 44: split the cost of a bought revive charge

---

## Issue 4: Cross-player reaction credit + proc-chain log

**Type**: AFK
**Blocked by**: Issue 1

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

Kill credit and reaction ownership as `coop.md` "Ownership and credit" and `interactions.md` §5.7 set them: reactions credit the triggering player and scale with their stats, DoTs and patches credit their applier (even if out), and "an ally applied the first element" bonuses check the owners of consumed stacks. Kill credit feeds drop chance and on-kill triggers. A debug overlay logs who applied, who triggered and who got credit.

### How to verify

- **Manual**: P1 applies an element, P2 triggers the reaction; the overlay shows P2 credited.
- **Automated**: sim tests for each credit rule, including an out applier and a DoT kill.

### Acceptance criteria

- [ ] Given P1's element and P2's trigger, then P2 gets the credit and `trigger:on-reaction`.
- [ ] Given a DoT kill after the applier is out, then the applier gets the credit.
- [ ] Given the overlay on, then each reaction shows applier, trigger and credit.

### User stories addressed

- User story 45: cross-player reactions with fair credit
- User story 57: proc-chain log overlay

---

## Issue 5: Adaptive mechanics: requirements follow players up

**Type**: AFK
**Blocked by**: Issue 2

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

Audit and fix every boss, mini-boss and objective requirement so it uses min(required, players up) (Q-060), while HP and spawns keep the run count. A downed body never counts as standing on a plate or in a zone. Covers the Warden Unit, Lockdown AI, and the wave objectives (Hold, Escape bulkheads and the others).

### How to verify

- **Manual**: in a 3P Lockdown fight with two players down, the remaining player can still complete every phase.
- **Automated**: sim tests per mechanic at 4P with 1, 2 and 3 players out.

### Acceptance criteria

- [ ] Given fewer players up than a mechanic asks for, then the requirement drops to the players up.
- [ ] Given a downed body on a plate, then it doesn't count.
- [ ] Given players going down, then boss HP and spawns don't change.

### User stories addressed

- User story 46: boss mechanics adapt to players still up

---

## Issue 6: Exchange 1: gift currency (tax, handshake)

**Type**: AFK
**Blocked by**: Issue 1

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

Replace the `reward/exchange` stub: at the Exchange break a player can gift currency to a teammate. The sender sees the tax before sending; the receiver accepts or refuses in their own panel (send/accept handshake, with blocking rules from `coop.md`). Tax in data. The Exchange stays hidden in solo.

### How to verify

- **Manual**: in a 2P Exchange, P1 sends 50, sees the tax, P2 accepts; the wallets change as shown.
- **Automated**: sim tests for send, accept, refuse, cancel, insufficient funds and wave start during a pending gift.

### Acceptance criteria

- [ ] Given a gift accepted, then the receiver gets the amount minus the tax shown.
- [ ] Given a gift refused or cancelled, then nothing changes.
- [ ] Given a solo run, then the Exchange never appears.

### User stories addressed

- User story 43: gift currency at the Exchange (part 1)

---

## Issue 7: Exchange 2: pool for a buy, pass a weapon

**Type**: AFK
**Blocked by**: Issue 6

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

At the Exchange, players can pool currency toward one player's shop buy, and pass a weapon to a teammate for a fee (never below the tax), both through the Issue 6 handshake. Fee in data.

### How to verify

- **Manual**: P1 and P2 pool for P1's weapon buy; P2 passes a weapon to P3, who accepts.
- **Automated**: sim tests for pooling, passing with full slots, fee ≥ tax, and refusals.

### Acceptance criteria

- [ ] Given a pooled buy, then the item goes to the buyer and each contributor pays their part plus tax.
- [ ] Given a weapon pass accepted, then the weapon moves and the sender pays the fee.
- [ ] Given the receiver's slots are full, then the pass can't be sent (or follows the spec's rule).

### User stories addressed

- User story 43: pool for a buy and pass a weapon (part 2)

---

## Issue 8: Continue without Pn

**Type**: AFK
**Blocked by**: Issue 2

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

A sim action that removes a player for good (Q-064): their character stays out for the rest of the run, their wallet freezes, scaling keeps the run count, branch conditions and votes count only players still in, and revives skip them. Offered from the disconnect overlay and the pause menu, with a confirm. Recorded in replays.

### How to verify

- **Manual**: in a 3P run, unplug P3's pad, choose "continue without P3", finish the wave and vote with two players.
- **Automated**: sim tests for scaling, votes, the Exchange condition, the wipe check and replay determinism after a leave.

### Acceptance criteria

- [ ] Given a player removed, then they stay out, their wallet is frozen and scaling is unchanged.
- [ ] Given a vote or branch condition, then only remaining players count.
- [ ] Given a replay with a leave, then it reproduces the same state hashes.

### User stories addressed

- User story 47: continue without Pn
- User story 48: unplug pause (regression; the leave is offered from it)

---

## Issue 9: Balance pass: co-op economy, charges, tax and fees

**Type**: AFK
**Blocked by**: Issues 2–8

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

`/balance-pass` with headless 1–4P bot batches: XP and currency per player per wave at each player count (4P shouldn't level faster than solo), revive charge use and wipe rates, charge price, Exchange tax and fee. Proposes data changes; the user approves numbers.

### How to verify

- **Automated**: the batch report under `docs/balance/` with per-player-count curves.

### Acceptance criteria

- [ ] Given the report, then levels per wave at 2–4P are within the target range of solo.
- [ ] Given the tax and fee, then they have values in data and a rationale.

### User stories addressed

- User story 39: XP and currency scaled by player count
- User story 59: headless batch runs

---

## Issue 10: M5 couch playtest

**Type**: HITL
**Blocked by**: Issues 1–9

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

An exported playtest build and a couch session at 2–4 players covering everything in M5 plus the pause-menu checks deferred from pause Issue 8 (closing the pause and the 1 s READY, the hold or double press on Restart and Abandon, B to cancel). Then `/playtest-debrief`.

### How to verify

- **Manual**: the user plays at 2+ players and the notes are debriefed.

### Acceptance criteria

- [ ] Given the build, then it exports and passes the exported self-test.
- [ ] Given the playtest notes, then a debrief routes every finding to an owner.

### User stories addressed

- User stories 37–49: couch co-op
- User story 50: a playtest build every milestone
