# Mechanic: Meta progression and unlocks (research data, locked content, challenges)

Status: Proposed · Owner: systems-designer · Last updated: 2026-11-13

Source: M4 Issue 1 (`docs/plan/issues/m4-meta-difficulty.md`), PRD stories 32–36. Built by Issues 3, 5, 6, 7, 8; tuned by Issue 10. User decisions: **Q-114** (starters), **Q-115** (locked weapons vs recipes). Assumes Q-107 **(a)** (built that way).

## Problem it solves
Without it, runs leave nothing behind (pillar 5: "losing feels like *again!*" needs a reason). It gives goals between runs while keeping the hard rule from `characters.md`: **no permanent power. Unlocks add options, never strength.**

## Content today (counted from `game/content/base/`)
| Kind | Count | Notes |
|---|---|---|
| Characters | 4 | Baseline (balanced), Bulwark (tank), Cryo Failure (control), Overclocked (damage) |
| Base weapons (shop) | 13 | the 12 slice weapons + Auto-Shotgun (M0 test weapon, in the shop pool). **12 of 13 are a recipe parent** (each in exactly one recipe); only Auto-Shotgun is in none |
| Evolved weapons | 6 (+3 part files, `inShop: false`) | Coilgun, Rot Grinder, Napalm Lance, Gunship Drone, Shatter Baton, Cryoflare Beacon |
| Recipes | 6 | one partner per weapon in the slice |
| Mutations | 20 (10 serums, 10 implants) | 5 per strain (Cryo, Myo, Volt, Neural). **Character-exclusive:** Shard Spine (Cryo Failure), Taunt Gland (Bulwark), Discharge Coil (Overclocked), Adaptive Cortex Serum (Baseline). **Trade-offs:** Hypothermic (Cryo), Hypertrophy (Myo), Overclock (Volt), Reflex (Neural): one per strain |
| Items | 11 | rarity 1: 4 family chips, Riot Vest, Magnet Glove, Targeting Chip · rarity 2: Lockbox, Recipe Scanner, Minimalist Kit · rarity 3: Ricochet Rounds |

## 1. Research data per run

### Rules
1. Earned **once per run, at the results screen**, from the `RunResult` in `ProfileRules.Apply` (pure). Team-level: the profile gets one award, not one per player.
2. Formula (all numbers in data):
   ```
   raw    = base
          + perSlotCleared × slotsCleared        (boss slots count as slots too)
          + perSlotFailed  × slotsFailed         (hard-limit fail or boss withdraw; the run went on)
          + perBossKill    × bossesKilled        (mini-boss and biome boss, on top of the slot)
          + outcomeBonus[outcome]                (cleared / survived / lost)
   earned = round_half_up(raw × researchMultiplier[difficulty])
   if outcome = lost and slotsEnded ≥ floorMinSlotsEnded:  earned = max(earned, lostFloor)
   ```
   `slotsEnded` = cleared + failed. The slot a team wipes in counts as neither.
3. **Floor:** a lost run that finished at least 1 slot gets at least `lostFloor`. The floor is flat (not multiplied by difficulty), so an Easy run still moves.
4. **Abandoned run** (quit from pause, once pause exists; ui-ux §17 TBD): earns `raw` without the outcome bonus and **without the floor**. That way quitting is never better than playing on.
5. **Scenario runs (Q-107 (a)) and debug-tainted runs** (any `give`/`god`/`set` console command, or runner `--god`) earn **0**. The results line says why ("Scenario run · no research data"). TBD: tech-architect adds a `tainted` flag to `RunResult`.
6. Rounding: half up to an integer, once, after the multiplier. Research is an integer everywhere.

