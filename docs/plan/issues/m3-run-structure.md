# M3 Run structure: issues

Parent PRD: `docs/plan/first-playable-prd.md` · Milestone outline: `docs/plan/milestones.md` · Created: 2026-11-06 (breakdown approved by the user 2026-11-06)

Order = dependency order. M3 is solo, but every system works for 1–4 slots (bots fill the rest). Issues 1, 2, 3, 11 and 12 can start right away; the wave-type, choice and boss issues use **placeholder content** until Issue 1's specs land, then swap in the real data without code changes.

**Cross-cutting rules for every issue:**
- Content is data; new kinds of things are registries; new logic is a plug-in with a contract test (`docs/tech/extending.md`). Biomes, waves, arenas, branch rewards and bosses are data files; wave types are objective plug-ins registered by ID.
- **Each wave-type and boss issue ships the bot behaviour it needs**, so `evolve-runner run` and `evolve-runner economy` can play a whole biome headless.
- Mechanics adapt to players still up (min(A, needed)); numbers keep the run's player count (Q-053, Q-060).
- Each system ships its debug-console commands and keeps the add-on fixture, the registry lint, the golden hash (updated on purpose), the bot runner and the engine self-test green.
- Numbers are proposals from the design docs and live in data (`core-loop.md`, `levels-and-bosses.md`, `difficulty.md`).

