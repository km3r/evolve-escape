# Difficulty

Status: Proposed (Base modes spec and human-strength baseline, 2026-11-13; structure decided 2026-11-03; other numbers are proposals) · Owner: difficulty-designer · Last updated: 2026-12-30

## Structure (decided)
- **One ladder (Q-230, user 2026-12-29):** Easy, Normal, Hard, then Ascension 1 to 5. Beating a step's own run opens the next; only Easy is open at first. A setting (off by default) opens every step.
- **Each step has its own length and tools.** Easy to Hard: weapons, items and stat picks only. Serums from A1, implants from A2, fusion from A3; A4 and A5 add only threats and rules.
- **One difficulty for the whole team** (Q-036). No per-player difficulty and no per-player assists that change difficulty. **Input settings** (aim-assist strength, remapping, hold/toggle, deadzones) are per player; **visual settings** (shake, flashes, colorblind mode, text size) are global, because everyone shares one screen (Q-043).
- **No permanent power between runs**, so difficulty is never padded by meta upgrades.
- **Player count `n` is locked at run start** (Q-053). Every co-op knob below uses `n`, never the number of players still alive. An unplug pauses the game until the pad reconnects.

## The ladder (Q-230; built 2026-12-30)
| Step | Plays | New | Target (bots) | Measured 1P / 2P / 3P / 4P |
|---|---|---|---|---|
| Easy | 1 biome | | beginner 2 in 3, average 9 in 10 | beginner 59 / 70 / 81 / 75% |
| Normal | 2 biomes | Overgrown Labs | average 1 in 3 | average 39 / 30 / 32 / 33% |
| Hard | 3 biomes | the Long Lift | good 55% | good 52 / 54 / 56 / 50% |
| Ascension 1 | 3 biomes | serums, strain sets (Q-234) | good 50% | good 52 / 49 / 55 / 45% |
| Ascension 2 | 3 biomes | implants | good 47% | good 48 / 55 / 48 / 51% |
| Ascension 3 | 3 biomes | fusion | good 45% | good 43 / 43 / 47 / 45% |
| Ascension 4 | 3 biomes | threats only | good 35% | good 39 / 32 / 33 / 41% |
| Ascension 5 | 3 biomes | threats only | good 25% | good 35 / 21 / 26 / 27% |

Measured 2026-12-30 with every threat below in, on seeds not used for tuning; 150 runs a cell (Normal and Hard: 300, half of them from tuning); expect ±8 points. What each step adds: "What each step adds to the fight". "Good" bots aim perfectly, but don't know the new moves: they don't turn from a Tracker's line or walk round a shield on purpose.
- **Where top-step runs end (A4, A5):** teams in the first and fourth wave of Biome 2 and the first of Biome 3 (each ends 1 in 8 to 1 in 4 of the runs that get there); solo in the fourth wave of Biome 3 (1 in 5). Worth watching in a playtest.

- **Data:** `registries/difficulties.json`, one row per step: `run`, `closedTools`, `newHere`, `brings` (2 to 4 short notes the unlock window shows; name every new enemy) and the knobs below. `registries/tools.json` says what content belongs to a tool. A closed tool's content is simply not in the run's unlock snapshot, so no rule asks which step it is.
- **Level for 1 to 4 players:** `budgetByPlayers` (crowd size) and `enemyDamageByPlayers`. Alone, enemies hit 15% softer (5% on Hard): every attack is meant for you. Smaller crowds or weaker bosses alone changed almost nothing for solo players.
- **Climbing inside a run:** `budgetByBiome`. XP and money per kill are divided by both budget values, so a step's crowd never changes its income.
- **Free items (Q-231):** where a step has no mutations, even levels and the pick before wave 1 give 1 of 3 items instead (`progression.json` `freeItems`).
- **No difficulty at all** (test waves, some tools) is neutral: every knob 1, every tool open.

## Model
**Felt difficulty = enemy pressure − player power**, tracked per wave.
- Player power: `balance-analyst` models (eDPS and survivability by wave and skill level).
- Enemy pressure: spawn budget, enemy stats, wave type, modifiers and arena hazards.

Target shape: a sawtooth. Pressure rises inside a wave, eases at the shop, and the gap grows across a biome, with a reset-and-climb at each new biome (new enemy types, fresh arena).

## Run timing budget (Q-050: ~35 min)
Per biome: W1 W2 [choice] W3 mini-boss wave W4 [choice] W5, then the biome boss (Q-037). Times in seconds, 1P, Normal (proposal).

| Segment | Count | Each | Biome 1 | Biome 2 | Biome 3 |
|---|---|---|---|---|---|
| Waves W1–W5 | 5 | ~50 | 250 | 250 | 250 |
| Mini-boss wave | 1 | ~70 | 70 | 70 | 70 |
| Biome boss (incl. ~8 s intro) | 1 | 125 / final 170 | 125 | 125 | 170 |
| Wave start / clear beats | 7 | ~3 | 21 | 21 | 21 |
| Plain breaks (after W1, W3, mini-boss, W5) | 4 | ~30 | 120 | 120 | 120 |
| Choice breaks (vote inside the break) | 2 | ~38 | 76 | 76 | 76 |
| Post-boss break + biome transition | 1 | ~40 | 40 | 40 | — |
| **Total** | | | **702 (11.7 min)** | **702 (11.7 min)** | **707 (11.8 min)** |

**Run ≈ 2,111 s ≈ 35 min.** Average break ≈ 33 s (in the 30–45 s band). Assumption: 4P breaks run ~5 s longer (Q-051 nudges, never forces), so a 4P run lands at ~37 min. Check: median winning-run length 35 ± 3 min at 1P, ≤ 38 min at 4P.

## Wave types and limits
**Full parameters, 1–4P rules and the Biome 1 pacing: `docs/design/content/waves/m3-wave-types.md` (Proposed, M3 Issue 1).** Summary:

| Type | Goal (1P, W2 → W5) | Spawn rate vs Survive | Target | Soft | Hard |
|---|---|---|---|---|---|
| Survive | timer 45 s (40–55) | budget `120 × slotMult × playerMult` | 45 s | — | timer |
| Purge | quota `60 × slotMult` (67 → 106) | ×1.25 | 50 s | 70 s | 100 s |
| Hunt | 1 → 2 marked targets (+1 at 3P+), HP 540 → 1,150 each | ×0.75 + escort packs | 50 s | 70 s | 100 s |
| Hold | 40 s of full-rate charge; 2 zones = one meter each, all fill | ×1.10 | 55 s | 75 s | 110 s |
| Lockdown | 3 → 4 vents (+1 at 3P+), HP 300 → 700 | ×1.15 × (0.4 + 0.6 × open share) | 55 s | 75 s | 110 s |
| Escape | 4 gas steps every 12 s, 90 f warning, gas 15% max HP/s | ×1.00 (chasers) | ~42 s | 48 s (HUD only) | 60 s |