### Data homes
| Field | File | Proposal | Range | Owner |
|---|---|---|---|---|
| `research.base` | `registries/meta.json` (new) | 4 | 0–8 | systems → balance |
| `research.perSlotCleared` | same | 5 | 4–6 | same |
| `research.perSlotFailed` | same | 2 | 1–3 | same |
| `research.perBossKill` | same | 8 | 6–12 | same |
| `research.outcomeBonus` | same | `{cleared: 10, survived: 4, lost: 0}` | 8–15 / 0–6 / 0 | same |
| `research.lostFloor` | same | 10 | 8–15 | same |
| `research.floorMinSlotsEnded` | same | 1 | 1–2 | same |
| `researchMultiplier` | `registries/difficulties.json` (Issue 4) | Easy 0.75 · Normal 1.0 · Hard 1.40 (`difficulty.md` Base modes) | E 0.6–0.85 · H 1.25–1.6 (difficulty-designer's ranges; 0 allowed for a practice mode) | **difficulty-designer** |
| `runHistoryMax` | `registries/meta.json` | 20 | 10–50 | systems |

### Examples (Normal, slice: 7 slots = W1, W2, choice 1, Warden, W4, choice 2, Lockdown AI)
| Run | Calculation | Earned |
|---|---|---|
| Wipe in W1 | 4 (no slot ended, no floor) | 4 |
| Wipe in W2 | 4 + 5 = 9 → floor | 10 |
| Wipe at the Warden | 4 + 3×5 = 19 | 19 |
| Wipe at the Lockdown AI | 4 + 6×5 + 8 = 42 | 42 |
| Survived (AI withdrew) | 4 + 6×5 + 2 + 8 + 4 = 48 | 48 |
| Cleared | 4 + 7×5 + 2×8 + 10 = 65 | 65 (Hard 91, Easy 49) |

### Target pacing (balance-analyst checks in Issue 10)
| Target | Slice (~12 min runs) | Full game (~35 min runs) |
|---|---|---|
| Earn rate | ~5 / min on a clear; an early wipe ~3–4 / min. **Guard: floor per minute < clear per minute** | ~5 / min (≈ 21 slots + 6 bosses ≈ 170 per clear). Same per-minute rate, so costs are priced **in minutes of play** |
| First research unlock (cheapest, 25) | after run 2–3 (~25–35 min) | — |
| Overclocked (100) | run 4–6 for a new player (~1 h); 2 clears | launch characters: TBD when the roster exists |
| Everything research can buy in the slice (310) | 8–12 runs (~1.5–2.5 h) | — |
| Cold Storage challenge | 1–3 deliberate attempts | — |

Assumption: a new player's first 5 runs average ~20–30 (wipes around the Warden and W4), later runs ~45–65.

## 2. What's locked

### Unlock rule (data)
Each character, base weapon, mutation and item file may carry an `unlock` block. If it's missing, the content **starts unlocked**.
```json
"unlock": { "type": "research", "cost": 100 }
"unlock": { "type": "challenge", "challenge": "challenge/cold-storage" }
```
- Types are a registry (`registries/unlock-types.json`: `start`, `research`, `challenge`); a new type = a row + plug-in.
- **Not lockable:** Evolved weapons and recipes. A recipe is available when both parents are. Lint error if an Evolved weapon has an `unlock` block.
- **Exclusive mutations** follow their character: available when the character is unlocked (and their own rule, normally `start`, passes).
- **Snapshot:** `WorldSetup.Available` (the set of available IDs) is built from the profile at run start and recorded in the replay. Shop, level picks, starting picks, item picks, branch rewards, the special shop's recipe card, recipe hints and select read only the snapshot. It never changes mid-run.

### Lint rules (content validator; Issue 6)
| Rule | Severity |
|---|---|
| Every `startingWeapons` entry of every character is `start` | error |
| Every recipe has both parents `start` (fresh profile reaches every recipe) | warning (becomes an error if Q-115 (a) is approved) |
| Every strain has ≥ 3 `start` non-exclusive mutations | error |
| For each `start` character: ≥ 3 offerable implants and ≥ 3 offerable serums (starting picks, §2.1 of `progression.md`) | error |
| `unlock.challenge` names an existing challenge; every challenge unlocks ≥ 1 ID | error |
| `research.cost` > 0 | error |

### Characters (conflict, see Q-114)
| Character | Role | Rule (recommended, Q-114 (a) = Q-070 + PRD) |
|---|---|---|
| Baseline | balanced | starts unlocked |
| Bulwark | tank | starts unlocked |
| Cryo Failure | control | **challenge** `challenge/cold-storage` (§3) |
| Overclocked | damage | **research 100** (80–150) |

Why this split: Cryo Failure's challenge teaches the Cryo strain, which is her whole identity. Overclocked by research is the "you'll get there" goal. Flare Pistol (Overclocked's starter) stays unlocked for everyone.

### Weapons, mutations, items (fresh profile)
| ID | Kind | Rule | Cost (range) | Why this one |
|---|---|---|---|---|
| `weapon/auto-shotgun` | weapon | research | 30 (25–45) | The **only base weapon outside every recipe**, so locking it keeps all 6 recipes reachable. Locking ~3 conflicts with recipe reachability: **Q-115** |
| `mutation/hypothermic-serum` | serum, Cryo | research | 25 (20–40) | All four trade-off serums: a fresh profile sees pure upgrades only, and trade-offs (sidegrades by definition) arrive as options. One per strain, so each strain keeps 3+ |
| `mutation/hypertrophy-serum` | serum, Myo | research | 25 (20–40) | same |
| `mutation/overclock-serum` | serum, Volt | research | 25 (20–40) | same |
| `mutation/reflex-serum` | serum, Neural | research | 25 (20–40) | same |
| `item/minimalist-kit` | item, r2 | research | 35 (25–50) | a rule item that defines a named build (pillar 3), not a stat chip |
| `item/ricochet-rounds` | item, r3 | research | 45 (35–60) | same; the only rarity 3 |
| (implicit) Shard Spine, Discharge Coil | exclusive implants | follow Cryo Failure / Overclocked | — | no own rule |
| **Total research catalogue** | | | **210** here + Overclocked 100 = **310** | |

**Reachability check (fresh profile, Baseline or Bulwark):**
| Strain | Still offered | Set bonuses |
|---|---|---|
| Cryo | Coolant, Frost Treads, Cryo-Lattice | 2 and 3 reachable (serums re-offer and stack) |
| Myo | Adrenal, Spring Tendons, Reactive Plating (+ Taunt Gland for Bulwark) | yes |
| Volt | Galvanic, Ionized, Synapse Relay | yes |
| Neural | Focus, Hydra Gland, Targeting Eye (+ Adaptive Cortex for Baseline) | yes |
- Implants offerable: 7 (Bulwark 8); serums: 5 (Baseline 6). Starting picks are fine.
- Recipes: 6 of 6. Elements: all 4, every reaction reachable. Aimed weapons: all 5 + 3 hybrids.
- Starter kits (SMG, Bone Saw, Adaptive Cortex, Taunt Gland) are all `start`.
- Watch: the serum pool drops from 10 to 6, about 40% fewer (balance-analyst: offer variety in the first runs). The special shop's item floor (`minItemRarity` 2) leaves 2 items (Lockbox, Recipe Scanner). TBD (balance): the empty card slots fall back to weapons.

## 3. The first challenge: **Cold Storage**

| Field | Value |
|---|---|
| ID / plug-in | `challenge/cold-storage` · plug-in `challenge/boss-kill-with-build` |
| Text | "Defeat the Warden Unit while you have the Cryo 2-set bonus." |
| Exact condition | `RunResult` has a slot whose wave is `wave/warden-unit` with result **Cleared** (killed, not withdrawn), and in that slot's end snapshot **any player** has `strainCounts["strain:cryo"] ≥ 2`. Any difficulty, any player count, any character. Scenario and tainted runs are skipped |
| Params (data, `challenges/cold-storage.json`) | `{ "boss": "wave/warden-unit", "strainAtLeast": { "strain": "strain:cryo", "count": 2 } }`. Optional plug-in params for later challenges: `role`, `character`, `onlyMode`, `minDifficulty` |
| Unlocks | `character/cryo-failure` (her file holds `unlock.challenge`). Shard Spine comes with her |
| Single run? | Yes. Progress display: **best Cryo count held at a Warden kill**, "Best: Cryo 1/2" (0 before any Warden kill). Stored as the plug-in's `progress: {"best": n}` |
| Doable from a fresh profile | Cryo sources stay unlocked (Coolant Serum, Frost Treads, Cryo-Lattice; Cryo Grenade, Cryo Mine Layer). Two cryo picks across the starting implant, the starting serum and level picks up to W3, plus the free reroll token. Target (balance): ≥ 50% success per deliberate attempt for a bot that favours Cryo; it may happen by accident, and that's fine |
| On completion | Evaluated once, at run end (Apply), after research. It completes once; results line "Challenge complete: Cold Storage · Cryo Failure unlocked" + toast; the tile gets a "new" badge |

Why this one: it reads directly from the run result (no counters), it doesn't depend on player count (a "freeze N enemies" counter would), and it teaches strains (differentiator 2) by previewing the character it unlocks. Rejected alternatives: "freeze 150 enemies in a run" (`cryo-failure.md` TBD) needs a counter that scales with spawn count; "clear Biome 1 holding 4 weapons" (`overclocked.md` TBD) is incidental for most players.

**`RunResult` needs (Issue 3):** per slot `{wave, role, result, players[]: {character, strainCounts, weapons[{id, tier}], up}}`, snapshotted at that slot's wave end (the build can't change during a fight). Plug-in contract: `Evaluate(runResult, state, params) → (state, completed)` and `Progress(state, params) → (current, target)`. Contract test per `docs/tech/extending.md`.