| # | Title | Type | Blocked by | Status |
|---|---|---|---|---|
| 1 | M3 content specs + M3 QA plan | HITL | — | **Done** 2026-11-07 (specs approved by the user: Warden Unit, Lockdown AI, Containment, M3 wave types, branch rewards, ui-ux §11–§17; decisions Q-091–Q-100; digest `docs/reviews/2026-11-06-m3-specs-digest.md`; QA plan `docs/qa/test-plans/m3-run-structure.md` (97 cases, incl. the deferred M2 checklist)) |
| 2 | Biome run structure | AFK | — | **Done** 2026-11-06 (`biomes/` kind: `slots` of a fixed `wave` or `branches` (wave + reward), optional `role` (`mini-boss`, `boss`); runs list `waves` (M2, flat) or `biomes`; the world plays a slot list, choice slots play branch 0 until Issue 9; `RunView` adds biome, slot-in-biome and role; `SlotAt`/`WaveIdAt`; HUD "CONTAINMENT 4/7 · MINI-BOSS", break "next: …"; `run/biome-1` with a placeholder Containment (7 Cellblock Survive slots); golden updated (chosen branches hashed)) |
| 3 | Objective HUD + Purge | AFK | — | **Done** 2026-11-06 (`ObjectiveResult`/`WaveView` carry a 0–1 progress; the HUD draws a bar under the objective line (ui-ux §11 refines the look); `objective/purge` with `quota` (1 value or 4 by run player count), contract-tested; `wave-type/purge`; budgets take `sustain` so untimed waves never run out of enemies; placeholder `wave/cellblock-purge` as Containment W2; numbers wait on `m3-wave-types.md` approval) |
| 4 | Soft and hard limits | AFK | 3 | **Done** 2026-11-06 (waves take `softLimitSeconds`; `progression.json` `softLimit`: −10% currency per 10 s from the limit (floor 50%), spawns +10% per step (cap +30%), `shrinkXp` false (wave-types recommends no; systems says yes: Issue 1 review); the hard limit fails the wave and the run goes on (cleanup, returns, heal, break; `WaveTimedOut` for Issue 9's reward loss); a wipe still ends the run; HUD chips "rewards −20%" and "FAIL IN 12s"; placeholder Purge 70/100 s; golden updated (hash field only)). 2026-11-07: Q-091 (soft limit ramps spawns only, `currencyStep` 0) and Q-099 fast-clear bonus: waves take `targetSeconds` (below the soft limit); a Success by the target pays every active player `progression.json` `timeBonus.amountByWave`, fading 25% per full 5 s after it, 0 at the soft limit; never on a hard-limit fail; HUD chip "fast-clear bonus +N") |
| 5 | Hunt | AFK | 3, 4 | **Sim done** 2026-11-06 (objective directors: an optional `IObjectiveDirector.Tick` with hashed `ObjectiveState` and a narrow `IObjectiveWorld` (spawn/mark targets, escorts); `objective/hunt`: `targets` by player count (Q-097: +1 at 3P+, total HP split), `targetHp`, `targetPool`, staggered spawns inside the frame ≥ 10 u from players, elite with a random trait, escorts; ends when every target is dead; placeholder `wave/cellblock-hunt` in Choice 2 with Bonus item. Target chevrons, edge pointers and sockets landed; 2026-11-08: each target pays its own reward (`rewardThreat`, 20 × slotMult, split at 3P+, lost if it escapes) and the camera frames targets when it can) |
| 6 | Hold | AFK | 3, 4 | **Done** 2026-11-06 (`objective/hold` (Q-098): one meter per zone, all must fill; rate `base + (1 − base) × min(k, A) / A`, `baseShare` 0.5; `zoneShare` and `zoneRadius` by player count; empty zones hold their charge; out players never count; objectives publish `ObjectiveZones` for the HUD (floor rings with a fill arc); bots walk to an unfilled zone, spreading over zones; placeholder `wave/cellblock-hold` as the fixed W4. Issue 17 moves zones to arena layouts) |
| 7 | Lockdown (vents) | AFK | 3, 4 | **Done** 2026-11-07 (enemy field `objectiveTarget` (interactions.md §11.2): damage only; no statuses, no on-hit, no credit or rewards; auto targeting picks one only when no enemy is in range; mines don't trigger on it; `enemy/vent`; `objective/lockdown`: vents by player count (+1 at 3P+, total HP split), the wave's spawns come out of the open vents at `floor + (1 − floor) × open/total`, camped vents (player ≤ 4 u) pass their share on; bots shut them; placeholder `wave/cellblock-lockdown` on Choice 1's Exchange branch. Implemented as an enemy flag rather than the spec's `target-kinds` registry (two kinds; the engine owns both). Issue 17: arena sockets) |
| 8 | Escape | AFK | 3, 4 | **Done** 2026-11-07 (`objective/escape` (interactions.md §11.5): gas steps from the far side toward the pad, each warned `warningTicks` (90) ahead; the gas takes 15% max HP/s 4×/s from players (ignores armor, dodge, DR; never on-hurt) and pursuers (no credit, no drops); the pad opens after the second-to-last step; up players on it are exited: locked, invulnerable, still firing; ends when every up player has exited; pursuers spawn from the gas side; a second wind in gas stands up on open floor; HUD draws gas and the warning band; bots head for the pad (zones gain a `goal` flag); placeholder `wave/cellblock-escape` on Choice 2 with Special shop (bands ~8 u on Cellblock A; the freight-dock arena in Issue 17 meets the 5.5 u rule)) |
| 9 | Choice points + branch rewards | AFK | 2 | **Sim done** 2026-11-06 (`registries/branch-rewards.json` rows → `reward/…` plug-ins (none, grant-currency `amountByWave`, grant-xp `fractionOfLevel`, item-pick, shop-rules (Issue 10), exchange stub) and `branch-condition/min-active-players` (Exchange hidden in solo); branches take `default`, slots a `fallback`; lint: unknown reward, duplicate rewards, two defaults; `action/vote` (−1 clears), resolved the tick the break ends (most votes, ties random on the votes stream, none = default); reward paid at wave-end step 2b, never for a hard-limit fail; Bonus item = a new `PickKind.Item` after the level-ups (no reroll; minimal item card in the break screen); console `vote <p> <n>`, `branch force <n>`; placeholder Containment pairs. The shared vote board (ui-ux §12) landed with the M3 UI pass; bots vote, rotating branches by seed; 2026-11-08: the wave intro says how a vote resolved (chosen by / tie · random / no votes · default)) |
| 10 | Special shop branch | AFK | 9 | **Sim done** 2026-11-07 (`shop.json` `specialShop`: 5 cards, tier odds +3 waves, a guaranteed recipe card (a fusion partner of a weapon held at the fusion tier, tier ≥ 2), fusion fee −40% (floor 25%); that break only, rerolls included; `SpecialShopOpen`. The 5th card fits (narrower cards, names step down to 18 px). 2026-11-08: items have a `rarity` (1–3, set from price as an assumption); the Special shop doubles rare items and guarantees an uncommon item card; Bonus item cards are weighted 40/45/15 with at least one uncommon) |
| 11 | Wave-end order: currency pull-in and step order | AFK | — | **Done** 2026-11-06 (pull-in already existed from M2 (even split, out players included); now every zone despawns at wave end, friendly too, with its tick timers, and character mechanics reset (Overclocked heat 0, vent ends); `WaveEndOrderTests` checks steps 2–4 and the "what stops" rows; step 2b (branch rewards) lands with Issue 9) |
| 12 | Solo second wind | AFK | — | **Done** 2026-11-06 (`combat.json` `reviveCharges` [1,2,3,4] and `secondWind` (2 s delay, 50% HP, 2 s full invulnerability; core-loop values, `difficulty.md` says 40% / 1.5 s: to settle in the Issue 1 review); solo runs only: going out spends the charge, a pending second wind isn't a wipe; wave end cancels it (charge stays spent); 2P+ keep returning at wave end until M5; objective line shows "SECOND WIND" (ui-ux §14 refines); golden updated (hash fields only)) |
| 13 | Boss framework + Warden Unit mini-boss | AFK | 1, 2 | **Sim done** 2026-11-07 (enemy `boss` block: phases by HP share with per-phase armor, HP clamps at each threshold (a burst can't skip one), a 120 f breather (shielded, behaviours paused), HP by player count; `BossBar` view; `objective/boss` (the boss walks in, adds from gates, ends on its death; the hard limit = it withdraws, the wave fails, the run goes on); `behaviour/warden-unit`: one attack at a time: rotating Sweep beam (twin in phase 3) then Overheat (+25% damage taken, 60 f), Ram charge to the first wall (chains of 3 in phase 3), Shock ring after charges from phase 2, Sentry pods at the start of phases 1–2 (pods by A); new enemy-context hooks (ring hits, body hits, adds, damage windows, free points); wind-up lint as for all behaviours; `enemy/warden-unit`, `wave/warden-unit` in the mini-boss slot. **Left:** the yard arena with breakable pillars and the fixed camera (needs per-slot arenas, Issue 17), the boss block (ui-ux §13.1) landed with the M3 UI pass; 2026-11-08: breakable pillars (800 HP, a ram charge breaks one with a 40 f recovery), the fixed arena-fit camera, bots dash across live beams. a clear pays a free item pick (Q-103, a fixed slot `reward`); a withdraw loses it) |
| 14 | Lockdown AI part 1: doors, terminals, core window | AFK | 13 | **Sim done** 2026-11-07 (runtime doors on the arena: they block bodies and pathing (flow-field dynamic cells), never shots; bodies inside a rising door are pushed out; warnings 90 f ahead; enemy `Shelled`: no damage, statuses, hits or targeting; `objective/lockdown-ai`: intro, phase 1 lights one terminal at a time (farthest first, then clockwise), a lit terminal is an objective target armed by breaking it (`overrideDamage` 80), arming opens the core 5 s; thresholds 70/35% raise the line, then the cross; phases 2–3 light every terminal and need `max(1, min(A, sectors) − stallDrops)` in different sectors within the sync window (3/4 s by A, +1 s per fail, cap +4; after 3 fails in a row one fewer); the open anchored boss is a high-priority auto target; bots shoot lit terminals and the open core; HUD draws doors and warnings; `enemy/lockdown-core`, `enemy/terminal`, `wave/lockdown-ai` in the boss slot. The sync windows (planned for Issue 15) landed here) |
| 15 | Lockdown AI part 2: phases, sync windows, attacks | AFK | 14 | **Sim done** 2026-11-07 (`behaviour/lockdown-ai` on the core, one attack at a time with a gap: Sweep laser (120°, r 24, through doors) every 6/6/8 s, Turret deploy (Sentry pods by A) every 20/20/25 s, from phase 3 a Live floor (striped hazard bands with ≥ 2 u safe lanes in the target's quadrant, warned 60 f, live 180 f, world-owned) and a Purge ring right after each window (the shell closing is flagged once); director doors: phase 2's line drops for 6 s after each window and reseals with the 90 f Door seal; phase 3's cross is 8 segments, one drops every ~10 s (solo 6 s) for 8 s, at most 2 down. 2026-11-08: the live floor hurts adds (no credit), adds come only from vents in occupied sectors (weighted by players there), arena-fit camera. **Left:** attack audio/VFX (art/audio)) |
| 16 | Results screen | AFK | 2 | **Done** 2026-11-07 with the M3 UI pass (ui-ux §11–§15): **objective block** (location + reward at stake, glyph + progress, the LIMIT track: wave clock, ◆ target, fade steps, ┊ soft mark, hatched overtime, ✗ cap; bonus chip, fail chip from `hardWarnSeconds`, OVERTIME chip); **boss block** (HP with phase ticks, phase, damage state: shielded / core sealed / core open / overheated, the Lockdown AI's sync row + zone map, limit track, PHASE n); **banners** (wave clear + quick clear + reward, wave failed + what was lost, boss down / withdrew, subject(s) lost, biome cleared / survived); edge pointers and Hunt chevrons; solo second wind (pip, ring, dimmed world, LAST LIFE); **vote board** (shared, per-player brackets and pips, 20 s board timer at 2P+, LAST CALL from the sim's grace with a `no vote` choice (−2), solo ready mode, tally in the strip / 3P quadrant, READY vote row); the 5-card shop fit; **results** (cleared / survived / lost, run track, builds, research placeholder, one player's Ⓐ → named 2 s countdown, any Ⓑ cancels, Start → hold Ⓐ main menu; back to select with the same team and last characters hovered). Sim views: `WaveLimits`, `SlotOutcomes`, `RunOutcome`, `RunTicks`, boss shell/vulnerable, `SyncView`; display fields in the wave-type and branch-reward registries; run `voteBoardSeconds`, `hardWarnSeconds`, `resultsLaunchSeconds`. Joined play now starts `run/biome-1`. Debug: `run goto <n>`, `wave time <s>`. Self-test reaches the vote board and results at 1–4P. 2026-11-08: the wave intro (type, goal, vote outcome; boss name and epithet; first-time `howTo` remembered per profile), results Build details (Y / Tab), the world desaturates on a solo down. Not built: the tie-sweep animation (the intro says "tie · random")) |
| 17 | Biome 1 content pass | AFK | 1, 5–10, 15 | **Done** 2026-11-07 (containment.md + m3-wave-types.md as data: the biome's slots and both choice points (C1 Hunt + Bonus item / Lockdown + Extra money / Survive + Normal default; C2 Escape + Extra XP default / Lockdown hardened + Special shop / Hunt (2 targets) + Exchange, 2P+); 4 new arenas (checkpoint, freight-dock, warden-yard, lockdown-core); waves name their arena and the world switches arenas between waves (layout, flow field, grid, players on the new spawns); the untimed spawn model (ramp 30→100% over 15 s, then a plateau of typeMult × r(slot) × playerMult; the soft-limit ramp multiplies it); spawns come out of the arena's vents/gates (4 u rule); Purge starvation guard and crisp end; Hunt sockets; bots vote (rotating by seed) and push to vents; the economy report gains per-slot times. Arena layouts live in each wave's params rather than as named arena overlays (still data). 50-seed god-bot sweep at 1P/4P: 0 crashes, 0 stalls, every run reaches the end, 1P median fight time 438 s vs 444 s; outlier: the hardened Lockdown fails 10/25 at 1P (`docs/balance/2026-11-07-biome1-bot-sweep.md`). 2026-11-08: Hold weights the vent nearest each unfilled zone ×2, Lockdown spawns in 2.5 s bursts, the Escape alive cap scales with the open area (floor 40%), the dock's crates break (120 HP), waves show ≥ 60% of the arena. Non-god solo bots still die in W1 (balance)) |
| 18 | M3 playtest (includes the deferred M2 checklist) | HITL | 1–17 | **Build ready** 2026-11-07 (exported `game/build/windows`, exported self-test passes; guide `docs/playtests/2026-11-07-m3-playtest-guide.md`). **Waiting on the user's playtest** |

Out of M3: wave modifiers (fog, alarms, power cuts, double currency), Easy/Normal/Hard (M4), research data itself (M4; the results screen shows a placeholder), the Exchange (M5; M3 only hides it in solo), Biomes 2–3.

---

## Issue 1: M3 content specs + M3 QA plan

**Type**: HITL
**Blocked by**: None — can start immediately

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

The specs M3 builds from, each from its template and owned by its discipline, plus the M3 QA plan:
- the Biome 1 (Containment) wave table: W1–W5 types, spawn budgets per type, the two choice points' branch pools (`level-boss-designer`, `difficulty-designer`);
- the five new wave types' parameters and layout rules (Purge, Hunt, Hold, Lockdown, Escape) and the soft and hard limits (`core-loop.md`, `levels-and-bosses.md`, `difficulty.md`);
- the branch reward table and its numbers, including the special shop (`systems-designer`, `balance-analyst`);
- `content/bosses/warden-unit.md` and `content/bosses/lockdown-ai.md` (`level-boss-designer`, `combat-designer`), with wind-up frames, shapes, counterplay and A = 1–4 rules;
- the results screen (`ui-ux-designer`);
- the M3 QA plan (`/qa-plan`), which also carries the deferred M2 playtest checklist.
New mechanics are registered in `interactions.md` (rule 4). Major choices go to `open-questions.md`.

### How to verify

- **Manual**: the user reviews the digest and moves the specs to Approved.
- **Automated**: none (docs); later issues' data validates against them.

### Acceptance criteria

- [ ] Given the specs, then every M3 wave type, branch reward and boss has numbers (ranges) and 1–4 player rules.
- [ ] Given the boss specs, then every attack lists wind-up frames (floor 24), shape, counterplay and audio cue.
- [ ] Given the QA plan, then it covers M3 and the deferred M2 checklist.

### User stories addressed

- User story 25: clear wave objectives
- User story 26: soft and hard limits
- User story 27: choice points
- User story 28: mini-boss and biome boss
- User story 32: results screen

---

## Issue 2: Biome run structure

**Type**: AFK
**Blocked by**: None — can start immediately

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

A `biomes/` data kind: a biome is a sequence of slots, `W1 W2 [choice] W3 mini-boss W4 [choice] W5 boss` (`core-loop.md` run outline, Q-037). A run becomes a sequence of biomes (M3: Biome 1 only), replacing M2's flat wave list. A choice slot picks its wave from branches (a default branch until Issue 9); the mini-boss and boss slots use placeholder waves until Issues 13–15. The break panel and HUD show where you are ("W3 of Containment · next: mini-boss"). Bots play the whole biome.

### How to verify

- **Manual**: `--run run/biome-1` plays all 7 slots (5 waves, mini-boss, boss; the choices are W3 and W5) with breaks between.
- **Automated**: a run walks every slot in order; a replay of a biome run verifies; flat M2 runs still load (or migrate) so earlier tests stay green.

### Acceptance criteria

- [ ] Given a biome file, when the run starts, then slots play in order with a break after each fight.
- [ ] Given an invalid biome (unknown wave, missing boss slot), then validation lists the error.
- [ ] Given a choice slot with no vote yet, then its default branch plays.

### User stories addressed

- User story 27: choice points (the frame they sit in)

---

## Issue 3: Objective HUD + Purge

**Type**: AFK
**Blocked by**: None — can start immediately

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

The objective line at the top of the screen for every wave type (type name, goal, progress), fed by the objective plug-in's HUD text. **Purge** as the first new type: kill a quota, scaled by the run's player count; the wave ends when it's met. Bots play it.

### How to verify

- **Manual**: a Purge wave shows "PURGE · 37 / 60" and ends at 60 kills.
- **Automated**: the objective plug-in passes its contract test; Purge ends exactly at the quota; the quota scales with player count.

### Acceptance criteria

- [ ] Given a Purge wave, when the quota is met, then the wave ends and the break opens.
- [ ] Given any wave type, then the HUD shows its objective at the top.

### User stories addressed

- User story 25: clear wave objectives

---

## Issue 4: Soft and hard limits

**Type**: AFK
**Blocked by**: Issue 3

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

For untimed waves: past the **soft limit**, currency per kill shrinks (−10% per 10 s, floor 50%) and spawns ramp gently (+10% per 10 s) (`core-loop.md`, proposal). At the **hard limit** the wave fails without losing the run: it ends, the break still opens, and the wave's branch reward is lost (assumption, Issue 1 confirms). The HUD shows the limits.

### How to verify

- **Manual**: idle in a Purge wave past the soft limit and watch the HUD and the currency per kill.
- **Automated**: currency per kill and the spawn rate follow the curve past the soft limit; the hard limit ends the wave and the run continues.

### Acceptance criteria

- [ ] Given an untimed wave past its soft limit, then currency per kill shrinks to at most the floor and spawns ramp.
- [ ] Given the hard limit, then the wave ends as failed and the run continues to the break.

### User stories addressed

- User story 26: soft and hard limits

---

## Issue 5: Hunt

**Type**: AFK
**Blocked by**: Issues 3, 4

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

Kill marked elite target(s): they spawn visibly inside the frame with escorts from the vents; a marker and the HUD track them; the wave ends when all are dead (`levels-and-bosses.md` wave-type layouts). Bots chase targets.

### How to verify

- **Manual**: a Hunt wave marks its targets and ends on the last kill.
- **Automated**: the wave ends exactly when the targets die; targets spawn inside the frame; the limits apply.

### Acceptance criteria

- [ ] Given a Hunt wave, when every target dies, then the wave ends.
- [ ] Given a target, then it's an elite, marked on screen and in the HUD.

### User stories addressed

- User story 25: clear wave objectives

---

## Issue 6: Hold

**Type**: AFK
**Blocked by**: Issues 3, 4

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

A zone (or 2–3 zones ≤ 0.6 F apart) that charges while players who aren't out stand in it; the wave ends when it's full (`core-loop.md`, `levels-and-bosses.md`). Zones never sit on hazard cells. Decal and HUD show the charge. Bots stand in zones.

### How to verify

- **Manual**: stand in the zone and watch it charge; leave and it stops.
- **Automated**: the charge rises only with a player in the zone who isn't out; the wave ends at full.

### Acceptance criteria

- [ ] Given a Hold wave, when the zone is full, then the wave ends.
- [ ] Given an out player's body in the zone, then it doesn't charge.

### User stories addressed

- User story 25: clear wave objectives

---

## Issue 7: Lockdown (vents)

**Type**: AFK
**Blocked by**: Issues 3, 4

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

3–5 spawn vents inside the frame that keep spawning until shut by damage; at least one is reachable only by aimed range or a short walk past cover. The wave ends when all are shut. Vents are targets for aimed and auto weapons. Bots shoot vents.

### How to verify

- **Manual**: shoot each vent shut; spawns stop from shut vents.
- **Automated**: shut vents stop spawning; the wave ends when all are shut; auto weapons target vents at a low priority.

### Acceptance criteria

- [ ] Given a Lockdown wave, when every vent is shut, then the wave ends.
- [ ] Given a shut vent, then it spawns nothing more.

### User stories addressed

- User story 25: clear wave objectives

---

## Issue 8: Escape

**Type**: AFK
**Blocked by**: Issues 3, 4

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

The arena shrinks toward an exit pad: gas fronts advance in 3–4 steps, each marked 90 frames ahead; sealed cells are a gas hazard for players and pursuers; the pad opens after the second-to-last step; players on it are exited (locked, invulnerable, still firing); the wave ends when every player who isn't out has exited (`levels-and-bosses.md`, Escape redesign). Bots head for the pad.

### How to verify

- **Manual**: outrun the gas to the pad.
- **Automated**: fronts advance on schedule with warnings; gas hurts players and pursuers; the wave ends when all up players exited; out players don't block it.

### Acceptance criteria

- [ ] Given an Escape wave, when every player who isn't out is on the pad, then the wave ends.
- [ ] Given a front step, then its cells show a warning 90 frames before they seal.

### User stories addressed

- User story 25: clear wave objectives

---

## Issue 9: Choice points + branch rewards

**Type**: AFK
**Blocked by**: Issue 2

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

At each choice slot the break shows 2–3 branch vote cards, each with its wave type and reward (`core-loop.md` choice points). A vote is a break command; majority wins, ties random, non-voters don't count (solo: your vote decides). Only valid branches show (story 61: Exchange is hidden in solo). Rewards in M3: Normal, Extra money, Extra XP, Bonus item (a small pick); branch rewards are a data registry.

### How to verify

- **Manual**: vote in the break before W3; the chosen wave and its reward follow.
- **Automated**: votes resolve by the rules; invalid branches never show; each reward applies once; replays verify.

### Acceptance criteria

- [ ] Given a choice point, when players vote, then the winning branch's wave plays and its reward is paid.
- [ ] Given a solo run, then the Exchange branch never shows.

### User stories addressed

- User story 27: choice points
- User story 61: only valid branches

---

## Issue 10: Special shop branch

**Type**: AFK
**Blocked by**: Issue 9

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

The Special shop reward: after its wave, the break's shop has rare stock and cheaper fusions (numbers from Issue 1, in `shop.json`). It's usually paired with a tougher wave.

### How to verify

- **Manual**: take the Special shop branch; the next break's shop shows the special stock and fee.
- **Automated**: the special stock and fusion discount apply for that one break only.

### Acceptance criteria

- [ ] Given the Special shop branch won, when its wave ends, then the break shop uses the special rules.
- [ ] Given the following break, then the shop is normal again.

### User stories addressed

- User story 27: choice points (a reward)

---

## Issue 11: Wave-end order: currency pull-in and step order

**Type**: AFK
**Blocked by**: None — can start immediately

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

Finish the wave-end order M2 started (`core-loop.md` wave-end order and same-tick order): currency pickups on the floor are pulled in and credited (split to the nearest player), then out players return, then the partial heal, then on-wave-end effects, then picks. One order, tested.

### How to verify

- **Manual**: end a wave with currency on the floor; it flies to you before the break opens.
- **Automated**: a test asserts every step's order and that no floor currency is lost at wave end.

### Acceptance criteria

- [ ] Given currency on the floor at wave end, then it's credited before the break opens.
- [ ] Given a wave end, then the steps run in the documented order.

### User stories addressed

- User story 29: wave-end order and partial heal

---

## Issue 12: Solo second wind

**Type**: AFK
**Blocked by**: None — can start immediately

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

Solo runs have 1 revive charge (Q-061): at 0 HP the charge triggers an automatic second wind, back at 50% HP after ~2 s with ~2 s invulnerability (Q-054, proposal); with no charge left, 0 HP ends the run. The HUD shows the charge.

### How to verify

- **Manual**: die once in solo and come back; die again and the run ends.
- **Automated**: the first 0 HP spends the charge and revives on schedule; the second ends the run; 2P+ runs don't use second wind.

### Acceptance criteria

- [ ] Given a solo run with a charge, when HP reaches 0, then the player is back at 50% HP after the delay.
- [ ] Given no charge left, when HP reaches 0, then the run is lost.

### User stories addressed

- User story 30: solo second wind

---

## Issue 13: Boss framework + Warden Unit mini-boss

**Type**: AFK
**Blocked by**: Issues 1, 2

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

A `bosses/` data kind: phases by HP thresholds, attacks built from behaviours/verbs, transitions with a ~2 s breather (shielded, no new adds), resist flags per `interactions.md` §5.8, a boss HP bar with phase ticks. A mini-boss wave type ends when the mini-boss dies. **Warden Unit** as data from its spec (sweeping laser, turret deploys, dash-able charge). Bots fight it.

### How to verify

- **Manual**: the mini-boss slot after W3 plays the Warden Unit; phases change with a breather.
- **Automated**: phase changes at the thresholds; every wind-up ≥ 24 frames (lint); the wave ends on the kill; bots win it at 1P sometimes.

### Acceptance criteria

- [ ] Given the mini-boss slot, then the Warden Unit wave plays and ends when it dies.
- [ ] Given a boss attack with a wind-up under 24 frames, then validation rejects it.

### User stories addressed

- User story 28: mini-boss and biome boss

---

## Issue 14: Lockdown AI part 1: doors, terminals, core window

**Type**: AFK
**Blocked by**: Issue 13

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

The arena pieces of the Lockdown AI (`levels-and-bosses.md`): force-field doors that block movement for players and enemies (flow-field obstacles, rebuilt on change) but let shots through; terminals; the core with a damage window opened by terminals. Phase 1 (corner terminals light in turn) works end to end.

### How to verify

- **Manual**: hit a lit terminal; the core opens for ~5 s.
- **Automated**: doors block movement but not shots; the flow field rebuilds within budget; the core only takes damage in its window.

### Acceptance criteria

- [ ] Given a closed door, then players and enemies can't cross it and shots can.
- [ ] Given a lit terminal hit, then the core takes damage for the window and not after.

### User stories addressed

- User story 28: mini-boss and biome boss

---

## Issue 15: Lockdown AI part 2: phases, sync windows, attacks

**Type**: AFK
**Blocked by**: Issue 14

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

Phases 2 and 3 (one door line, then the cross with door segments dropping), sync windows that need min(A, zones) terminals and widen as A drops and after each failed sync, solo rules, revive-across-doors, and the attacks (turret deploy, sweep laser, door seal, live floor, purge ring) with their telegraphs. The biome-boss slot plays it; bots can finish it.

### How to verify

- **Manual**: fight it solo through all three phases.
- **Automated**: sync needs min(A, needed) terminals; the window widens on failure; every wind-up ≥ 24 frames; bot runs at 1P and 4P finish without stalls.

### Acceptance criteria

- [ ] Given A active players, then a sync needs min(A, zones) terminals in different zones.
- [ ] Given a failed sync, then the next window is 1 s wider.

### User stories addressed

- User story 28: mini-boss and biome boss

---

## Issue 16: Results screen

**Type**: AFK
**Blocked by**: Issue 2

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

After a win or a loss: time, waves cleared, the build (weapons, mutations, strains, items), and research data earned (a placeholder until M4), per the Issue 1 spec and `ui-ux.md`. "Same team again" returns to select.

### How to verify

- **Manual**: finish (or lose) a run and read the screen.
- **Automated**: the self-test UI check reaches the results screen; the numbers match the sim.

### Acceptance criteria

- [ ] Given a run ends (won or lost), then the results screen shows time, waves and build.
- [ ] Given "Same team again", then select opens with the same players joined.

### User stories addressed

- User story 32: results screen

---

## Issue 17: Biome 1 content pass

**Type**: AFK
**Blocked by**: Issues 1, 5–10, 15

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

Swap the placeholders for the approved Issue 1 content: the Containment biome's wave table, arenas per wave type, branch pools, the Warden Unit and Lockdown AI data, tuned toward the ~11–12 min biome budget (`levels-and-bosses.md`). Bots clear it headless; the economy sim runs over the biome.

### How to verify

- **Manual**: play Biome 1 start to finish.
- **Automated**: 50-seed bot runs at 1P and 4P with 0 crashes and no stalled waves; the median biome time sits in the budget (report).

### Acceptance criteria

- [ ] Given Biome 1, then every slot uses its approved content and validates.
- [ ] Given 50 bot runs, then none crash or stall.

### User stories addressed

- User story 25: clear wave objectives
- User story 26: soft and hard limits
- User story 27: choice points
- User story 28: mini-boss and biome boss

---

## Issue 18: M3 playtest (includes the deferred M2 checklist)

**Type**: HITL
**Blocked by**: Issues 1–17

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

An exported build of a full Biome 1 solo run. The user plays it, plus the deferred M2 playtest checklist (`docs/qa/test-plans/m2-build-craft.md`, last section); then `/playtest-debrief` and `/balance-pass`.

### How to verify

- **Manual**: the user plays Biome 1 and the M2 checklist and records notes.
- **Automated**: exported self-test, 50-seed bot runs with 0 crashes, iGPU bench.

### Acceptance criteria

- [ ] Given the build, then the user can play Biome 1 through every wave type, choice point and boss.
- [ ] Given the notes, then `/playtest-debrief` sorts them into owned findings.

### User stories addressed

- User story 50: a playtest build at the end of every milestone

---
