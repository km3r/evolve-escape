# Difficulty

Status: Draft (structure decided 2026-11-03; numbers are proposals) · Owner: difficulty-designer · Last updated: 2026-11-06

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
| Hunt target HP (total) × | 1.0 | 1.6 | 2.1 | 2.6 | split over +1 target at 3P+; escorts from the budget |
| Purge quota × | 1.0 | 1.6 | 2.1 | 2.6 | = `playerMult`, so wave length holds |
| Lockdown vent HP (total) × | 1.0 | 1.6 | 2.1 | 2.6 | = `playerMult`, split over +1 vent at 3P+ (`m3-wave-types.md`) |
| Hold charge rate | 1.0 | see rule | see rule | see rule | per zone `base × (0.5 + 0.5 × min(k, A)/A)` (k up players inside, A active); total charge the same for every `n`; with 2 zones each needs 0.5 (1P) / 0.75 (2P+) of it (spec) |
| Escape seal speed × | 1.0 | 1.0 | 1.0 | 1.0 | pursuers from the budget |
| **XP per kill ×** | 1.0 | 0.63 | 0.48 | 0.38 | `1 / playerMult`; every player still gets the full (scaled) XP of each kill → ~20 levels at any `n` (Q-052) |
| **Currency per kill ×** | 1.0 | 1.25 | 1.43 | 1.54 | `n / playerMult` → flat per-player income (Q-052) |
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
- *Decided:* 4P revive pool is 4 (Q-061); friendly fire is the top ascension level (Q-062); a wave at its hard limit fails and the run continues (Q-063), costing only the branch reward (Q-092); rewards never shrink past the soft limit (Q-091); mechanics adapt to players still up while numbers use the run count (Q-060).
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
