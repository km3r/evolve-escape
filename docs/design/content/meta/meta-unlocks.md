# Mechanic: Meta progression and unlocks (research data, locked content, challenges)

Status: Proposed · Owner: systems-designer · Last updated: 2026-12-30

Source: M4 Issue 1 (`docs/plan/issues/m4-meta-difficulty.md`), PRD stories 32–36. Built by Issues 3, 5, 6, 7, 8; tuned by Issue 10. User decisions (2026-11-14): **Q-114** all 4 current characters start; two new characters (Triage, Sightline) are the character unlocks. **Q-115** lock only Auto-Shotgun for now; what gets locked is decided on design grounds (§2.1), not recipe reachability. Assumes Q-107 **(a)** (built that way).

> **Changed 2026-12-30 (Q-230):** serums and implants open with their step of the ladder, so none are bought or won any more: the 8 trade-off serums lost their locks and Cold Storage is gone. Steady Hand and Outbreak now ask for a weapon (`challenge/boss-kill-with-weapons`: aimed, Toxic), because strains don't exist on Easy to Hard. The profile keeps the beaten steps (`stepsBeaten`). Tables below are from before.

## Problem it solves
Without it, runs leave nothing behind (pillar 5: "losing feels like *again!*" needs a reason). It gives goals between runs while keeping the hard rule from `characters.md`: **no permanent power. Unlocks add options, never strength.**

## Content today (counted from `game/content/base/`)
| Kind | Count | Notes |
|---|---|---|
| Characters | 4 + 2 for M4 | Baseline (balanced), Bulwark (tank), Cryo Failure (control), Overclocked (damage); **new (Proposed):** Triage (support, `content/characters/triage.md`), Sightline (damage, aimed, `sightline.md`) |
| Base weapons (shop) | 13 | the 12 slice weapons + Auto-Shotgun (M0 test weapon, in the shop pool). 12 of 13 are a recipe parent; only Auto-Shotgun is in none |
| Evolved weapons | 6 (+3 part files, `inShop: false`) | Coilgun, Rot Grinder, Napalm Lance, Gunship Drone, Shatter Baton, Cryoflare Beacon |
| Recipes | 6 | one partner per weapon in the slice |
| Mutations | 20 (10 serums, 10 implants) + 2 for M4 | 5 per strain (Cryo, Myo, Volt, Neural). **Character-exclusive:** Shard Spine (Cryo Failure), Taunt Gland (Bulwark), Discharge Coil (Overclocked), Adaptive Cortex Serum (Baseline); **new:** Stim Injectors (Triage, Myo, Arms), Spotter Lens (Sightline, Neural, Head). **Trade-offs:** Hypothermic (Cryo), Hypertrophy (Myo), Overclock (Volt), Reflex (Neural): one per strain |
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
4. **Abandoned run** (quit from pause, once pause exists; ui-ux §17 TBD): earns `raw` without the outcome bonus and **without the floor**. **Any run that ended no slot (cleared or failed) earns 0** (Q-134, user 2026-11-17), so restarting at the starting picks pays nothing. That way quitting is never better than playing on.
5. **Scenario runs (Q-107 (a)) and debug-tainted runs** (any `give`/`god`/`set` console command, or runner `--god`) earn **0**. The results line says why ("Scenario run · no research data"). TBD: tech-architect adds a `tainted` flag to `RunResult`.
6. Rounding: half up to an integer, once, after the multiplier. Research is an integer everywhere.

### Data homes
| Field | File | Proposal | Range | Owner |
|---|---|---|---|---|
| `research.base` | `registries/meta.json` (new) | **0** (Q-134, user 2026-11-17: no starting research) | 0–8 | systems → balance |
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
| Triage (80), the first character unlock | run 4–5 saving for it (~30 min); **≤ run 8 (~1 h) even if the 25s are bought first**. The Lab lists Triage as the headline goal (ui-ux §20) | launch characters: TBD (roster; Q-119) |
| Everything research can buy in the slice (265) | 8–10 runs (~1.25–2 h) | — |
| Steady Hand (Sightline) | 1–3 deliberate attempts once the player tries it; typically met in the first 1.5 h | — |
| Cold Storage (Hypothermic Serum) | 1–3 deliberate attempts | — |
| Variety target | a new player has 4 characters on run 1 and a new character within ~1 h, either path | — |