## 4. Profile fields (v2, Issue 3)
| Field | Type | Notes |
|---|---|---|
| `version` | int | 2 (v1 → v2 migration) |
| `researchData` | int | balance (exists in v1); never negative |
| `researchEarnedTotal` | int | lifetime; migration sets it to the v1 balance |
| `unlocks` | string[] | exists. **Only bought or challenge-granted IDs**; `start` content is derived from data, never stored |
| `challenges` | map id → `{completed, completedOn, progress}` | `progress` is a JSON object owned by the plug-in |
| `newUnlocks` | string[] | for the "new" badge in select and the Lab; cleared when seen |
| `runHistory` | last `runHistoryMax` summaries | `{date, simVersion, difficulty, playerCount, characters[], outcome, slotsCleared, slotsFailed, bossesKilled, ticks, research}`; for the balance-analyst's runs-to-unlock |
| `runsEnded`, `runsCleared` | int | lifetime counters (history is capped) |
| `discoveredRecipes`, `seenWaveTypes`, `settings` | — | unchanged |

**Q-102 (dormant IDs):** unknown IDs in `unlocks`, `challenges`, `newUnlocks` and `runHistory` are kept and written back. Research spent on content that is now missing is not refunded; it comes back with the add-on. A challenge whose plug-in is missing keeps its progress and isn't evaluated. Rule changes in updates **never revoke**: an ID in `unlocks` stays unlocked even if its rule changes; content that becomes `start` is simply free (no refund).
**Q-107 (scenario runs, built as "no profile change"):** `Apply` returns the profile unchanged: no research, no challenge progress, no history entry, no counters. The replay still saves. Debug-tainted runs follow the same path.
**Debug commands (Issue 6–8):** `research add <n>`, `unlock <id>`, `lock <id>`, `challenge complete <id>`, `challenge reset <id>`, `profile fresh` (to a temp profile; never overwrites the real one without confirm).

