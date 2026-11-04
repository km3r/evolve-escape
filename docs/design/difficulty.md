# Difficulty

Status: Draft (structure decided 2026-11-03; numbers are proposals) · Owner: difficulty-designer · Last updated: 2026-11-04

## Structure (decided)
- **Easy / Normal / Hard**, available from the start.
- **Ascension levels** unlock after a win (proposal: after the first Normal win). Each one stacks one named twist on top of the base mode. The first profile to unlock an ascension level unlocks it for the whole group (owner call).
- **One difficulty for the whole team** (Q-036). No per-player difficulty and no per-player assists that change difficulty. **Input settings** (aim-assist strength, remapping, hold/toggle, deadzones) are per player; **visual settings** (shake, flashes, colorblind mode, text size) are global, because everyone shares one screen (Q-043).
- **No permanent power between runs**, so difficulty is never padded by meta upgrades.
- **Player count `n` is locked at run start** (Q-053). Every co-op knob below uses `n`, never the number of players still alive. An unplug pauses the game until the pad reconnects.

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
Target lengths average ~50 s across the wave-type mix. Lengths are the same for every `n` (quotas and HP scale instead).

| Type | Pressure source | Tuning knob | Target | Soft limit | Hard limit |
|---|---|---|---|---|---|
| Survive | spawn budget over the timer | budget curve | 40–55 s timer | — | timer |
| Purge | quota size vs. spawn rate | quota + rate | ~50 s | 70 s | 100 s |
| Hunt | marked elite HP/behavior + escorts | elite tier, escort budget | ~50 s | 70 s | 100 s |
| Hold | spawns aimed at the zone | budget + charge rate | ~55 s | 75 s | 110 s |
| Lockdown | vent output + vent HP | budget + vent HP | ~55 s | 75 s | 110 s |
| Escape | the closing arena + pursuers | seal speed | ~45 s | — | seal timer |

### Soft limits: shrink rewards, ramp gently (proposal)
A team that's slow is usually behind; ramping spawns hard would turn "behind" into a death spiral. Instead, past the soft limit:
- **Rewards shrink:** XP and currency per kill × `max(0.3, 1 − 0.1 × t/10)` (t = seconds past the soft limit).
- **Gentle spawn ramp:** spawn rate × `min(1.3, 1 + 0.05 × t/10)`.
- **Hard limit:** the wave ends and the objective counts as failed: no wave-clear bonus and no branch reward (a Hunt target escapes). The run continues.

Check: < 10% of untimed waves pass the soft limit; run deaths in waves that pass it are no higher than in neighboring waves.

## Spawn budget (draft formula, to tune)
`budget(biome, slot) = B0 × S^(biome − 1) × (1 + g)^(slot − 1) × typeMult × playerMult(n) × modeMult × ascensionMult`
- `slot` = 1–6 (W1, W2, W3, mini-boss wave, W4, W5). Proposal: `g = 0.12`, `S = 1.8`. The mini-boss's threat cost comes out of its wave's budget.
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
| Spawn budget × (`playerMult`) | 1.0 | 1.6 | 2.1 | 2.6 | more enemies first |
| Enemy HP × | 1.0 | 1.1 | 1.2 | 1.3 | spongier second |
| Elite chance × | 1.0 | 1.15 | 1.3 | 1.45 | |
| Boss and mini-boss HP × | 1.0 | 1.7 | 2.3 | 2.9 | |
| Hunt marked-elite HP × | 1.0 | 1.6 | 2.1 | 2.6 | escorts come from the budget |
| Purge quota × | 1.0 | 1.6 | 2.1 | 2.6 | = `playerMult`, so wave length holds |
| Lockdown vent HP × | 1.0 | 1.6 | 2.2 | 2.7 | vent output from the budget |
| Hold charge rate | 1.0 | see rule | see rule | see rule | `base × (0.5 + 0.5 × inZone/n)`: full rate needs everyone in the zone; charge needed is the same for every `n` |
| Escape seal speed × | 1.0 | 1.0 | 1.0 | 1.0 | pursuers from the budget |
| **XP per kill ×** | 1.0 | 0.63 | 0.48 | 0.38 | `1 / playerMult`; every player still gets the full (scaled) XP of each kill → ~20 levels at any `n` (Q-052) |
| **Currency per kill ×** | 1.0 | 1.25 | 1.43 | 1.54 | `n / playerMult` → flat per-player income (Q-052) |
| Fixed currency rewards (Extra money branch, wave bonuses) | 1.0 | 1.0 | 1.0 | 1.0 | paid to each player in full |
| Shared pickups (heals, rerolls) per wave × | 1.0 | 1.3 | 1.6 | 1.9 | heals hit everyone nearby, so less than linear |
| Revive charges (run-wide start pool) | 1 | 2 | 3 | 4 | decided (Q-038, Q-061) |
| Bought revive charge price (team total, split across wallets, Q-054) × | 1.0 | 1.6 | 2.1 | 2.6 | per-player share ≈ 1.0 / 0.8 / 0.7 / 0.65 |