- Untimed types spend at a rate: a 15 s ramp to a plateau, then flat until the objective ends. Lengths are the same at every `n`; quotas, targets, vents and HP scale, and 3P+ adds a Hunt target and a vent, total HP split (Q-097).
- **Soft limit (Q-091):** XP and currency **never shrink**; the soft limit only ramps spawns, +10% per full 10 s (cap +30%; none in Escape). Built in `progression.json` (`currencyStep 0`, `shrinkXp false`).
- **Quick-clear bonus (Q-099):** Purge, Hunt, Hold and Lockdown pay a small flat currency bonus to each player (≈ 15% of the wave's income) when cleared by the target time, fading −25% per 5 s to 0 at the soft limit. Farming stays allowed. Spec §3.1.
- **Hard limit:** the wave fails (Q-063), the run continues; it costs only the branch reward (and a Hunt target's reward); earned XP and currency, the pull-in and Lockbox are kept (Q-092).
- Hold rate per zone = `base × (0.5 + 0.5 × min(k, A)/A)`, one meter per zone, all must fill (Q-098), replacing the `inZone/n` rule: requirements follow active players `A` (Q-060).

Check: < 10% of untimed waves pass the soft limit; < 2% hit the hard limit; run deaths in waves past it are no higher than in neighbouring waves; full quick-clear bonus in 40–60% of eligible waves.

## Spawn budget (draft formula, to tune)
`budget(biome, slot) = B0 × S^(biome − 1) × (1 + g)^(slot − 1) × typeMult × playerMult(n) × budgetMultiplier(d) × ascensionMult`
- `slot` = 1–6 (W1, W2, W3, mini-boss wave, W4, W5). Proposal: `g = 0.12`, `S = 1.8`. The mini-boss's threat cost comes out of its wave's budget.
- **Proposed 2026-11-13 (C1):** `B0` 120 → **100**, plus a W1 onboarding factor **×0.9** (W1 = 90). Table below is still the ×120 baseline; see [Human-strength baseline](#human-strength-baseline-proposed-2026-11-13-playtest-c1).
- Enemies are bought by threat cost. Spawns follow an intensity curve (slow start, peak at 70–85% of the wave).

| Slot → | W1 | W2 | W3 | Mini-boss | W4 | W5 |
|---|---|---|---|---|---|---|
| Biome 1 | 1.00 | 1.12 | 1.25 | 1.40 | 1.57 | 1.76 |
| Biome 2 | 1.80 | 2.02 | 2.26 | 2.53 | 2.83 | 3.17 |
| Biome 3 | 3.24 | 3.63 | 4.06 | 4.55 | 5.10 | 5.71 |

- **Alive cap:** a readability choice (the spike showed 1,000+ enemies are affordable). Proposal 120 / 160 / 200 / 240 for 1–4P; `art-director`'s squint test sets the final value.

### Spawn rules (Proposed, G23; values in wave and enemy data)
| Topic | Rule |
|---|---|
| **At the alive cap** | Spending **pauses**. The spawner holds at most **one** pending purchase (the next enemy); the rest of the budget that comes due while capped is **dropped**, not banked. When room opens, spending resumes on the curve with no catch-up burst. Why: banking turns a fast clear into a wall of spawns (death spiral); the cap is a readability limit, so a team that's slow to kill already has enough on screen |
| **Curve test** | "Spent tracks the curve within one enemy's cost" holds only while alive < cap; capped ticks are logged as capped and excluded |
| **What counts toward the cap** | Every live enemy, **including** rising Sentries (they're about to act) and bubbled enemies. **Not:** husks mid-fuse (Bloater, explosive elite: dying, untargetable), enemy bullets, player summons and deployables |
| **Per-type caps** | Enemy data `maxAlive` per run count (e.g. Lunger 8 / 12 / 16 / 20); counts alive of that type (arenas fit the max-zoom frame, Q-059, so alive ≈ on screen). Waves may **lower** a type cap, never raise it. A purchase that would break a type cap picks another affordable type from the pool (Spawns RNG stream); if none fits, it waits |
| **Attack tokens** | Attack data `tokensPerTarget` (Lunger 2, Guard 3, Sniper 1 laser per player); an enemy without a token waits, it doesn't attack early. Enemy data, not wave data |
| **Minimum spawn distance** | ≥ `minPlayerDistance` **8 u** from every alive player (range 6–10; placeholder data has 6), only in arena spawn zones, never in walls. Sentry: also ≥ 3 u inside the frame (`sentry.md`). An enemy that spawns inside the camera frame shows a **30 f floor marker** first (proposal; art), so nothing pops in next to you |
| **Elite chance** | Base **4%** per spawned enemy (range 2–6%) in Biome 1, ×1.5 per later biome (assumption), × the co-op multiplier above. An elite costs **×3 threat** (`eliteThreatMult`, range 2–4), so elites replace pressure instead of adding free pressure |
| **Elite HP ×** | **2.25** (range 2.0–2.5, balance report #7; narrowed from 2–3 because armored stacks on top) |

Checks: capped time ≤ 20% of a Survive wave at 4P W5 (sim); elite TTK ≤ 6 s vs the median loadout at W4 (balance).

## Co-op scaling (starting values, to tune)
| Knob | 1P | 2P | 3P | 4P | Rule |
|---|---|---|---|---|---|
| Spawn budget × (`playerMult`) | 1.0 | **1.4** | **1.75** | **2.1** | more enemies first. 2026-12-04 (user, before the M5 couch playtest: "overwhelming even on the first stage"): was 1.6 / 2.1 / 2.6 |
| Enemy HP × | 1.0 | 1.1 | 1.2 | 1.3 | spongier second |
| Elite chance × | 1.0 | 1.15 | 1.3 | 1.45 | |
| Boss and mini-boss HP × (`hpByPlayers`) | 1.0 | 1.8 | 2.6 | 3.3 | in data since 2026-11-13 (C1, G1; was 1.7 / 2.3 / 2.9) |
| Hunt target HP (total) × (`hpMultiplier`) | 1.0 | 1.6 | 2.1 | 2.6 | in data (sim default 1.6 / 2.1 / 2.6, the old `playerMult`; not lowered with it on 2026-12-04; no Hunt wave overrides it); split over +1 target at 3P+; escorts from the budget. **Still open:** 1.8 / 2.5 / 3.2 (C1, G2; not applied, `2026-11-13-playtest-build.md`) |
| Purge quota × | 1.0 | 1.4 | 1.75 | 2.1 | = `playerMult`, so wave length holds (W2 56 / 78 / 98 / 118) |
| Lockdown vent HP (total) × (`hpMultiplier`) | 1.0 | 1.6 | 2.1 | 2.6 | in data (sim default 1.6 / 2.1 / 2.6, the old `playerMult`; not lowered with it on 2026-12-04; no Lockdown wave overrides it); split over +1 vent at 3P+ (`m3-wave-types.md`). **Still open:** 1.8 / 2.5 / 3.2 (C1, G2; not applied) |
| Hold charge rate | 1.0 | see rule | see rule | see rule | per zone `base × (0.5 + 0.5 × min(k, A)/A)` (k up players inside, A active); total charge the same for every `n`; with 2 zones each needs 0.5 (1P) / 0.75 (2P+) of it (spec) |
| Escape seal speed × | 1.0 | 1.0 | 1.0 | 1.0 | pursuers from the budget |
| **XP per kill ×** | 1.0 | 0.72 | 0.58 | 0.47 | `1 / playerMult` (was 0.63 / 0.48 / 0.38 before 2026-12-04); every player still gets the full (scaled) XP of each kill → ~20 levels at any `n` (Q-052) |
| **Currency per kill ×** | 1.0 | 1.43 | 1.72 | 1.91 | `n / playerMult` → flat per-player income (Q-052; was 1.25 / 1.43 / 1.54 before 2026-12-04). Boss `rewardByPlayers` = `playerMult` (Q-152 a) |
| Fixed currency rewards (Extra money branch, quick-clear bonus) | 1.0 | 1.0 | 1.0 | 1.0 | paid to each player in full |
| Shared pickups (heals, rerolls) per wave × | 1.0 | 1.3 | 1.6 | 1.9 | heals hit everyone nearby, so less than linear |
| Revive charges (run-wide start pool) | 1 | 2 | 3 | 4 | decided (Q-038, Q-061) |
| Bought revive charge price (team total, split across wallets, Q-054) × | 1.0 | 1.6 | 2.1 | 2.6 | per-player share ≈ 1.0 / 0.8 / 0.7 / 0.65 |

Checks: run-end level per player 20 ± 1 at every `n`; per-player currency per wave at 4P within ±10% of 1P. Elites give more XP and are more common at 4P; `balance-analyst` confirms with the sim and trims `XP per kill` if 4P runs end > 1 level ahead.

### Out, weak and carried players
- **Scaling never drops when someone is out** (Q-053). A team down a player faces full-`n` pressure; revive charges are the release valve. Alive-count scaling would reward letting the weakest player stay down.
- Out players still get XP (they spectate) (assumption; `coop.md` to confirm), so a weak player doesn't fall behind in levels. They lose currency for the rest of the wave.
- **Wave-end order (proposal):** wave ends → remaining enemies despawn → uncollected currency is pulled in → **out players return at 50% max HP** → partial heal (25% max HP) for everyone → level-up picks and shop. So a returning player starts the shop at 75%. Check: deaths in the first 15 s of the next wave are within ±20% between returners and survivors; if being out beats limping, drop the return to 35%.

### Solo second wind (Q-054)
In solo a revive charge triggers automatically at 0 HP: down for **2 s** (invulnerable), then back up at **50% max HP** with **2 s** of invulnerability (built, Issue 12; digest C1). It spends the charge. No charge left = run over. Co-op never gets a second wind (everyone out = run over). **No knockback pulse in M3**; the pulse rules in `interactions.md` §11.10 stay on file and come back only if the check trips. Check: < 25% of second winds end in a death within 10 s.

## Human-strength baseline (Proposed 2026-11-13, playtest C1)
**Why.** Every Biome 1 number was checked against bots that hand-aim every shot, start with two weapons and never die. In the 2026-11-13 playtest (F03–F07), a human on Normal did roughly **0.3–0.45× the bots' boss damage** (assumption: estimated from one player). From now on **Normal is tuned against a `human-normal` bot profile**. The perfect bot stays for regressions, performance and the Hard anchor. User decision: C1 covers **the whole biome**.

### What today's bots do (`sim/Evolve.Core/Bots/BotInput.cs`, `BotBreak.cs`, `Runs/EconomySim.cs`)
| Behaviour | Today | Human reality |
|---|---|---|
| Hand aim | exact direction to the nearest enemy on **every tick** it's in range and clear, so aimed weapons are never on fallback | the stick idles most of the time (fallback = 0.45 rate); aim has error |
| Retarget | instant | ~0.25 s |
| Objectives | hand-aims at vents, lit terminals and the open core on the tick they come into reach | notices late, splits attention with the horde |
| Dodge | **only boss beams**, perfect timing (dashes on the beam's active frames); charges, lunges, rings, sniper and Brute hits are never dodged | dodges some of everything, late |
| Spacing | holds 0.35–0.75 of max range and strafes | kites wider, retreats when low |
| Loadout | `economy` hardcodes Flare Pistol + Security SMG | the **character's one starting weapon** (Baseline: SMG only ≈ 45% of the bots' W1 DPS). This alone explains most of F03/F04 |
| Survival | `economy` runs `god all on`: HP lost was never measured | real |
| Pickups | the wave-end pull-in collects all floor currency, so collection doesn't change income at 1P (in co-op it only changes the split) | no knob needed until heal drops (Q-108) |

### Bot profiles (knobs and values)
Code: a `BotProfile` record read by `BotInput.Fill`. Values go in data (proposal: `registries/bot-profiles.json`; `tech-architect` places it). Randomness is a hash of (seed, slot, tick bucket), **never a sim RNG stream**, so the sim stays deterministic and replays (command logs) are unaffected.

| Knob | `perfect` (today) | `human-normal` v0 | `novice` (Easy anchor) | How it works in `BotInput` |
|---|---|---|---|---|
| `loadout` | Flare + SMG | **character start** | character start | runner/economy setup (`Weapons = null`, `--character`) |
| `god` | on (economy) | **off** | off | runner option |
| `handAimShare` | 1.0 | **0.35** | 0.15 | on/off spells (mean on 2.0 s / off 3.7 s at 0.35). Off = aim (0,0) → fallback. Spells, not per-tick coin flips (the 12-tick grace would hide those) |
| `objectiveAimShare` | 1.0 | **0.7** | 0.5 | the same spells while a vent, lit terminal or open core is in reach (replaces `handAimShare` there) |
| `objectiveNoticeTicks` | 0 | **45** | 75 | delay after a target becomes valid (vent in reach, terminal lit, core opens) before the bot aims at or walks to it |
| `aimErrorDeg` | 0 | **7** (SD, redrawn every 12 ticks, clamp ±20) | 12 | rotate the aim vector; no lead (bots don't lead today either) |
| `retargetTicks` | 0 | **15** | 24 | when the nearest target changes, keep the old aim this long |
| `reactionTicks` | 0 | **18** | 24 | a telegraph is ignored until it has existed this long |
| `dodgeChance` (beams) | 1.0 | **0.6** | 0.35 | one roll per telegraph; on a fail the bot doesn't react |
| `dodgeChance` (other telegraphs) | 0 today → **0.95** | **0.5** | 0.3 | **new generic dodge** (code): step out of lane, circle or sector shapes, dash if a walk can't clear it in time. The perfect profile gets it too |
| `standoff` (share of max range) | 0.35–0.75 | **0.5–0.95** | 0.6–1.0 | wider kiting: more misses and more out-of-range time for short weapons |
| `retreatBelowHp` | — | **0.4** | 0.5 | below this HP share, back away from the nearest enemy in 2 s spells (autos keep firing) |
| Break policy | `BotBreak` (fuse, combine, buy cheapest/twin, picks) | unchanged | unchanged | the shop isn't the gap: the scenario players had bot-level currency |

Three knobs are uncertain and get fitted: `handAimShare`, `aimErrorDeg` and `dodgeChance` (other). The rest stay fixed.

### Calibration: reproduce the 2026-11-13 playtest on today's content
Run `human-normal` before any retune: character Baseline, god off, 50 seeds, same setups the playtester had (the scenario console lines from `presentation/playtest.json`, then one bot shop).

| Setup | Playtest | `human-normal` must land in | `perfect` sanity |
|---|---|---|---|
| `run/biome-1`, W1 | "overwhelmed", couldn't buy anything | threat killed 30–50 of 120 · currency after W1 15–22 (< 21 in ≥ 50% of seeds) · level 0 in ≥ 50% · alive ≥ 25 at 40 s · HP lost ≥ 40% or second wind in ≥ 20% | ~39 currency (2 weapons) |
| `playtest/warden-unit` (goto 3, +150, +200 XP) | "only phase 3", "more than a minute" | reaches phase 3 in ≥ 70% · kills it inside 150 s in ≤ 30% · report the split between death and withdraw (the note is ambiguous) | median 60–76 s |
| `playtest/lockdown-ai` (goto 6, +400, +660 XP) | half HP in 240 s | core HP at the limit: median 40–60% · withdraw in ≥ 80% | median 84–150 s |

Fit order: `handAimShare` (moves boss and vent damage most), then `aimErrorDeg` (all hand-aimed damage), then `dodgeChance` (HP lost and deaths). Freeze the result as **`human-normal` v1**. Calibration rests on one player (assumption), so treat the bands as wide. **Re-fit after every playtest** against the per-wave human stats line (debrief "Metrics to watch"). Don't fit to cover unreadability: if F19 (telegraph vs attack) is still open, missed dodges are art's to fix (`art-director`), not HP to cut.

### Targets: Normal, 1P, `human-normal` v1 (medians, ≥ 50 seeds, god off)
HP lost is per wave, as a share of max HP, before the wave-end heal.

| Slot | Wave | Clear time (target) | p90 | Hard-limit hits | HP lost | Other |
|---|---|---|---|---|---|---|
| W1 | Survive | 45 (timer) | — | — | 15–35% | **currency after W1 ≥ 25** (p25 ≥ 21 = one T1 weapon) · **level ≥ 1 in ≥ 90%** · alive at 40 s ≤ 20 · threat killed ≥ 50% of spawned |
| W2 | Purge | 45–55 (50) | ≤ 70 | ≤ 2% | 20–40% | full quick-clear bonus in 40–60% |
| W3 | Hunt | 45–55 (50) | ≤ 70 | ≤ 2% | 20–40% | |
| W3 | Lockdown | 50–60 (55) | ≤ 75 | ≤ 2% | 20–40% | each vent 6–10 s of focused fire |
| W3 | Survive c1 | 45 | — | — | 20–40% | |
| Mini | Warden Unit | **60–80 (70)** incl. intro | ≤ 100 | withdraw ≤ 5% | 30–55% | deaths ≤ 10% · every phase ≥ 15 s · phase 3 ≤ 25 s |
| W4 | Hold | 50–60 (55) | ≤ 75 | ≤ 2% | 25–45% | |
| W5 | Escape | ~42 | — | ≤ 2% | 25–45% | gas included |
| W5 | Lockdown hardened | 50–65 (55) | ≤ 75 | ≤ 5% | 30–50% | |
| W5 | Hunt ×2 (2P+ only) | 45–55 at 2P | ≤ 70 | ≤ 2% | 25–45% | |
| Boss | Lockdown AI | **110–140 (125)** incl. 8 s intro | ≤ 180 | withdraw ≤ 5% | 30–55% | 6–9 core windows |

**Biome:** boss killed and run not lost in 55–75% of seeds · run lost ≤ 20% · no slot with more than 2× the average share of run deaths (spike check) · second wind used in 30–60% of runs · fight time 444 ± 45 s · run-end level ≥ 6.

**2–4P** (every slot `human-normal`): clear-time medians within ±15% of the 1P target; per-player HP lost within ±10 points of 1P; per-player currency per wave within ±10% of 1P; boss and mini-boss within their 1P bands. **Mixed 2P** (`human-normal` + `novice`): wave length ≤ 1.2× an all-normal team; the novice is out ≤ 25% of wave time (carry check).

**Mode anchors:** **Easy** = `novice` lands in the bands above; **Hard** = `skilled` (perfect aim with reliable dodges) lands in them within ±15%. That gives Hard a measurable job and doubles as the snowball check: on Normal, `skilled` bots must still lose ≥ 10% HP per wave from W4 on. Per-mode bands: [Base modes](#base-modes-proposed-2026-11-13-m4-issue-1).

### Knobs to move (first guesses; sweep the range, re-sweep after each group)
Metric moves are for 1P `human-normal` unless noted. **Code** = needs a code change; everything else is data.

| # | Knob (file) | Now | First guess | Sweep | Should move |
|---|---|---|---|---|---|
| A1 | `B0` for every budget and rate (all `waves/*.json`; untimed `rate = typeMult × budget(slot) / 40 s`) | 120 | **100** (all ×0.833): W2 Purge 3.5 · W3 Hunt 2.34, Lockdown 3.59, Survive c1 125 · Warden adds 1.4 · W4 Hold 4.32 · W5 Escape 4.4, hardened 5.06, Hunt ×2 3.3 | 90–110 | alive mean −15–20% per wave; HP lost −5–10 points per wave |
| A2 | W1 onboarding factor (`cellblock-survive` threat) | 120 | **90** (A1 × 0.9) | 80–100 | alive at 40 s ~40 → ≤ 20 |
| A3 | Purge `Q0` (`cellblock-purge` quota, `m3-wave-types.md` §2) | 60 (W2 67) | **50** (W2 56 / 90 / 118 / 146) | 45–55 | W2 clear ~62 → ~50 s |
| B1 | W1 enemy HP (`cellblock-survive` `enemyHpMultiplier`) | 1.0/1.1/1.2/1.3 | **0.8/0.88/0.96/1.04** | 0.7–0.9 | Crawler 20 → 16 HP = 4 SMG hits, not 5; W1 threat killed +20–25% |
| B2 | W1 pool weights (Crawler/Guard/Lunger) | 10/3/3 | **10/3/2** | 1–3 | W1 HP lost −5 points (fewer 12-damage lunges) |
| C1 | `currencyPerThreat` (`progression.json`; balance-analyst) | 0.5 | **0.6** | 0.55–0.7 | W1 currency ~18 → ≥ 25 together with B1; makes up the A1 cut for later waves |
| C2 | `xpPerThreat` (balance-analyst) | 1.0 | **1.2** | 1.1–1.3 | run-end level held after A1 |
| C3 | `levelXpBase` (balance-analyst) | 60 | **50** | 45–60 | level ≥ 1 after W1 in 60% → ≥ 90% |
| D1 | Vent HP (`ventHp`: W3 lockdown, hardened, test fixture; spec W2/W3/W4/W5) | 300/400/600/700 | **×0.65 → 200/260/390/450** | ×0.5–0.8 | vent break 13 → ~8.5 s; W3 Lockdown ~75 → 55 s; hardened hard-limit hits → ≤ 5% |
| D2 | Hunt target HP (`targetHp`; spec W2/W3/W4/W5) | 540/800/900/1,150 | **×0.75 → 400/600/680/860** | ×0.65–0.9 | Hunt clear → 50 s |
| E1 | Warden HP (`enemies/warden-unit.json`) | 4,500 | **2,400** | 2,000–3,200 | with E2, EHP −50%; mini median → 65–80 s, withdraw ≤ 5% |
| E2 | Warden armor by phase | 6/6/2 | **5/5/0** | 4–6 / 0–2 | +7% damage in P1–2 and +13% in P3 (armor constant 15) |
| E3 | Warden `ChainLength` (behaviour params) | 3 | **2** (every A; **code** if it should be 2 at A = 1 and 3 at A ≥ 2) | 2–3 | phase-3 deaths −50%; phase 3 ≤ 25 s |
| E4 | Warden `GapTicks` P3 | 30 | **40** | 30–45 | phase-3 HP lost −10 points |
| F1 | Lockdown AI core HP (`enemies/lockdown-core.json`) | 5,800 | **2,400** | 2,000–3,200 | from "half HP at 240 s" to a 110–140 s median clear (with F2–F3) |
| F2 | Core windows (`lockdown-ai.json` params `windowSeconds` / `soloWindowSeconds`) | 5/6/6 · solo 5 | **7/7/7 · solo 7** | 6–7 (spec range 4–7) | damage per window +40%; −2 windows |
| F3 | `overrideDamage` · `relightSeconds` | 80 · 3 | **60 · 2** | 60–80 · 2–3 | cycle −1.5 s each; phase 1 −15% |
| F4 | Lockdown AI adds (`threat` per 60 s) | 60 | **50** (A1) | 40–60 | HP lost −5 points |
| G1 | Boss and mini-boss HP × by N (`hpByPlayers`) | 1.0/1.7/2.3/2.9 | **1.0/1.8/2.6/3.3** | ±0.2 | 4P boss length was 0.5× of 1P (bots) → within ±15% |
| G2 | Hunt and vent HP totals × by N (`m3-wave-types.md` §4) | = playerMult 1.6/2.1/2.6 | **1.8/2.5/3.2** | ±0.2 | 4P Lockdown was 0.3–0.5× of 1P (bots) → within ±15% |
| H1 | Enemy damage (second pass only, if HP-lost bands still miss after A–F) | Lunger 12, Brute 25 | Lunger 10, Brute 20 | — | HP lost −5 points per wave |
| H2 | Vents as normal-priority auto targets within 4 u (**code**, `combat-designer`'s call) | autos only with no enemy in range | — | — | an alternative to cutting D1 further |

Not moved: spawn `playerMult`, enemy HP × by N, the W1 timer, soft/hard limits (they're the safety net; the targets above put p90 under the soft limit).

Boss numbers E1–F4 fall outside the ranges in `warden-unit.md` (3,500–5,500) and `lockdown-ai.md` (4,500–7,000). Those ranges assumed 110–140 DPS per player, which is bot DPS. `level-boss-designer` re-bases them once the sweep confirms.

### Runner work this needs (code, `tech-architect` / main session)
- `--profile perfect|human-normal|novice` on `run` and `economy`. `economy` also needs `--character` (its loadout is hardcoded today) and god off for difficulty sweeps.
- `--scenario <playtest id>`: runs a scenario's console lines, then plays on.
- `--set` for any content def field (`wave/…`, `enemy/…`). Today it only reaches the `progression` and `shop` registries.
- Metrics per wave and player: HP lost, second winds and deaths, alive mean and peak, threat killed vs spawned, boss time per phase and HP at the end (death / withdraw / clear), vent break times. Currency and level per break already exist.

## Base modes (2026-11-13, M4 Issue 1)
> **The values and bands here are out of date** (the ladder above; values in `difficulties.json`), and Normal is no longer all-neutral. What each knob means, the telegraph rule and the validation still hold.

**Idea.** Each mode is tuned so that **its anchor bot lands in the same per-slot bands** (the Normal targets above): Easy with `novice`, Normal with `human-normal` v1, Hard with `skilled` (perfect aim + reliable dodges, `BotProfile.Skilled`). Waves then last the same and feel equally tight for the player each mode is for, which is why limits and target times don't change. Pressure moves **count first, sponge second** (as in co-op), plus a few forgiveness knobs on Easy. Hard changes behaviour only lightly (faster elites); named behaviour twists are the ascension ladder's job.

| Mode | One line the player reads (`description`) | Anchor |
|---|---|---|
| Easy | "Fewer enemies, slower attacks, an extra revive. For learning the game." | `novice` |
| Normal | "The intended challenge." (`default: true`) | `human-normal` v1 |
| Hard | "More and faster threats. For teams that have beaten Normal." | `skilled` |

All three are selectable from the start (Structure). Picked once for the team in select's run setup; stored in `WorldSetup`, the replay header and `RunResult`.

### Knobs (data: `registries/difficulties.json`, one entry per difficulty; add-on packs add entries)
Every knob field is optional; a missing field is neutral (1.0 or 0), so an add-on lists only what it changes. **Normal is all-neutral and must reproduce today's golden hash bit for bit.**

| Knob | Field | Easy | Normal | Hard | Range (sweep) | Applies to |
|---|---|---|---|---|---|---|
| Threat budget and spawn rate × | `budgetMultiplier` | **0.70** | 1.0 | **1.30** | E 0.6–0.85 · H 1.15–1.4 | every wave's `threat` and `rate`, boss and mini-boss adds, escorts; Purge `quota` and `minAlive` (rounded, min 1) so wave length holds, as with `playerMult` |
| Enemy HP × | `enemyHpMultiplier` | 1.0 | 1.0 | **1.10** | H 1.0–1.2 | normal enemies and adds (incl. elites, Sentries); not bosses, vents, Hunt targets or terminals |
| Enemy damage × | `enemyDamageMultiplier` | **0.85** | 1.0 | **1.20** (Q-112) | E 0.75–1.0 · H 1.0–1.3 | every enemy- and boss-sourced hit, bullet, contact and boss hazard (live floor); not Escape gas or arena hazards |
| Elite chance × | `eliteChanceMultiplier` | **0.75** | 1.0 | **1.50** | E 0.5–1.0 · H 1.25–2.0 | the wave's `eliteChance`; result clamps at 0.25 |
| Elite move speed × | `eliteSpeedMultiplier` | 1.0 | 1.0 | **1.15** | H 1.1–1.25 | elite `moveSpeed` only (not dash, lunge or bullet speed, not wind-ups); clamps at `enemySpeedCap` |
| Telegraph × | `telegraphMultiplier` | **1.20** | 1.0 | 1.0 | E 1.1–1.3 | every telegraph, see rule below |
| Revive charges + | `reviveChargesBonus` | **+1** | 0 | 0 | E 0–1 | added to `combat.reviveCharges[n]`: Easy 2 / 3 / 4 / 5; solo = **2 second winds** on Easy, 1 otherwise |
| Heal pickup rate × (Q-108) | `healDropMultiplier` | **1.5** | 1.0 | 1.0 (Q-112) | E 1.25–2.0 · H 0.5–1.0 | `healPickups.chance` and `eliteChance` (before the `maxChance` clamp) and `maxPerWave` (rounded up: Easy 3 / 5 / 5 / 6); not `healFraction` |
| Boss and mini-boss HP × | `bossHpMultiplier` | **0.80** | 1.0 | **1.30** | E 0.7–0.9 · H 1.15–1.5 | the boss's `hp` (× `hpByPlayers`); not its adds |
| Objective HP × | `objectiveHpMultiplier` | **0.80** | 1.0 | **1.20** | E 0.7–0.9 · H 1.0–1.35 | vent `ventHp` and Hunt `targetHp` totals; not terminals (their HP is the arm threshold of a sync mechanic) |
| XP per kill × | `xpPerKillMultiplier` | **1.43** | 1.0 | **0.77** | = 1 / `budgetMultiplier` (Q-113) | `xpPerThreat` |
| Currency per kill × | `currencyPerKillMultiplier` | **1.43** | 1.0 | **0.77** | = 1 / `budgetMultiplier` (Q-113) | `currencyPerThreat`; fixed rewards (quick-clear, branch, boss pick) unchanged |
| Research data × | `researchMultiplier` | **0.75** | 1.0 | **1.40** | E 0.6–0.85 · H 1.25–1.6 | the meta spec's per-run research formula |
| Bot anchor (tooling) | `anchorBotProfile` | `novice` | `human-normal` | `skilled` | — | the runner's default profile for a difficulty sweep |
| Display | `id` · `display` · `description` · `order` · `default` | `difficulty/easy` · Easy · … · 10 | `difficulty/normal` · 20 · `true` | `difficulty/hard` · 30 | — | select, HUD, results |

**Per kill vs per wave (Q-113, recommended (a)).** With per-kill rewards ÷ `budgetMultiplier`, **XP and currency per wave are the same on every difficulty** (the same normalisation co-op uses, Q-052), so prices and the level curve mean the same everywhere. Hard is rewarded with research data, not with bigger builds that refund its own difficulty. If the user picks (b), both fields are 1.0 and Easy earns ~30% less, Hard ~30% more.

**Telegraph rule.** `final = max(floor, ceil(base × telegraphMultiplier × Π ascension multipliers))`, computed once per attack at run start (`RunScaling`).
- **Enemy and boss attacks** (wind-ups, Bloater fuse, Sniper track and lock, each part scaled, floor on the total): floor **24 f**. The impact moves later; cooldowns don't change.
- **Objective and arena warnings** (Escape gas band, door seals and patterns, live-floor drops, Hunt target marker): floor **60 f** (their validators). The warning **starts earlier; the event time doesn't move**, so Escape steps, door cycles and wave length are unchanged.
- **Spawn markers** (enemy and vent, 30 f): scaled, floor 24 f.
- Easy at 1.2: Guard and Sentry 30 → 36, Lunger 36 → 44, Brute 42 → 51, Lockdown AI sweep 40 → 48, purge ring 36 → 44, Escape warning 90 → 108.

### Stacking with player count
**Everything multiplies**; co-op tables (`n`) stay as they are, difficulty multiplies on top, clamps apply last. Revive charges add.

| Resolved value | Easy 1 / 2 / 3 / 4P | Normal | Hard |
|---|---|---|---|
| Budget × (`playerMult × budgetMultiplier`) | 0.70 / 0.98 / 1.23 / 1.47 | 1.0 / 1.4 / 1.75 / 2.1 | 1.20 / 1.68 / 2.10 / 2.52 |
| Boss HP × (`hpByPlayers × bossHpMultiplier`) | 0.80 / 1.44 / 2.08 / 2.64 | 1.0 / 1.8 / 2.6 / 3.3 | 1.30 / 2.34 / 3.38 / 4.29 |
| Revive pool (`reviveCharges[n] + bonus`) | 2 / 3 / 4 / 5 | 1 / 2 / 3 / 4 | 1 / 2 / 3 / 4 |
| Elite chance, Biome 1 base 4% | 3.0 / 3.5 / 3.9 / 4.4% | 4.0 / 4.6 / 5.2 / 5.8% | 6.0 / 6.9 / 7.8 / 8.7% |

Formula: `knob(n, d) = waveValue × coopMult(n) × difficultyMult(d)`; one `RunScaling` object resolves both for every system (Issue 4). Out and weak players: unchanged rules (scaling by locked `n`, never by `A`). Alive caps are **not** scaled, so Hard 4P late waves spend more time at the cap; that's accepted (readability first).

### Not difficulty-dependent (and why)
| Fixed at every difficulty | Why |
|---|---|
| Telegraph floor 24 f (60 f objective warnings); Normal and Hard telegraphs ×1.0 | Pillar 1: faster telegraphs are a named twist (Ascension 2), never a hidden number |
| Alive caps, per-type `maxAlive`, attack tokens, bullet speed and density, telegraph shapes, spawn distance 8 u | Pillar 1: what's on screen and how many attack at once stays readable; an escape lane always exists |
| Elite HP × 2.25, elite threat × 3, elite visuals | elites stay a known quantity; Hard changes how often and how fast |
| Wave structure: Survive timer, Escape steps and gas, Hold charge, vent and Hunt target counts, sync windows, terminal HP, boss phases, thresholds and attack sets | mechanics teach the same lesson at every mode; Encore (A4) owns extra boss attacks |
| Soft / hard limits and quick-clear target times | each mode's anchor targets the same clear times, so the same limits and targets give the same 40–60% bonus rate (confirms the `m3-wave-types.md` §3.1 assumption) |
| Prices, rerolls, shop offers, XP curve, wave-end heal 25%, return HP 50%, second-wind numbers | economy stays one model (Q-113); Lean Stock (A3) and Thin Blood (A9) own those twists |
| Player stats, dash, friendly fire off, co-op tables | one team difficulty with no per-player scalers (Q-036) |

### Loader validation (registry lint)
1. `id` is `difficulty/<kebab>` and unique across packs; `display` ≤ 12 characters; `description` one line ≤ 70.
2. **Exactly one** loaded entry has `default: true`; `order` ties warn (broken by `id`).
3. Every multiplier is finite and **> 0** (error); outside 0.25–4.0 warns. `researchMultiplier` may be 0 (a practice mode).
4. `reviveChargesBonus` is an integer and `reviveCharges[n] + bonus ≥ 0` for n = 1–4 (0 warns: no second wind).
5. **Telegraph lint:** for every attack and objective warning × every loaded difficulty (× every ascension combo once they exist), the clamped result is ≥ its floor (guaranteed); any **unclamped** result below the floor warns "clamped by the floor". A base (Normal) wind-up under 24 f stays an error.
6. Derived clamps warn when hit: elite chance > 0.25 for any wave × `n`; elite speed > `enemySpeedCap`.
7. Unknown fields are errors (loader convention). `anchorBotProfile` is checked by the runner (bot profiles are tooling, not content).

### Acceptance bands for the bot sweeps (Issue 10)
1P, ≥ 50 seeds, god off, character start (Baseline), `run/biome-1`. Per-slot medians and HP lost against the Normal targets table above. **Pass** = boss killed and run not lost. Run after `human-normal` v1 is frozen; if v1 isn't ready, fit Easy and Hard as ratios to Normal, not absolutes.

| Mode · anchor | Per-slot clear medians | HP lost per wave | Biome pass | Run lost | Cross-checks |
|---|---|---|---|---|---|
| Easy · `novice` | within ±15% of target, p90 ≤ soft limit | Normal band ±10 points | **65–85%** | ≤ 10% | `human-normal` on Easy: pass ≥ 90%, every slot median ≤ Normal's; mixed 2P (`human-normal` + `novice`): novice out ≤ 15% of wave time |
| Normal · `human-normal` v1 | targets table | Normal bands | **55–75%** | ≤ 20% | `novice` on Normal: pass 15–45%; `skilled` on Normal: pass ≥ 90% and HP lost ≥ 10% per wave from W4 (snowball check) |
| Hard · `skilled` | within ±15% of target, p90 ≤ soft limit | Normal band ±10 points | **45–65%** | ≤ 30% | `human-normal` on Hard: pass ≤ 25%; capped time ≤ 20% at 4P W5 |

Every mode: no slot with more than 2× the average share of run deaths (spike check); 2P and 4P anchor teams' per-slot medians within ±15% of 1P; **ordering**: for each profile, pass rate on Easy ≥ Normal + 10 points and on Normal ≥ Hard + 10 points (unless both sit at the 95% ceiling). Research: for each anchor, expected research per run on its own mode ≥ the mode below (no farming Easy).

**Fit order (Issue 10):** `budgetMultiplier` (alive, HP lost) → `bossHpMultiplier` and `objectiveHpMultiplier` (boss and objective times) → `enemyDamageMultiplier` and `healDropMultiplier` (HP lost, deaths) → `eliteChanceMultiplier`. Revive bonus and telegraphs stay fixed. Each knob moves only inside its range; outside it, the report says why.

## Telegraphs
Normal ≈ **30 frames** (60 fps) for the fastest attacks. Multipliers stack, the result rounds up, then clamps to an **absolute floor of 24 frames** that no mode, ascension or modifier can break. Example: Easy 36 · Normal 30 · Ascension 2 → 26. Objective and arena warnings follow the same multipliers with their own 60-frame floor (Base modes, telegraph rule). `qa-lead`: lint every attack's final telegraph ≥ 24 frames at every difficulty.

## What each step adds to the fight (Q-239)
Spread from Normal to Ascension 5 so every step has something new to learn, matched to the tool it opens. A boss only learns something after its plain version was met on an easier step. Everything stays on later steps.

| Step | Bosses | Enemies and rules |
|---|---|---|
| Normal | Warden: longer charge chains · Lockdown AI: twin laser | Double Lunger |
| Hard | The Brood: eggs hatch · Specimen Zero: second stomp ring | Tracker Guard · Guards and Bloaters come back in later biomes |
| A1 | The Foreman comes off swinging · The Retriever drags | Rallying elites · Twin Spitter |
| A2 | Warden: live fence · Lockdown AI: diagonal purge | Cut-off Stalker · Suppressing Gunner |
| A3 | The Brood takes the other's move · Specimen Zero: undertow | Riot Guard · Braced Brute |
| A4 | The Foreman's swinging load · The Retriever uses both hands | elites with two traits · Mortar Sentry · Sapper |
| A5 | - | every warning 15% shorter, never under 24 f · Crowd Slammer |

Specs: `content/enemies/ladder-variants.md`, `content/mechanics/elite-rallying.md`, "On the ladder" in each boss spec. Data: `fromDifficulty` / `beforeDifficulty` on a boss's pattern conditions and director entries, `from` on its numbers, `variant` on an enemy, `eliteTraits` on a step.

**No friendly fire on any step** (user, Q-240). Kept for A6 and up: Leaking Bloater, one shop card fewer, dearer revives, 2 branches with one always trouble, a modifier on every wave, less healing between waves.

## Medium bullet density + universal dash
Enemy shots are a real dodge layer, readable and timed around the dash's cooldown. Ranged enemies must never fill the screen. At any moment a player should be able to see an escape lane.

## Watch for
Run-ending spikes · late-run snowballing · death spirals · one player carrying, or one becoming irrelevant · branch rewards that are always or never picked (Extra XP and Special shop especially).

## Open / TBD
- *Decided:* 4P revive pool is 4 (Q-061); no friendly fire on any step (Q-240); a wave at its hard limit fails and the run continues (Q-063), costing only the branch reward (Q-092); rewards never shrink past the soft limit (Q-091); mechanics adapt to players still up while numbers use the run count (Q-060).
- Dash numbers (tune in prototype) · revive channel time and base charge price · target TTK per enemy archetype · `g`, `S`, `B0` (balance sim).

## Review notes

### 2026-11-03 whole-design review: **Revise** (full report: `docs/reviews/2026-11-03-whole-design.md`)
- Run length (Q-050) and co-op XP/currency scaling (Q-052).
- Ascension 2 breaks the telegraph floor; Ascension 5 is ambiguous; Ascension 6 removes the choice at 2-branch points.
- Scaling basis: count at wave start vs alive players (Q-053). Consider a 4P revive pool of 4.
- Co-op table lacks rows for Purge quota, Hold charge rate, vent HP, Hunt elite HP and currency.
- Returning HP at wave end is undefined. Ascension 7 friendly fire hurts the weaker player's teammates most.

**Revision 2026-11-03:** resolved run timing budget (~35 min), XP/currency per-kill scaling and the missing co-op rows, locked-`n` scaling, solo second wind, 24-frame telegraph floor, Ascension 5/6 wording, soft limits (shrinking rewards + gentle ramp + hard limit), return HP and wave-end order, friendly fire moved to A10 at 25% damage; still open: 4P revive pool (user), alive cap (art squint test), budget constants (balance sim).

### 2026-11-03 qa-lead (M1 QA plan, `docs/qa/test-plans/m1-combat-feel.md`)
- **G23 Survive spawn rules (decision):** at the alive cap, does unspent budget pause, bank or drop? Do husks (Bloater, explosive elite) and rising Sentries count toward the cap? What is the minimum spawn distance from players? The base elite chance and elite HP × aren't set (only the 1–4P multipliers are; balance proposes HP × 2.0–2.5). The per-type on-screen caps and attack tokens in the enemy specs need a home in wave data. Issue 22's "spend within one enemy's cost" test depends on the first question.

**Revision 2026-11-04 (M1 QA gap G23):** added Survive spawn rules: spending pauses at the alive cap (one purchase held, the rest dropped, no catch-up), husks don't count but rising Sentries do, per-type caps and attack tokens live in enemy data (waves may only lower caps), min spawn distance 8 u + 30 f in-frame spawn marker, base elite chance 4% at ×3 threat cost, elite HP ×2.25. Numbers inside existing decisions, so no open question. Code follow-up: placeholder wave `minPlayerDistance` 6 → 8; the spawner already drops credit at the cap.

**Revision 2026-11-06 (M3 Issue 1):** wave-type parameters, spawn rates, limits, 1–4P rules and Biome 1 pacing moved to `content/waves/m3-wave-types.md`; summary above. Soft limit aligned to `core-loop.md` (−10%/10 s floor 50% on currency only, +10%/10 s spawns cap +30%); Hold uses active players; Hunt/Lockdown HP rows are totals split over an extra target/vent at 3P+. Open questions OQ-1–OQ-5 are in the spec.

### 2026-11-06 game-director (M3 specs digest: `docs/reviews/2026-11-06-m3-specs-digest.md`): **Revise** (light)
- "Solo second wind" still says 40% / 1.5 s + pulse. Settled: the built **50% HP, 2 s down, 2 s invulnerability**, no pulse in M3; add the pulse only if the playtest trips your "< 25% die within 10 s" check (digest C1).
- OQ-1–OQ-5 → Q-091, Q-092, Q-097, Q-098, Q-099. Boss soft limits = add ramp, no enrage; boss hard limits → Q-094.

**Revision 2026-11-06 (Q-091 to Q-099):** wave summary follows the user's decisions: no reward shrink past the soft limit (spawn ramp only), fail = branch reward only, +1 Hunt target / vent at 3P+, Hold one meter per zone, new quick-clear bonus (spec §3.1); fixed-rewards row names it. Solo second wind set to the built 50% / 2 s / 2 s with no pulse in M3 (C1).

**Revision 2026-11-13 (playtest debrief C1, F03–F07; user: "c1 retuning might need to apply to all"):** new section "Human-strength baseline". It covers what today's bots do vs a human (perfect aim at full rate, two starting weapons, beam-only dodge, god-mode sweeps), the `perfect` / `human-normal` / `novice` bot profiles with knob values, the calibration against this playtest, Normal 1P targets per slot plus 2–4P, mixed-team and mode-anchor checks, and first-guess knob moves across the whole biome (B0 120 → 100, W1 ×0.9 and HP ×0.8, vents ×0.65, Hunt ×0.75, Warden 2,400 HP, Lockdown AI 2,400 HP with 7 s windows, boss/objective HP by N). Status → Proposed. Needs: level-boss-designer (boss ranges), balance-analyst (C1–C3 economy), tech-architect (profile registry, runner flags).

### 2026-11-13 level-boss-designer (playtest C1 / C12: boss structure vs your knobs E1–F4)
Boss **structure** changes, Proposed in `content/bosses/warden-unit.md` and `lockdown-ai.md`, that shorten the fights without touching HP. They overlap some of your knobs, so please **sweep HP (E1, F1) after they land**, or the cut gets stacked twice (estimates are mine, at today's HP):
- **Warden** (≈ −15–20% length): **Jammed** after a wall slam (recovery 60 → 90 f, +50% damage taken); Overdrive at **35%** (was 30%) with **armor 0** (agrees with your E2's phase-3 value; your P1–2 armor 5 is yours to sweep); **1 Sentry pod at A = 1**. **E3** chain length 2 at every A: accepted as a sweep knob (no code); keep 3 if phase 3 lands inside your "≤ 25 s" band without it. **E4** P3 gap 40 f: fine.
- **Lockdown AI** (≈ −25–30%): windows **7 / 8 / 8, solo 7** (your F2 is 7/7/7; I'd keep 8 s for a **synced** window, since syncing is the co-op skill it rewards; spec range widened to 5–9 s); relight 3 → 2 s (= F3); fail relight 2 → 1.5 s; phase-2 regroup 6 → 3 s with terminals lighting as the seal warning starts (dead time ~9.5 → ~4 s); new **Meltdown** at 10% (shell open for good). `overrideDamage` 60 (F3) is inside the spec range: fine. Your "6–9 core windows" check matches my 2 / 2 / 2 + Meltdown.
- Base-HP ranges in the boss specs get re-based by me once your sweep settles, as you note.
- **Vents (W3 / W5, D1):** the checkpoint cover no longer shadows vents (bA, V2 and the pocket wall moved, `containment.md`), and V4 is a shorter walk. Measure vent break time after the move before committing D1's ×0.65.

### 2026-11-13 difficulty-designer: Base modes spec (M4 Issue 1) — **Proposed**
- "Base modes (draft)" → a build-ready spec: 13 knobs × Easy / Normal / Hard with values, sweep ranges and field names in a new `registries/difficulties.json` (one entry per difficulty; optional fields default to neutral so add-ons list only changes; Normal reproduces the golden hash).
- Telegraph rule extended to boss attacks and objective warnings (60 f floor; warnings start earlier, events don't move). Co-op stacking: multiply, clamps last, revives add. A "not difficulty-dependent" list (pillar 1), loader lint, and acceptance bands per mode with anchors `novice` / `human-normal` v1 / `skilled` (Hard anchor changed from `perfect` to `skilled`, the profile with perfect aim and reliable dodges).
- New user questions: **Q-112** (how Hard punishes beyond +30% enemies: damage vs heal drops) and **Q-113** (per-wave income flat across difficulties). Values in the table follow the recommendations.
- Needs: tech-architect (`RunScaling`, registry), systems-designer (meta spec reads `researchMultiplier`), ui-ux-designer (select shows `display` + `description`), balance-analyst (Issue 10 sweeps).

### 2026-11-14 qa-lead (M4 QA plan, `docs/qa/test-plans/m4-meta-difficulty.md`)
- **G02** `researchMultiplier` values with no exact binary form round wrong in `double` (0.70 × 45 → 31). Hold multipliers as fixed-point.
- **G03** Your research ordering check ("expected research per run ≥ the mode below") should also compare **research per minute** against a floor-farming policy (clear W1, wipe in W2) per mode, with menu time; a ×0 practice mode still earns the flat floor on a loss.
- **G06** Replays store the difficulty ID only; Issue 10 retunes values in data, so older replays desync silently. Ask tech-architect for a content hash (or resolved `RunScaling`) in the header with a verifier warning.
- **G07** `eliteSpeedMultiplier` is written as × `moveSpeed`; `interactions.md` §5 puts difficulty speed mods in the additive move-speed pool with chill. Pick one (recommend the pool). The other knobs need interaction rows (enemy damage × before DR and the vulnerability pool; projectiles that change owner; telegraph × vs stun/freeze interrupts).
- **G08** Objective warnings that start earlier: define what happens when the scaled warning would start before the wave start or the previous step's event (proposal: clamp the start; the lint warns).

### 2026-11-14 main session (M4 Issue 4 build: `registries/difficulties.json`, `RunScaling`)
Built with Q-112 (a) and Q-113 (a). Normal reproduces the golden hash and the 50-seed sweep bit for bit. Readings chosen where the spec left room (owner: confirm or change):
- **G07 elite speed:** × the elite's walking speed after slows and haste, clamped at `enemySpeedCap` (never lowered if already above it); dashes, lunges and bullets unchanged. Not the additive pool.
- **G08 warnings:** the Escape warning starts earlier, clamped to the wave start / previous seal; the seal tick never moves. Lockdown AI door and drop warnings are state-machine timers that start at their trigger (threshold, window end, pattern pick), so per G08 they can't start earlier: unscaled.
- **Live floor** (Lockdown AI stripe) is treated as a boss attack: warning × telegraph with the 24 f floor, its impact moves later; its damage takes `enemyDamageMultiplier`.
- **Floors never raise a base:** spawn markers and warnings use `max(min(base, floor), ceil(base × m))`; attack wind-ups use `max(24, ceil(base × m))` (as before at ×1). Ticks use decimal maths (1.2 × 30 = 36).
- **Sniper:** the whole telegraph is scaled (floor on the total); the track part is scaled separately, so lock = total − track.
- **Elite chance clamp:** a difficulty never raises the chance past 0.25 or past the unscaled chance, whichever is higher (test content with chance 1 stays 1).
- **Budget counts** (Purge quota, `minAlive`, Hunt escorts): round half away from zero, min 1; 0 stays 0. Boss adds come out of the scaled wave budget; ability adds (Warden/AI deploy) keep their counts (attack sets don't change), but get `enemyHpMultiplier`.
- **Enemy HP** applies to budget, per-second and ability spawns and escorts; not bosses, vents, Hunt targets, terminals or console spawns.
- **Enemy damage** is applied at the source (hit, ring, body, bullet at fire time, contact, fuse and elite death bursts, boss hazards), before armor and DR. Escape gas and arena zones are unchanged.
- **Heal drops:** chance × before the `maxChance` clamp; `maxPerWave` × rounded up.
- **Not built here:** `researchMultiplier` is loaded and validated only (Issue 5); `run.difficulty` isn't saved to the profile yet (the client keeps the last pick for the session and retry); G06 content-hash warning not added (replays already carry the content fingerprint).

### 2027-01-01 main session (0.2 Issue 4, `docs/balance/2027-01-01-smarter-bots.md`)
- The measured column of "The ladder" used bots that left most of their money unspent. With bots that shop, Easy to A5 alone are 76 / 75 / 95 / 92 / 86 / 88 / 83 / 70%, and teams win more than one player. Nothing was retuned: Q-261.
- "Bot profiles" above describes the `-v1` bots. The new ones add look-ahead, a dash, knowledge of the new enemies, attention, and the `sensible` shopper (`BotProfile.cs`). "The shop isn't the gap" turned out wrong.

### 2027-01-01 main session: new targets for the ladder (**Proposed**, Q-262)
The old targets gave each step a different player, so Hard (good player, 55%) looked easier than Normal (average, 33%). Proposed: three players, every step, and each column falls. Same targets for 1 to 4 players.

| Step | New | Average | Good | Average, now | Good, now |
|---|---|---|---|---|---|
| Easy | 60% | 90% | ~100% | 100 | 100 |
| Normal | 30% | 65% | 90% | 75 | 99 |
| Hard | 10% | 45% | 80% | 36 | 95 |
| Ascension 1 | - | 40% | 75% | 30 | 92 |
| Ascension 2 | - | 35% | 70% | 27 | 86 |
| Ascension 3 | - | 30% | 65% | 19 | 88 |
| Ascension 4 | - | 20% | 50% | 20 | 83 |
| Ascension 5 | - | 10% | 35% | 15 | 70 |

- **What it means for an average player:** beats Normal in one or two tries, Hard in two or three, Ascension 5 in about ten. Ascension 1 to 3 fall slowly because each also hands out a new tool; 4 and 5 only add threats.
- **The average column is already close. The good one is far off.** So the retune should slow down strong builds, not make every enemy tougher: that would push average players under their targets.
- **Second target, how far runs get** (average player): on Normal 80% beat biome 1 and 65% the run; on Hard 75, 60 and 45%. Today 83 to 97% of the losses of new and average players fall in biome 1, and whoever beats the Lockdown AI nearly always wins Normal.
- "Now" is one player, bots, 2027-01-01. The levels are estimates until Issue 8.