## 5. Co-op (rule 5)
The profile is **per install** (couch co-op shares one machine). Everything here is profile-wide.
| | 1P | 2P | 3P | 4P |
|---|---|---|---|---|
| Research | one award per run, same formula | same; **no player-count factor** (difficulty already scales per count, so outcomes are comparable) | same | same |
| Challenge credit | the player | **any** player meeting the condition completes it for the profile; results name who ("P3 completed Cold Storage") | same | same |
| Locked characters | not pickable | not pickable by anyone; duplicates allowed, so every slot still has a choice | same | same |
| Out at 0 HP | — | an out player's build still counts in the boss-slot snapshot (they hold it) | same | same |
| "Continue without Pn" | — | the run's research is unaffected; the dropped player's snapshots stay in earlier slots | same | same |
| Spending | the Lab, any connected device (Q-105) | same; one shared balance | same | same |
4P makes Cold Storage easier (4 builds can qualify). That's accepted, because an unlock is an option, not power.

## Player-facing explanation
"Every run earns research data, even a loss. Spend it in the Lab on new subjects, serums and gear. Some subjects only break out when you pull off a challenge."

## Interactions (meta only; no new tags, stats or in-run mechanics, so nothing is added to `interactions.md`)
| Interacts with | How | Guard / cap |
|---|---|---|
| Shop, level picks, starting picks, item picks, branch rewards, special-shop recipe card | filtered by `WorldSetup.Available` | pool-size lint (§2); fewer than needed → "show what there is" (existing rule) |
| Recipe hints, Recipe Scanner, fusion | a recipe exists only when both parents are available | Evolved and recipes not lockable |
| Exclusive mutations | available with their character | — |
| Character select, Random | locked shown with condition + progress; Random picks unlocked only | ui-ux §6 |
| Difficulty | `researchMultiplier` | floor not multiplied; `difficulty.md` check: expected research per run on a mode ≥ the mode below (no farming Easy) |
| Replays | snapshot recorded; a replay never reads the current profile | replay verify |
| Debug console | can grant locked content in a run | taints the run → 0 research, no challenge progress |
| Add-on packs | their own `unlock` blocks and challenges; dormant IDs | Q-102 |