Assumption: a new player's first 5 runs average ~20–30 (wipes around the Warden and W4), later runs ~45–65.

## 2. What's locked

### Unlock rule (data)
Each character, base weapon, mutation and item file may carry an `unlock` block. If it's missing, the content **starts unlocked**.
```json
"unlock": { "type": "research", "cost": 100 }
"unlock": { "type": "challenge", "challenge": "challenge/cold-storage" }
```
- Types are a registry (`registries/unlock-types.json`: `start`, `research`, `challenge`); a new type = a row + plug-in.
- **Not lockable:** Evolved weapons and recipes. Lint error if an Evolved weapon has an `unlock` block.
- **Recipes follow their parents (Q-115):** a recipe is available only when **both** parents are. A recipe with a locked parent is simply unavailable until it unlocks: no hint, no Recipe Scanner reveal, no special-shop recipe card, no buy-fuse. A weapon's hint **never points to a locked partner**; with no available partner the card shows no hint. Unlocking the parent makes the recipe appear (a bonus, shown on the unlock toast as "+ new recipe").
- **Exclusive mutations** follow their character: available when the character is unlocked (and their own rule, normally `start`, passes).
- **Snapshot:** `WorldSetup.Available` (the set of available IDs) is built from the profile at run start and recorded in the replay. Shop, level picks, starting picks, item picks, branch rewards, the special shop's recipe card, recipe hints and select read only the snapshot. It never changes mid-run.

### Lint rules (content validator; Issue 6)
| Rule | Severity |
|---|---|
| Every `startingWeapons` entry of every character is `start` | error |
| Recipes unavailable on a fresh profile (a parent not `start`) | **warning that lists them** (recipe + locked parent), never an error (Q-115) |
| Every strain has ≥ 3 `start` non-exclusive mutations | error |
| For **every** character, against "fresh profile + that character" (G13): ≥ 3 offerable implants and ≥ 3 offerable serums (starting picks, §2.1 of `progression.md`) | error |
| Every locking rule in §2.1 that data can check: element, mode-per-family and strain-set floors | error |
| `unlock.challenge` names an existing challenge; every challenge unlocks ≥ 1 ID | error |
| `research.cost` > 0 | error |

### Characters (Q-114 decided)
| Character | Role | Rule |
|---|---|---|
| Baseline | balanced | starts unlocked |
| Bulwark | tank | starts unlocked |
| Cryo Failure | control | starts unlocked |
| Overclocked | damage | starts unlocked |
| **Triage** (new) | support | **research 80** (70–120) |
| **Sightline** (new) | damage (aimed) | **challenge** `challenge/steady-hand` (§3) |
| **Meltdown** (Q-220, Proposed) | tank | **research 80** |
| **Carrier** (Q-220, Proposed) | control | **challenge** `challenge/outbreak`: beat the Warden Unit with the Toxin 2-set (same rule as §3) |
| **Medic Specimen** (Q-220, Proposed) | support | starts unlocked (Q-119: a starter per role) |
| **Swarm Host** (Q-220, Proposed) | control | **research 120** |
| **Twin** (Q-220, Proposed) | support | **research 100** |
| **The Gambler** (Q-220, Proposed) | balanced | challenge **High Roller**: end a wave holding 150 currency |
| **Breaker** (Q-220, Proposed) | damage | challenge **Bare Hands**: defeat the Warden Unit while a player holds only melee weapons |

Why this split: Sightline's challenge teaches hand-aimed play and the Neural strain, which is her whole identity (differentiator 1), and previews her. Triage by research is the "you'll get there" goal; a support is the role a fresh roster lacks, so the cost sits at the bottom of the range (80) to land within ~1 h whatever the player buys first. Their starters (Spore Pod, Railgun) stay unlocked for everyone; exclusives (Stim Injectors, Spotter Lens) follow their character.

