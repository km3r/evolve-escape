# Core loop

Status: Draft (direction decided 2026-11-03; numbers are proposals) · Owner: systems-designer · Last updated: 2026-11-03

## Setting in one line
You are escaped **test subjects** fighting your way out of a research facility: through Containment, the Overgrown Labs and the Core (names are placeholders). Mutations are serums and implants; weapons are stolen guns, lab tools, bio-weapons and tech.

## Loops at every scale
| Scale | Loop | Length |
|---|---|---|
| Moment | move, dash, aim / let autos work, read telegraphs, grab currency | seconds |
| Wave | one objective (see below) against ramping spawns | ~30–90 s (variable by type) |
| Between waves | level-up picks (stat or mutation, alternating) → shop (buy, combine, fuse) → (at choice points) vote on the next branch → ready up | ~30–60 s |
| Biome | 6 waves with 2 choice points (decided, Q-037): a mini-boss wave mid-biome and a biome boss at the end | ~10 min |
| Run | 3 biomes; the third biome's boss is the final boss | ~30 min |
| Between runs | unlocks only (characters, weapons, items, mutations, difficulty): **no permanent power** | — |

## Run outline (decided, Q-037)
```
BIOME 1  Containment
  W1  W2  [CHOICE]  W3  MINI-BOSS (inside a wave)  W4  [CHOICE]  W5  BIOME BOSS
BIOME 2  Overgrown Labs   (same shape)
BIOME 3  Core             (same shape; biome boss = FINAL BOSS)
Shop after every wave. Special shops appear as choice-point rewards.
```
18 waves per run (each biome: W1–W5 plus the mini-boss wave) and 3 biome boss fights, which fits the ~30 min target (balance-analyst to check against wave lengths).

## Wave types (mixed objectives, decided)
Each wave has one objective. Length depends on the type; untimed types have a soft time limit, after which spawns ramp hard, so no wave drags on.

| Type | Goal | Ends when | Co-op angle |
|---|---|---|---|
| **Survive** | stay alive | timer (30–60 s) | baseline |
| **Purge** | kill a quota (horde) | quota met | rewards wide auto builds |
| **Hunt** | kill a marked elite (or several) | target(s) dead | rewards burst / aimed builds |
| **Hold** | stand in a zone that charges up | zone full | split up or stack: positioning |
| **Lockdown** | close spawn vents by damaging them | all vents shut | aimed weapons close vents from range |
| **Escape** | reach the exit while the arena seals behind you | everyone out (or timer) | move as a group |

Wave **modifiers** (fog, alarms that speed enemies up, power cuts, double currency) can roll on top of any type. Likely more common at higher difficulty.

## Choice points (decided: fixed points; vote, ties random)
At fixed points in each biome, players vote between 2–3 branches for the next wave. Each branch shows its **wave type** and its **reward**:

| Branch reward | What you get | Usually paired with |
|---|---|---|
| **Special shop** | a shop with rare stock / fusion discounts after the wave | a tougher wave (elite modifier) |
| **Bonus item** | a free item (from a small pick) | Hunt or Lockdown |
| **Extra money** | +currency this wave | Purge |
| **Extra XP** | +XP (more mutation picks) | Survive with a modifier |
| **Normal** | nothing extra, but a safer wave | Survive |
| **Exchange** | a normal shop **plus trading** between players (taxed; `coop.md`) | any |

Voting: each player picks on a short timer (~10 s); majority wins and ties are broken randomly. Undecided players don't count.

## Shop (decided: every wave + special shops)
- After every wave, all players shop at the same time in their own panel, with per-player wallets.
- Actions: buy, sell, reroll (cost rises with each use), lock an offer, **fuse** two owned weapons.
- **Special shops** (choice-point reward) have rare stock and cheaper fusions.
- **Stock (decided, Q-016):** weapons plus a moderate number of items: some plain stat items, some build-defining rule items. Fewer and chunkier than Brotato's.
- Trading between players happens only at the **Exchange** branch, and it's taxed (`coop.md`).

## Drops and progression inside a run (decided)
- **XP goes to every player equally on each kill**, with nothing to pick up. Nobody falls behind on levels; support builds aren't punished.
- **Currency drops as pickups** and is per player (whoever collects it). Uncollected currency gets pulled in at wave end.
- **Shared team pickups:** heals for everyone nearby, rerolls (Q-008). Revive charges are never dropped; see below.
- Level-ups alternate between a stat pick and a mutation pick (serum or implant), made between waves (`progression.md`).

## Healing (decided: all four sources)
1. **Stats:** HP regen and lifesteal (build investment).
2. **Heal pickups:** occasional drops, more from elites.
3. **Partial heal between waves:** a fixed part of max HP returns at each shop (proposal: 25%), so mistakes don't snowball.
4. **Support builds** heal teammates (`coop.md`).

## Going down and reviving (decided)
- At 0 HP a player is **out**.
- **Mid-wave revive costs a team revive charge.** A teammate stands next to the downed player and channels briefly. Channel time ~2 s (proposal). Charges are a **run-wide team pool** that never refills on its own (decided, Q-038): **1 / 2 / 3 / 3** at the start for 1 / 2 / 3 / 4 players. Extra charges are expensive buys, sold mainly at special shops.
- **Fallback:** anyone not revived comes back at wave end and spectates until then (Q-017).
- **Wipe:** everyone out at the same time ends the run.

## Run economy levers (tuned by balance-analyst)
Currency per enemy and per wave type · shop price growth · reroll cost growth · sell-back ratio · fusion cost · revive charge price · choice-point reward sizes · partial-heal amount.

## Review notes

### 2026-11-03 whole-design review: **Revise** (full report: `docs/reviews/2026-11-03-whole-design.md`)
- Run length is ~35–41 min vs ~30 (Q-050). Between-wave flow is overloaded for 4 players: no pick order, slow-player rule or cap (Q-051).
- Co-op XP/currency: full XP × 2.6× spawns → ~28 levels at 4P; currency ≈ 0.65× (Q-052).
- "Everyone out" in Escape collides with Out = 0 HP; rename to "everyone exits". Do out players count toward Escape/Hold completion?
- Define wave-end order: returning player's HP, partial heal, uncollected currency, several level-ups from one wave.
- Soft limits that ramp hard create death spirals; prefer shrinking rewards. Check whether Extra XP / Special shop branches dominate.
- Solo revive charge has no use; who pays for bought team charges; shared reroll pickups (Q-054).