Checks: run-end level per player 20 ± 1 at every `n`; per-player currency per wave at 4P within ±10% of 1P. Elites give more XP and are more common at 4P; `balance-analyst` confirms with the sim and trims `XP per kill` if 4P runs end > 1 level ahead.

### Out, weak and carried players
- **Scaling never drops when someone is out** (Q-053). A team down a player faces full-`n` pressure; revive charges are the release valve. Alive-count scaling would reward letting the weakest player stay down.
- Out players still get XP (they spectate) (assumption; `coop.md` to confirm), so a weak player doesn't fall behind in levels. They lose currency for the rest of the wave.
- **Wave-end order (proposal):** wave ends → remaining enemies despawn → uncollected currency is pulled in → **out players return at 50% max HP** → partial heal (25% max HP) for everyone → level-up picks and shop. So a returning player starts the shop at 75%. Check: deaths in the first 15 s of the next wave are within ±20% between returners and survivors; if being out beats limping, drop the return to 35%.

### Solo second wind (Q-054)
In solo a revive charge triggers automatically at 0 HP (proposal): down for 1.5 s (invulnerable), then back up at **40% max HP** with 1.5 s of invulnerability and a no-damage knockback pulse (~4 units) that also clears enemy bullets in that radius. It spends the charge. No charge left = run over. Co-op never gets a second wind (everyone out = run over). Check: < 25% of second winds end in a death within 10 s.

## Base modes (draft)
| Mode | Intent | Knobs |
|---|---|---|
| Easy | learn the game; casual couch nights | −30% budget, telegraphs ×1.2, +1 revive charge |
| Normal | the intended experience | baseline |
| Hard | for players who've won Normal | +30% budget, faster elites, fewer heal drops (telegraphs unchanged) |

## Telegraphs
Normal ≈ **30 frames** (60 fps) for the fastest attacks. Multipliers stack, the result rounds up, then clamps to an **absolute floor of 24 frames** that no mode, ascension or modifier can break. Example: Easy 36 · Normal 30 · Ascension 2 → 26. `qa-lead`: lint every attack's final telegraph ≥ 24 frames.

## Ascension (draft ladder; each adds one twist with a one-line description)
| # | Name (placeholder) | What the player reads |
|---|---|---|
| 1 | Veterans | Elites gain one random extra trait. |
| 2 | Quick Draw | Enemy telegraphs are 15% faster (never below 24 frames). |
| 3 | Lean Stock | Shops show one fewer offer. |
| 4 | Encore | Bosses gain an extra attack per phase. |
| 5 | Costly Lives | Bought revive charges cost double (each revive still uses one charge). |
| 6 | Rigged Routes | Choice points show at most 2 branches, and one always carries an extra wave modifier. |
| 7 | Hunters | Ranged enemies lead their shots at where you're moving. |
| 8 | Alarm Protocol | Every wave rolls at least one modifier. |
| 9 | Thin Blood | The between-wave heal is 15% instead of 25%. |
| 10 | Crossfire | Friendly fire is on: your attacks hurt allies for 25%. |

**Crossfire (Q-042) is last on purpose**: it hurts the weaker player's teammates most, so only a group that has cleared everything else meets it. Rules (proposal): ally damage = 25% of normal, capped at 10% of the target's max HP per hit; no crits, statuses, reactions or procs on allies (keeps cascades out); kill credit unchanged. Solo: your own blasts and patches hurt you at 25%. Check: allies cause ≤ 15% of team damage taken at A10.

## Medium bullet density + universal dash
Enemy shots are a real dodge layer, readable and timed around the dash's cooldown. Ranged enemies must never fill the screen. At any moment a player should be able to see an escape lane.

## Watch for
Run-ending spikes · late-run snowballing · death spirals · one player carrying, or one becoming irrelevant · branch rewards that are always or never picked (Extra XP and Special shop especially).

## Open / TBD
- *Decided:* 4P revive pool is 4 (Q-061); friendly fire is the top ascension level (Q-062); a wave at its hard limit fails (no wave rewards) and the run continues (Q-063); mechanics adapt to players still up while numbers use the run count (Q-060).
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