### 2.1 What gets locked: the principle (Q-115)
Recipe reachability is **not** a criterion: a locked parent just hides its recipes until it unlocks (§2 unlock rule). Content is lockable when it passes **all** of these:
| # | Rule | Why |
|---|---|---|
| 1 | **Sidegrade, not power.** A trade-off, a rule changer or a variant; never strictly better than an unlocked alternative (balance check) | no permanent power (`characters.md`) |
| 2 | **Teach later.** Its value depends on something a first run doesn't teach yet: giving something up (trade-off serums), build rules (slot planning: Minimalist Kit), rarity 3, a second weapon of a role the fresh pool already covers | pillar 5: run 1 reads clearly |
| 3 | **The fresh pool stays whole.** Every element, auto and aimed in ≥ 2 families each, every strain's 2- and 3-set, every starter kit (lint, §2) | differentiators 1 and 2 on run 1 |
| 4 | **Variety in the goals.** Locks spread across kinds (character, weapon, serum, item); at most ~25% of any one pool locked | each unlock feels different |

Applied today: Auto-Shotgun passes as a variant (a second close-range firearm auto next to the SMG; rule 2). Further weapon locks wait for more weapons (user, Q-115 "for now"); when they come, they're picked by these rules, and the lint warning lists the recipes they hide.

### Weapons, mutations, items (fresh profile)
| ID | Kind | Rule | Cost (range) | Why this one (§2.1) |
|---|---|---|---|---|
| `weapon/auto-shotgun` | weapon | research | 30 (25–45) | a variant of a role the fresh pool covers (SMG); no recipe hidden |
| `mutation/hypothermic-serum` | serum, Cryo | **challenge** `challenge/cold-storage` | — | trade-off (rule 2); Cold Storage keeps teaching the Cryo strain now that Cryo Failure starts |
| `mutation/hypertrophy-serum` | serum, Myo | research | 25 (20–40) | trade-off serums: a fresh profile sees pure upgrades; one per strain, so each strain keeps 3+ |
| `mutation/overclock-serum` | serum, Volt | research | 25 (20–40) | same |
| `mutation/reflex-serum` | serum, Neural | research | 25 (20–40) | same |
| `mutation/accelerant-serum` | serum, Pyro | research | 25 | same (Q-220) |
| `mutation/mutagen-serum` | serum, Toxin | research | 25 | same (Q-220) |
| `mutation/brood-serum` | serum, Hive | research | 25 | same (Q-220) |
| `mutation/donor-serum` | serum, Cardio | research | 25 | same (Q-220) |
| `item/minimalist-kit` | item, r2 | research | 35 (25–50) | a rule item that defines a named build (pillar 3), not a stat chip |
| `item/ricochet-rounds` | item, r3 | research | 45 (35–60) | same; the only rarity 3 |
| (implicit) Stim Injectors, Spotter Lens, Core Breach, Incubator, Carapace Nest, Jackpot Gland, Synced Cortex, Wrecking Knuckles | exclusive implants | follow Triage / Sightline / Meltdown / Carrier / Swarm Host / The Gambler / Twin / Breaker | — | no own rule |
| **Total research catalogue** | | | **285** here + Triage and Meltdown 80 each + Swarm Host 120 + Twin 100 = **665** (was 265 before Q-220) | |

**Pool check (fresh profile, any of the 4 starters):**
| Strain | Still offered | Set bonuses |
|---|---|---|
| Cryo | Coolant, Frost Treads, Cryo-Lattice (+ Shard Spine for Cryo Failure) | 2 and 3 reachable (serums re-offer and stack) |
| Myo | Adrenal, Spring Tendons, Reactive Plating (+ Taunt Gland for Bulwark) | yes |
| Volt | Galvanic, Ionized, Synapse Relay (+ Discharge Coil for Overclocked) | yes |
| Neural | Focus, Hydra Gland, Targeting Eye (+ Adaptive Cortex for Baseline) | yes |
- Implants offerable: 7, plus the character's own exclusive implant (Bulwark, Cryo Failure, Overclocked 8); serums: 5 (Baseline 6). Starting picks are fine. Unlocked Triage / Sightline: 8 implants each.
- Recipes: 6 of 6 today (informational only; the lint warning lists any hidden one). Elements: all 4, every reaction reachable. Aimed weapons: all 5 + 3 hybrids.
- Starter kits (SMG, Bone Saw, Flare Pistol, Spore Pod, Railgun; the exclusives) are all `start`.
- Watch: the serum pool drops from 10 to 6, about 40% fewer (balance-analyst: offer variety in the first runs). The special shop's item floor (`minItemRarity` 2) leaves 2 items (Lockbox, Recipe Scanner). TBD (balance): the empty card slots fall back to weapons.