**Degenerate cases (meta):** farming the floor with fast wipes (floor needs 1 finished slot; floor/min < clear/min); farming Easy (×0.75; difficulty-designer's ordering check); farming scenarios or debug (0); quit-farming (no floor, no bonus). In runs: none, because locked content is sidegrades and rule items. **Balance-analyst check:** no locked ID strictly beats an unlocked alternative.

## Cost
Code M (profile v2, Apply, unlock snapshot, one challenge plug-in, Lab) · UI M (Lab, locked tiles, results line) · content S (8 `unlock` blocks, 1 challenge file, `meta.json`) · art S (lock icon, "new" badge) · testing M (seed sweep: no locked ID offered).

## Alternatives considered
- Research per player: rejected. There is one profile per install, and 4P would farm 4×.
- Lock Evolved weapons separately: rejected (fusion is the differentiator; hint dead ends).
- A research fallback for the challenge character: not in M4 (TBD after playtest).

## Open / TBD
- **Q-114** (user): starter count. **Q-115** (user): locked weapons vs recipe reachability. Under Q-114 (b), all 4 become `start`, Overclocked's cost is removed and Cold Storage instead unlocks Hypothermic Serum (it then leaves the research list).
- TBD (tech-architect): `tainted` and `abandoned` on `RunResult`; per-slot build snapshot.
- TBD (balance-analyst): every number above against the pacing targets; the special-shop item floor after locks; Cold Storage success rate.
- TBD (full game): Q-046 says "4, one per role", but roles are now 5 with `role/balanced`. Settle with the launch roster.
- Follow-up (systems, after approval): point the "Unlock condition" rows in `overclocked.md` and `cryo-failure.md` here.

## Review notes

### 2026-11-14 qa-lead (M4 QA plan, `docs/qa/test-plans/m4-meta-difficulty.md`)
Spec gaps (proposals in the plan; none needs a new user question):
- **G01** Newer-version save: Issue 3 and the in-build loader use a fresh default profile (read-only); ui-ux §20.4/§20.5 show the player's own total. Proposal: best-effort read of known v2 fields, read-only; defaults only if unreadable; settings apply live, unsaved, one notice.
- **G02** Rounding: `round_half_up(raw × m)` in `double` misses half cases (Easy 0.70 × 45 = 31.4999… → 31, not 32). Proposal: fixed-point multipliers (‰ int), `earned = (raw × m‰ + 500) / 1000`.
- **G03** The flat floor can out-earn play: on Easy, "clear W1, die in W2" (~10 per 2–3 min with menus) is about the clear rate (~4/min); a practice mode (×0) still pays 10 on a loss and 0 on a clear. Proposal: check the floor/min guard per mode with menu time (Issue 10); options `floorMinSlotsEnded` 2 or floor × multiplier.
- **G04** "Never revoke" hole: `start` content isn't stored, so an update that adds an `unlock` block to it takes it away. Proposal: release-diff lint + migration grant.
- **G05** Snapshot default: absent `Available` = everything (golden, pre-M4 replays, runner default); runner `--unlocks all|fresh|<file>`.
- **G09** Cold Storage: call the same sim query that grants the set bonus, not raw `strainCounts`, so the text and the check can't drift.
- **G10** `ProfileRules.Unlock` reasons: add already unlocked, unknown/dormant, `start`, save failed. Atomic = new profile → save → swap; on failure nothing is spent.
- **G11** Taint: a `taints` flag on every console command (default true; read-only commands false) instead of a give/god/set list.
- **G12** State that a crash or Alt-F4 mid-run applies nothing, and that results saves before the count-up.
- **G13** Pool lint: run the ≥ 3 implants/serums rule for every character against "fresh + that character", not only `start` characters.