## 3. Challenges: **Steady Hand** and **Cold Storage**
Both use **one plug-in**, `challenge/boss-kill-with-build`, with different data: the second challenge is a data file, not code (rule 9).

| Field | Steady Hand | Cold Storage |
|---|---|---|
| ID | `challenge/steady-hand` | `challenge/cold-storage` |
| Text | "Defeat the Warden Unit while a player has the Neural 2-set bonus." | "Defeat the Warden Unit while a player has the Cryo 2-set bonus." |
| Params (`challenges/<id>.json`) | `{ "boss": "wave/warden-unit", "set": "strain:neural#2" }` | `{ "boss": "wave/warden-unit", "set": "strain:cryo#2" }` |
| Unlocks | `character/sightline` (her file holds `unlock.challenge`); Spotter Lens comes with her | `mutation/hypothermic-serum` |
| Fresh-profile sources | Focus Serum (re-offers, stacks), Hydra Gland, Targeting Eye (rare); aimed weapons for the Neural 2 bonus to matter. Reflex stays locked; Adaptive Cortex counts for Baseline | Coolant Serum, Frost Treads, Cryo-Lattice (+ Shard Spine for Cryo Failure); Cryo Grenade, Cryo Mine Layer |
| Progress | "Best: Neural 1/2" | "Best: Cryo 1/2" |

**Shared rules (the plug-in):**
| Field | Value |
|---|---|
| Exact condition | `RunResult` has a slot whose wave is `params.boss` with result **Cleared** (killed, not withdrawn), and in that slot's end snapshot **any player's** `activeSets` contains `params.set`. Any difficulty, player count and character. Scenario and tainted runs are skipped |
| Reads (G20) | `RunResult` only: slot `wave`, `result`, per-player **`activeSets`** (new: set keys `<strain>#<tier>`, e.g. `strain:neural#2`, written at the snapshot by the **same sim query that grants the bonus**, so text and check can't drift, G09) and `strainCounts` (progress display only). No hard-coded count: the set key names the tier |
| Single run? | Yes. Progress = **best count of that strain held at a boss kill** (0 before any kill), stored as `progress: {"best": n}`, target = the key's tier |
| Doable | Two picks of the strain across the starting implant, the starting serum and level picks up to W3, plus the free reroll token. Target (balance): ≥ 50% success per deliberate attempt for a bot that favours the strain; by accident is fine (balance measures Steady Hand's by-accident rate) |
| On completion (G21) | Evaluated once at run end (Apply), after research; completes once. Results line + toast name what comes along: "Challenge complete: Steady Hand · Sightline unlocked + Spotter Lens" (research unlocks likewise: "Triage unlocked + Stim Injectors"; a weapon adds "+ new recipe"). Several completions in one run: one line and one toast each, in challenge-registry order (data order). "New" badge on each tile. Card layout, focus and toast queue timing: ui-ux §20 |
| Debug (G21) | `challenge reset <id>` clears progress and the completed flag only, **never revokes** the unlock; completing it again grants nothing and shows no toast. `lock <id>` relocks (debug only) |
| Optional params (later challenges) | `role`, `character`, `onlyMode`, `minDifficulty` |

Why these: they read straight from the run result (no counters), don't depend on player count, and teach strains (differentiator 2) by previewing what they unlock. Steady Hand previews Sightline's aimed identity. Cold Storage stays (it already existed) and now unlocks the Cryo trade-off serum; if M4 scope needs one challenge only, drop Cold Storage and Hypothermic returns to research 25. Rejected: "freeze 150 enemies" (a counter that scales with spawns), "clear Biome 1 holding 4 weapons" (incidental), "beat the Warden holding only aimed weapons" (the plug-in would need weapon tags from content, not only `RunResult`; revisit if wanted).

**`RunResult` needs (Issue 3):** per slot `{wave, role, result, players[]: {character, strainCounts, activeSets, weapons[{id, tier}], up}}`, snapshotted at that slot's wave end (the build can't change during a fight). Plug-in contract: `Evaluate(runResult, state, params) → (state, completed)` and `Progress(state, params) → (current, target)`. Contract test per `docs/tech/extending.md`.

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
| Challenge credit | the player | **any** player meeting the condition completes it for the profile; results name who ("P3 completed Steady Hand") | same | same |
| Locked characters | not pickable | not pickable by anyone; duplicates allowed, so every slot still has a choice | same | same |
| Out at 0 HP | — | an out player's build still counts in the boss-slot snapshot (they hold it) | same | same |
| "Continue without Pn" | — | the run's research is unaffected; the dropped player's snapshots stay in earlier slots | same | same |
| Spending | the Lab, any connected device (Q-105) | same; one shared balance | same | same |
4P makes both challenges easier (4 builds can qualify). That's accepted, because an unlock is an option, not power. The two new characters' in-run co-op rules are in their specs (`content/characters/triage.md`, `sightline.md`).

## Player-facing explanation
"Every run earns research data, even a loss. Spend it in the Lab on new subjects, serums and gear. Some subjects only break out when you pull off a challenge."

## Interactions (meta only; the two new characters and their exclusives are registered in `interactions.md` §13)
| Interacts with | How | Guard / cap |
|---|---|---|
| Shop, level picks, starting picks, item picks, branch rewards, special-shop recipe card | filtered by `WorldSetup.Available` | pool-size lint (§2); fewer than needed → "show what there is" (existing rule) |
| Recipe hints, Recipe Scanner, fusion | a recipe exists only when both parents are available; hints never name a locked partner | Evolved and recipes not lockable; lint warning lists hidden recipes |
| Exclusive mutations | available with their character | — |
| Character select, Random | locked shown with condition + progress; Random picks unlocked only | ui-ux §6 |
| Difficulty | `researchMultiplier` | floor not multiplied; `difficulty.md` check: expected research per run on a mode ≥ the mode below (no farming Easy) |
| Replays | snapshot recorded; a replay never reads the current profile | replay verify |
| Debug console | can grant locked content in a run | taints the run → 0 research, no challenge progress |
| Add-on packs | their own `unlock` blocks and challenges; dormant IDs | Q-102 |

**Degenerate cases (meta):** farming the floor with fast wipes (floor needs 1 finished slot; floor/min < clear/min); farming Easy (×0.75; difficulty-designer's ordering check); farming scenarios or debug (0); quit-farming (no floor, no bonus). In runs: none, because locked content is sidegrades and rule items. **Balance-analyst check:** no locked ID strictly beats an unlocked alternative.

## Cost
Code M (profile v2, Apply, unlock snapshot, one challenge plug-in, Lab; character `aura` field and `apply-status` *maxActive* for the new characters) · UI M (Lab, locked tiles, results line) · content M (8 `unlock` blocks, 2 challenge files, `meta.json`, 2 characters + 2 exclusive implants) · art M (lock icon, "new" badge, 2 character models + 2 kit pieces) · testing M (seed sweep: no locked ID offered; hint never names a locked partner).

## Alternatives considered
- Research per player: rejected. There is one profile per install, and 4P would farm 4×.
- Lock Evolved weapons separately: rejected (fusion is the differentiator; hint dead ends).
- A research fallback for the challenge character: not in M4 (TBD after playtest).

## Open / TBD
- Settled 2026-11-14: Q-114 (4 starters + Triage, Sightline), Q-115 (Auto-Shotgun only; principle §2.1). `overclocked.md` and `cryo-failure.md` now say "available at start".
- TBD (tech-architect): `tainted` and `abandoned` on `RunResult`; per-slot build snapshot.
- TBD (balance-analyst): every number above against the pacing targets; the special-shop item floor after locks; Steady Hand and Cold Storage success rates; no locked ID strictly beats an unlocked one.
- **Q-119** (user): full-game starters with 5 roles (Q-046 says "4, one per role").

## Review notes

**Revision 2026-11-14 (Q-114, Q-115), systems-designer:** all 4 current characters start; Triage (support, research 100) and Sightline (aimed damage, challenge Steady Hand) are the character unlocks; Cold Storage now unlocks Hypothermic Serum (out of the research list); research catalogue 310 → 285; pacing table updated. New §2.1 locking principle on design grounds (sidegrade, teach later, whole fresh pool, variety); recipe reachability is no longer a criterion: recipes with a locked parent are unavailable and hints never name a locked partner; the recipe lint is a warning that lists them. §3 generalised to two challenges on one plug-in (G09 adopted: same query as the set bonus). G13 adopted in the pool lint. New Q-119.

**Revision 2026-11-14 (balance pacing + QA new-content notes), systems-designer:** Triage 100 → **80** (70–120), catalogue 265, pacing rows updated (≤ run 8 even buying 25s first; Lab headlines Triage, ui-ux). **G20 answered**: params name a set key (`strain:neural#2`); `RunResult` gains per-player `activeSets` from the bonus query; text says "a player"; Sightline's rule renamed "Dead eye". **G21 answered**: toasts name the exclusive, one line/toast per completion in registry order (layout and focus: ui-ux §20), `challenge reset` never revokes, `lock` relocks.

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

### 2026-11-14 balance-analyst (research pacing, desk check; Monte Carlo seed 20261114, 4,000 careers)
Model: Normal; first 5 runs mostly wipes at W2–W4 (first-5 average 22, inside the 20–30 assumption), later runs 25% clears; earnings from §1 examples; fight + break minutes from `difficulty.md` (menus excluded).
| Policy | Triage (100) | All 285 |
|---|---|---|
| Save for Triage first | run 4–6 (median 5, ~35 min) | runs 9–11 (~80–90 min) |
| Buy cheap unlocks first | **run 9–11 (~85 min)** | runs 9–11 |
- The total of 285 fits "8–11 runs". Play time runs about 1.3–1.5 h before menus, the fast end of 1.5–2.25 h. OK.
- **Risk:** the "first unlock after run 2–3" target teaches players to buy 25s first, which pushes Triage past ~1 h. Suggest Triage **80** (bottom of range; total 265) and/or the Lab lists Triage as the headline goal. Sightline covers the "within ~1 h" target only if Steady Hand lands; measure its accidental rate.
- Floor guard holds on Normal: a wipe earns ~2.9/min against ~5.0/min for a clear. Easy and practice per qa-lead G03.
- Locked-content check: Triage and Sightline are sidegrades (Sightline ×0.91–1.03 on a mixed loadout; Triage trades damage for sustain). Neither strictly beats a starter.
Confirm (Issue 10): `runHistory` runs-to-first-character median ≤ 6; Steady Hand by-accident rate.

### 2026-11-14 qa-lead (new-content QA check; cases TP-m4-55 to 89 in `docs/qa/test-plans/m4-meta-difficulty.md`)
- **G20** Steady Hand params hard-code `count: 2` and "Reads `RunResult` only" can't call the set-bonus query G09 asks for. Proposal: `PlayerBuild` carries `activeSets` (`strain/neural#2`) and params name the set key. Card text says "you" but any player completes it ("a player holds…"). Name clashes with Sightline's rule 1.
- **G21** Unlock flow: card order and focus when Steady Hand and Cold Storage both complete in one run; the Triage / Sightline toast should name the exclusive that comes along ("+ Stim Injectors", like "+ new recipe"); `challenge reset` should clear progress only (never revoke), `lock` relocks.
- Plan rows TP-m4-29, 34, 43, 53 and R4 updated to the decided Q-114. New cases 80–87, E31.

### 2026-11-14 main session (M4 Issue 5 built: research data)
Interpretations (no spec text changed):
- `registries/meta.json` holds §1's numbers plus `research.labels` (the results breakdown labels, data; `{n}`, `{difficulty}`, `{multiplier}` placeholders). Later packs replace the file. No file loaded = no research.
- G02 adopted: the multiplier is used in ‰ (decimal, half up) and `earned = (raw × ‰ + 500) / 1000`; a `researchMultiplier` with more than 3 decimals is a loader warning. The floor line is added after the multiplier and is flat.
- `ProfileRules.Apply(profile, result, date, meta, difficulty)` returns `ApplyResult(Profile, Research, Lines, NoResearch)`; the lines sum to the award (multiplier and floor are lines too, so Easy shows a negative multiplier line). A result with no difficulty uses the registry default; an unknown one counts ×1.
- A run still `Running` (an abandoned run built mid-run) gets no outcome bonus. The balance and lifetime total clamp at `int.MaxValue`.
- Demo sessions count as scenario runs ("Scenario run · no research data"). The results "Next:" goal line, the count-up and the 2P+ X modal are left for Issue 7 (they need the Lab's catalogue).

### 2026-11-14 main session (M4 Issue 6 built: locked content, unlock rules, Available snapshot)
Interpretations (no spec text changed):
- `registries/unlock-types.json` rows: `start` (`startsUnlocked`), `research` (`requires: [cost]`), `challenge` (`requires: [challenge]`); a block must carry exactly the fields its type requires. The old character `unlocked: false` flag is gone (no content used it).
- `challenges/` is a content kind now, so `unlock.challenge` can be checked: `challenge/cold-storage` exists as data (display, text, `use`, `params`); its plug-in is not registered or evaluated until Issue 8. Steady Hand is not added (Sightline isn't in content yet, and a challenge that unlocks nothing is a lint error).
- Pool lint rules are **relative**: each floor is min(spec floor, what the full content has) (≥ 3 per strain, ≥ 3 implants/serums per character with G13, every element, each mode in up to 2 families, the top set bonus reachable: a serum or enough distinct implant slots). Locking can't break the pool, and small test content stays valid. Recipes with a locked parent: one warning per recipe.
- `WorldSetup.Available` lists every available character, weapon (Evolved included), mutation and item ID, sorted; null = everything (G05). An unknown or dormant unlock ID is ignored. The client builds it from the profile at every run start (Retry and Same team included). Debug `give` ignores it (the run is tainted anyway).
- A recipe with a locked parent: no fuse, no buy-fuse, no special-shop card, no preview partner, no Recipe Scanner reveal, no hint (`RecipeHints.For` takes the snapshot).
- Debug `research add`, `unlock`, `lock` are client-side profile lines (not in the replay); they taint the session. `unlock` also adds the ID to `newUnlocks`. Runner: `--unlocks all|fresh` (G05; `<file>` not built).
- Select: locked tiles and the unlock box (kind, cost and "you have", progress bar, or the challenge's name and text); the Details "Unlock" page comes first; Random shows "of N". No base character is locked until Issue 12, so this only shows with add-ons or tests today. The "NEW" chip, the Lab and challenge progress are Issues 7–8.

### 2026-11-14 main session (M4 Issue 8 built: challenges)
Interpretations (no spec text changed):
- Plug-in contract as specced: `IChallengeLogic.Evaluate(runResult, state, params) → (state, completed, slot)` and `Progress(state, params) → (current, target)`; `state` is the profile's `progress` JSON object, never changed in place. `PluginContracts.CheckChallenge` runs it on hand-built `RunResult`s (no world, no content): pure, order-independent, 0 ≤ current ≤ target, current = target on completion. New registry `PluginRegistry.AddChallenge`.
- `PlayerBuild.ActiveSets` holds `<strain tag>#<count>` keys (`strain:cryo#2`, the form the params use), written at the slot snapshot from the same active-set state that grants the bonus (G09/G20). `set` is optional: without it the clear alone completes (the add-on fixture's Echo Hunt uses that).
- Challenge files gain `order` (registry order for results and the card, G21; ties by ID) and `progressText` ("Best: Cryo {current}/{target}"; data, so display names stay out of code). Cold Storage is order 2 so Steady Hand (Issue 12) lists first.
- Missing `use` or bad params: load error. An **unknown plug-in is a warning**: the challenge loads inert, its profile record is kept and never evaluated (§4, a missing plug-in). Records for challenges content doesn't have are kept (Q-102).
- A completion grants only IDs still locked; after `challenge reset` a re-completion is recorded but grants nothing, so no card and no NEW (G21). Debug `challenge complete <id>` keeps the plug-in's progress as it was and shows "✔ Completed".
- Results (minimal §20.4): 1P panel "⚑ CHALLENGE" with ≤ 2 lines (completed first, else changed progress, else nearest), 2P+ band row 2 (columns move to y 204); the NEW UNLOCK card is text only (no portrait or wipe yet), the first A/B from any player only closes it, and a new subject moves focus to CHARACTER SELECT. Select: a challenge-locked subject's column shows name + "Best: …" (or "Not attempted yet") and the condition text in place of the rule line; Details' Unlock page adds the condition and "Checked at the end of each run".
