# M1 Combat feel: issues

Parent PRD: `docs/plan/first-playable-prd.md` · Milestone outline: `docs/plan/milestones.md` · Created: 2026-11-03

Order = dependency order. M1 is solo, but every system keeps working for 1–4 slots (bots fill the rest). Issues 1, 2, 5 and 24 can start right away.

**Slice content (decided 2026-11-03):**
- Weapons: Q-069.
- Characters: Q-070.
- Elite traits: Q-071.
- Enemies: as in the milestone outline (Crawler, Lunger, Bloater, Brute, Guard, Sniper drone, Shield projector, Sentry).

**Cross-cutting rules for every issue:**
- Content is data; new kinds of things are registries; new logic is a plug-in with a contract test (`docs/tech/extending.md`).
- Each issue keeps the add-on fixture, the registry lint, the golden hash (updated on purpose, with `evolve-runner golden --update`), the bot runner and the engine self-test green.
- Frame numbers are `(tune)` proposals from the design docs; they live in data.

M0 left two gaps that M1 has to fill: the world has no player HP, no enemy movement or attacks, and only one weapon per player (Issues 2, 3, 5). Collision is still brute force (`docs/tech/performance-baselines.md`), and Issue 2 replaces it.

| # | Title | Type | Blocked by | Status |
|---|---|---|---|---|
| 1 | Slice content specs + M1 QA plan | HITL | — | In progress (own session) |
| 2 | Arenas as data, pathfinding, collision grid | AFK | — | **Done** 2026-11-03 (`arenas/` kind, Cellblock A; flow field + dynamic cells; grid = brute force; crowd sim 0.80 → 0.28 ms/tick; walls block shots and auto targeting) |
| 3 | Player HP, contact damage, out and restart (solo) | AFK | 2 | **Done** 2026-11-04 (HP/regen/clamp, contact cooldown, armor/dodge/god, out fails the wave, corner panels, restart; bot runs report deaths) |
| 4 | Dash with i-frames; hit vs zone damage | AFK | 3 | **Done** 2026-11-04 (dash 3 u / 10 ticks, 8 i-frames, cooldown stat; hit vs zone; zones (hostile + friendly) with entry + interval ticks; `zone acid` console; zone decals) |
| 5 | Four weapon slots per player | AFK | — | **Done** 2026-11-03 (loadouts in setup, console `give`/`drop weapon`; per-weapon cooldowns; events name the weapon; orbit vs held display) |
| 6 | Aiming states | AFK | 5 | **Done** 2026-11-04 (aiming/grace/focus/fallback in the sim, `registries/combat.json`; `"if": {"aimed": true}` for unique effects; hybrids; bots aim; aim indicator) |
| 7 | Enemy behaviour plug-ins + telegraphs; Lunger | AFK | 2, 3 | **Done** 2026-11-04 (`IEnemyBehaviour` + contract; chase, lunge; telegraphs (line/circle/arc/fan) gate all attack damage, 24-tick floor in data + runtime; freeze cancels attacks; enemy bullets; telegraph shader) |
| 8 | Enemies: Bloater, Brute | AFK | 7 | **Done** 2026-11-04 (fuse-burst incl. death bursts that outlive the body; sweep arc + knockback + recovery) |
| 9 | Enemies: Guard, Sniper drone (enemy bullets) | AFK | 7 | **Done** 2026-11-04 (keep-range + burst-fire; hover-edge + sniper: tracking laser, lock, shot to the first wall; bullets stop at walls) |
| 10 | Enemies: Sentry, Shield projector (enemy shields) | AFK | 7 | **Done** 2026-11-04 (spread-fire fan ≤60°/s, solid; shield bubbles absorb after the clamp (breakdown step 8), leash, lockout, vanish with the projector; shield as enemy fields, not `status/shield` yet) |
| 11 | Statuses: Cryo, Shock, Toxic | AFK | 2 | **Done** 2026-11-04 (chill/freeze, jolt chain, corrode shred; statuses on hit per interactions.md §4.3 (Proposed); `IStatusLogic` plug-ins; resist by tag) |
| 12 | Reactions part 1: registry, cooldowns, Shatter, Combust, Thermal shock | AFK | 11 | **Done** 2026-11-04 (`registries/reactions.json`; priority pick (§4.8), consume both, per-target and per-victim cooldowns, credit to the trigger, `on-reaction`; reactions built from generic data parts) |
| 13 | Reactions part 2: Conduct, Overload, Frostbite | AFK | 10, 12 | **Done** 2026-11-04 (jumps preferring jolted, stun + shield strip with resist, friendly patch (slow + corrode, 2 per player); add-on test reaction; also §4.4 freeze lockout, §4.6 DoT snapshots, §4.7 cap replacement) |
| 14 | Weapons: Railgun, Flare Pistol | AFK | 1, 6 | **Done** 2026-11-04 (`IWeaponDelivery` plug-ins by ID; beam charged pierce vs uncharged fallback; Flare marks only when hand-aimed, `status/mark` vulnerability pool cap 0.6) |
| 15 | Weapons: Cryo Grenade, Cattle Prod, Bone Saw | AFK | 6, 11 | **Done** 2026-11-04 (lob over walls to the aim point; strike reach; orbit saws hit once per saw per revolution) |
| 16 | Weapons: Spore Pod, Acid Sprayer, Incinerator | AFK | 4, 6, 11 | **Done** 2026-11-04 (friendly clouds capped per copy; cones; hand-aimed spray pools) |
| 17 | Weapons: Attack Drone, Tesla Coil, Cryo Mine Layer | AFK | 5, 11 | **Done** 2026-11-04 (drone follows owner, kills credit owner; aura arcs ≤3; mines arm, trigger once, cap 4; client draws lobs, mines, drones, saws and attack streaks) |
| 18 | Characters as data + Baseline, Bulwark + character select | AFK | 1, 3 | **Done** 2026-11-04 (`characters/` kind; modifiers, slots, `cannotUse` restriction (setup, `give`, validation); Threat-weighted targeting re-picked every 60 ticks; §5.10 damage order: armor × Threat DR (targeted only) clamp 0.65, min 1; select screen per joined player; `--character`. Co-op flow-field chase still heads to the nearest player: TBD M5) |
| 19 | Overclocked: heat-gauge mechanic plug-in | AFK | 18 | **Done** 2026-11-04 (`ICharacterMechanic` plug-ins by ID + contract; `mechanic/heat-gauge`: heat per cycle, +50% attack speed at 90%, decay after 60 f, dash shed; vent latched at 100% (G05), ≥ 30 f warning, 42 f vent (validated ≤ 45), never in a dash, 300 f lockout at 90% (per the spec, replacing ~0.8 s / 6 s); idle saw/aura add no heat (G06); HUD gauge. Heat reset at wave end: TBD with the wave break (M2)) |
| 20 | Cryo Failure: element fill | AFK | 11, 18 | **Done** 2026-11-04 (`elementFill` on the character: per-player effective weapon tags (element-less weapons get `element:cryo`; native elements stay), read by modifier filters, element statuses, deployables and core colors; new registry stats `stat/element-stacks` (filtered +1 on Cryo) and `stat/freeze-duration` (pool, clamp +100%); −12% damage) |
| 21 | Elite traits: armored, hasted, explosive | AFK | 1, 8 | **Done** 2026-11-04 (`elite-traits/` kind; base package in combat.json (HP ×2.25, ×1.2 size, `enemy:elite` for resists); armored +8 cap 15, hasted +40% walking only (dashes/wind-ups unchanged, pool 0.5×–5.4 u/s), explosive 30 f ring then an untargeted players-only burst, off-screen fizzle (G13 inset), 30 f burst grace; rolls on EliteTraits with exclusions; `spawn … elite <trait>`; elite ring + trait overlay via the bitfield. Husk entity and plate-strength overlay: later) |
| 22 | Survive wave: spawn budget + alive cap | AFK | 8, 9, 10, 21 | **Done** 2026-11-04 (`spawns.budget` in wave data: total threat × 1–4P multiplier along a cumulative curve, alive cap 120/160/200/240 (pause, hold one purchase, drop the rest), enemy HP ×1.0–1.3, elite chance 4% × co-op at ×3 cost, pool weights, ≥ 8 u spawns with a 30 f floor marker; wave end despawns everything and clears the queue; `wave/cellblock-survive` (45 s, all 8 enemies) is the default for play and bots; bot table reports threat at 10/20/30 s/end and capped time; top-centre timer; `--wave`. 50-seed bots: 1P 12/50, 4P 15/50 cleared with the default loadout (balance to tune); per-type `maxAlive` caps and attack tokens: later) |
| 23 | Hit feedback + placeholder sounds | AFK | 3, 7 | **Done** 2026-11-04 (engine-free `Evolve.Core.Feedback` rules + `presentation/feedback.json`: hit-stop ≤ 3 f on heavy aimed hits and reactions, once per entity per 20 f, ≤ 8 at once (crowd-scene test); damage numbers merged above 10/s per player into a running total; hurt flash; trauma shake with player-caused cap 0.3 and `--shake 0..1`; 7 cues by event with priority stealing (telegraphs highest), greybox synthesized tones when a file is missing, `--mute`; sim hash identical with feedback on/off) |
| 24 | AI art pipeline proof | HITL | 1 | **Done** 2026-11-04 (style approved "for now" by the user after three passes: faceted → minimalist toon → feedback fixes. Local assetgen under gpushare: concept preview (`concept-2d`, 4 per asset) → pick → BiRefNet → Pixal3D → Blender relax + decimate, smooth; Bulwark 4,842 tris, Brute 1,500 (grips its club), Railgun 600 (x1.6 in game). art-director revised `style-guide.md` (minimalist cartoon) and the concept prompt. Client: toon shading and 0.05 u inverted-hull outlines on models, greybox players and the crowd; presentation data with scale, yOffset, yawDegrees, toon, outline; model enemies keep hit flash, freeze and a hostile rim; greybox fallback + self-test that every shipped model loads; ledger rows proposed in `licenses.md` review notes (lint passes); iGPU bench 162 → 152 fps with everything. Follow-ups, not blocking: Blender cleanup (palette swatches vs generated textures is Q-073, sockets, rig); art-director to adopt the ledger rows and the outline width) |
| 25 | M1 playtest | HITL | 1–24 | **Played** 2026-11-04 (solo, by the user; rebuilt export self-test PASS, 381 sim tests, bots 1P 16/50 and 4P 20/50, 0 crashes, iGPU bench 154 fps avg / 140 1% low. Debrief: `docs/playtests/2026-11-04-m1-debrief.md`; balance: `docs/balance/2026-11-04-m1-playtest.md`; bug: `docs/qa/bugs/BUG-0001`. C1, C2, C6 and BUG-0002 built (742ac53, bug closed); C3–C5, C7–C10 approved and handed to the main session, with your calls: more minimal, lower-poly models (redo the existing three in the next batch) and at least one weapon in the early shop) |

---

## Issue 1: Slice content specs + M1 QA plan

**Type**: HITL
**Blocked by**: None (can start immediately)

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

- **Specs:** a `/new-content` spec for every slice item, registered in `docs/design/interactions.md` with its tags and interactions:
  - the 11 weapons not yet specced from Q-069, plus the Flare Pistol's full spec;
  - the 8 enemies;
  - the 4 characters (Q-070);
  - the 3 elite traits (Q-071).
- **6th recipe:** add the Flare Pistol + Cryo Mine Layer recipe to `progression.md`, as a draft for M2.
- **QA plan:** run `/qa-plan` for M1 (combat world, aiming, dash, telegraphs, elements and reactions), with the 1–4 player and input matrix.
- **Approval:** the user approves the specs (`Status: Approved`).

### How to verify

- **Manual**: every slice item has a spec at `docs/design/content/<type>s/<name>.md` with `Status: Approved`; `interactions.md` lists each one's tags; `docs/qa/` has the M1 test plan.
- **Automated**: none (documents).

### Acceptance criteria

- [ ] Given the slice list (Q-069–Q-071 + 8 enemies), then each item has an approved spec with its numbers as ranges, owner and co-op notes.
- [ ] Given each spec, then its tags and worst combo are registered in `interactions.md`.
- [ ] Given a spec that needs a design call, then it is a `docs/open-questions.md` entry, not decided inside the spec.

### User stories addressed

- User story 64: content by data files only (the specs feed the data files)

---

## Issue 2: Arenas as data, pathfinding, collision grid

**Type**: AFK
**Blocked by**: None (can start immediately)

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

PRD module 4 (combat world), foundation part:
- **Arenas as data:** an `arenas/` content kind with size, rectangular obstacles and player spawn points. `WorldSetup` names an arena instead of a hard-coded 46 × 33.
- **Collisions:**
  - Obstacles block players, enemies and projectiles.
  - A fixed spatial grid handles projectile-vs-enemy and enemy-vs-enemy collisions; this replaces M0's brute force.
- **Pathfinding:** a flow field toward players routes enemies around obstacles; dynamic obstacles (deployables, later) can mark cells.
- **Movement:** enemies move at `moveSpeed`, and Crawlers chase through the flow field.
- **Client:** draws obstacles as greybox walls (≤ 1.2 u tall, per the style guide).

### How to verify

- **Manual**: `--demo` in a test arena with walls: crawlers flow around walls to the player; `--crowd` still holds 300 enemies and 2,000 projectiles.
- **Automated**:
  - a test arena loads and validates (bad rectangles and out-of-bounds spawn points are errors);
  - an enemy reaches a player around a wall in bounded time and never overlaps an obstacle;
  - grid collisions find exactly the same hits as brute force on a seeded scene;
  - the bench's sim ms/tick in the crowd scene drops well below M0's 0.8 ms.

### Acceptance criteria

- [ ] Given an arena file, then the world uses its size, obstacles and spawns, and the camera wall still holds.
- [ ] Given a wall between a crawler and the player, then the crawler goes around it.
- [ ] Given 300 enemies and 2,000 projectiles, then sim time per tick is under 0.3 ms on the dev PC (proposal) and hits match brute force.
- [ ] Given an invalid arena (overlapping the boundary, spawn inside a wall), then validation lists every error.

### User stories addressed

- User story 64: content by data files (arenas)
- User story 60: performance (sim budget)

---

## Issue 3: Player HP, contact damage, out and restart (solo)

**Type**: AFK
**Blocked by**: Issue 2

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

- **Player HP:** from the Max HP stat, with regen.
- **Taking damage:** enemies' `contactDamage` hurts players on touch as a **hit**, with a short per-enemy repeat delay.
  - Armor, dodge and god mode apply.
  - The Threat stat's solo damage reduction waits for Issue 18.
- **Out:** at 0 HP the player is out (Q-011). Solo: the run ends with a "run over" screen, and A / Enter restarts with a new seed. Second wind is M3.
- **Display:** a minimal HP readout per the ui-ux HUD spec (a greybox widget near the player's corner panel).
- **Bot report:** the bot runner reports deaths.

### How to verify

- **Manual**: `--demo` with god mode off; let crawlers touch the player; HP falls; at 0 the run-over screen shows; restart works.
- **Automated**:
  - contact damage respects armor and dodge (seeded);
  - god mode takes no damage;
  - 0 HP sets the player out and fails the wave;
  - the bot runner records the outcome "failed" with time of death;
  - replays reproduce a death.

### Acceptance criteria

- [ ] Given an enemy touching the player, then the player takes its contact damage at most once per repeat delay.
- [ ] Given god mode, then the player takes no damage.
- [ ] Given 0 HP in solo, then the run ends and can be restarted without restarting the game.

### User stories addressed

- User story 10: the camera never loses me (the out state stays framed)

---

## Issue 4: Dash with i-frames; hit vs zone damage

**Type**: AFK
**Blocked by**: Issue 3

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

**Dash** (combat-and-controls.md "Dash"):
- On LT / Space: a short dash with about 8 i-frames from frame 1.
- Cooldown from the dash-cooldown stat.
- Weapons keep firing during a dash.
- The dash stops at the camera wall and at obstacles, and i-frames still run.

**Hit vs zone:** every damage source is tagged in data as `hit` or `zone`.
- I-frames ignore hits.
- Zones damage on entry and then every 30 frames inside, so dashing across a thin zone costs one entry tick.
- Includes a debug hostile zone (an acid strip) for testing.

**Client:** dash trail and cooldown readout (greybox).

### How to verify

- **Manual**: dash through a crawler pack without damage; dash across the acid strip and take exactly one tick.
- **Automated**:
  - a hit during i-frames deals 0;
  - a hit after the i-frames ends deals damage;
  - a dash across a 1 u zone gives exactly one entry tick;
  - standing in a zone ticks every 30 frames;
  - the dash stops at the wall;
  - cooldown follows the stat.

### Acceptance criteria

- [ ] Given a dash, then hits in the i-frame window deal no damage and zones still tick on entry.
- [ ] Given the max-zoom wall or an obstacle, then the dash stops there.
- [ ] Given a damage source without a `hit`/`zone` kind, then validation reports it.

### User stories addressed

- User story 1: move and dash to dodge

---

## Issue 5: Four weapon slots per player

**Type**: AFK
**Blocked by**: None (can start immediately)

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

**Loadout:** players hold up to 4 weapons, the number of slots coming from the character later. Each weapon has its own cooldown, range and stats.
- `WorldSetup`, the debug console (`give weapon` adds to a free slot; `drop weapon <slot>`) and the bot runner all take loadouts.

**Client:** weapons shown per Q-067.
- Auto weapons orbit the character.
- Aimed weapons are held and point at the aim (greybox shapes).

**Damage:** the damage breakdown and kill credit name the weapon that hit.

### How to verify

- **Manual**: `--demo` with 4 different weapons: each fires on its own cadence; the overlay lists all 4.
- **Automated**:
  - 4 weapons with different attack speeds fire the expected shot counts over 10 s;
  - a 5th `give weapon` fails with a message and changes nothing;
  - hits carry the right weapon index;
  - replays reproduce mixed loadouts.

### Acceptance criteria

- [ ] Given 4 weapons, then each fires independently at its own rate.
- [ ] Given a full loadout, then adding a weapon fails cleanly.
- [ ] Given a hit, then the breakdown and proc log show which weapon caused it.

### User stories addressed

- User story 2: auto weapons fire on their own at the nearest valid target

---

## Issue 6: Aiming states

**Type**: AFK
**Blocked by**: Issue 5

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

The aim states from combat-and-controls.md ("Aiming") for `mode:aimed` weapons:
- **Aiming:** the right stick past the deadzone fires at full rate toward the aim direction.
- **Grace:** about 12 frames after the stick goes idle.
- **RT focus:** keeps firing in the last aimed direction.
- **Fallback:** after the grace, auto-fire at −55% rate using auto targeting, with unique effects off.
- **Keyboard and mouse:** aims only while LMB is held (Q-056).
- **Hybrid:** fires its auto part always and adds its aimed bonus while aiming.
- **Data:** the fallback rate, grace and deadzone are data.
- **Client:** an aim indicator that is bright while aiming and dim on fallback.
- **Bots:** they aim at the nearest enemy, so bot runs exercise aimed weapons.

### How to verify

- **Manual**: the stick aims the Flare Pistol; letting go shows the dim indicator and slower fire; RT keeps the lane; mouse aims only while held.
- **Automated**:
  - shot counts over 10 s: aiming = 100%, fallback = 45% (±1 shot);
  - focus keeps the last direction;
  - grace frames are honored;
  - fallback shots carry a "no unique effects" flag;
  - the mouse rule from the M0 input tests still holds end to end.

### Acceptance criteria

- [ ] Given an aimed weapon and an idle stick past the grace, then it fires at the fallback rate at the nearest enemy with no unique effects.
- [ ] Given RT held with an idle stick, then it fires at full rate in the last aimed direction.
- [ ] Given keyboard and mouse without LMB held, then aimed weapons are on fallback.

### User stories addressed

- User story 3: aimed weapons fire where I point
- User story 4: idle aimed weapons keep firing at a reduced rate
- User story 5: aiming beats idling even when my aim is mediocre (the bench numbers feed `/balance-pass`)
- User story 6: keyboard and mouse follows the same rules

---

## Issue 7: Enemy behaviour plug-ins + telegraphs; Lunger

**Type**: AFK
**Blocked by**: Issue 2, Issue 3

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

- **Behaviour plug-ins:** `IEnemyBehaviour` (ADR-0003 §5), registered by ID, with a contract test. Enemies combine behaviours from their `behaviours` data: `behaviour/chase` (moved from Issue 2's built-in) and `behaviour/lunge`.
- **Attack timeline in the sim:** wind-up, active, recovery.
- **Telegraphs:**
  - A shape (line, circle, cone/arc, ring) and a progress value are exposed to the client.
  - Wind-up frames come from data, with an absolute floor of 24 frames enforced in validation and at runtime (enemies.md "Telegraph rules").
  - Client telegraph decals per style guide §4 and §7: a hostile hard edge at full strength on frame 0, a fill showing time to impact, a white flash on the last 6 frames, drawn on top.
- **Lunger:** chases, then telegraphs a 5 u line for 36 frames, then dashes.

### How to verify

- **Manual**: spawn Lungers with the console; every lunge shows its line telegraph first; sidestep or dash to dodge.
- **Automated**:
  - behaviour contract tests pass;
  - a 20-frame wind-up in data fails validation;
  - an attack always shows its telegraph ≥ 24 frames before damage (property test over seeds);
  - the Lunger's line matches its actual dash path;
  - replays reproduce lunges.

### Acceptance criteria

- [ ] Given any enemy attack, then its telegraph is visible at least 24 frames before it can deal damage.
- [ ] Given a new behaviour plug-in that breaks its contract, then its contract test fails.
- [ ] Given a Lunger, then it chases, telegraphs a line, and dashes along that line.

### User stories addressed

- User story 7: every enemy attack shows a telegraph of at least 24 frames
- User story 66: new mechanics as plug-ins

---

## Issue 8: Enemies: Bloater, Brute

**Type**: AFK
**Blocked by**: Issue 7

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

Two enemies built from behaviour plug-ins and data, using the telegraph numbers in enemies.md:
- **Bloater:**
  - Slow chase.
  - On death or contact it swells for a 30-frame fuse, then bursts in a 2.5 u circle that hurts players.
  - Enemy attacks don't hurt other enemies.
- **Brute:**
  - Slow and heavy.
  - A 42-frame wind-up 120° arc sweep with 3 u reach, then a 40-frame recovery (the punish window).

### How to verify

- **Manual**: spawn each with the console; read every telegraph; kill a Bloater at range safely; punish a Brute in its recovery.
- **Automated**:
  - the Bloater burst hits players inside 2.5 u, misses outside, and never hurts enemies;
  - the Brute sweep hits inside the arc only;
  - telegraph timings match data;
  - bots survive a mixed wave of both (outcome logged).

### Acceptance criteria

- [ ] Given a Bloater killed at range, then its burst shows a 30-frame circle telegraph and can't hurt a player outside it.
- [ ] Given a Brute sweep, then only players inside the shown arc take damage, and the Brute is idle for its recovery.

### User stories addressed

- User story 7: telegraphs before every attack

---

## Issue 9: Enemies: Guard, Sniper drone (enemy bullets)

**Type**: AFK
**Blocked by**: Issue 7

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

- **Enemy projectiles:** they live in the sim, collide with obstacles and players, and are drawn on the client as hostile bullets (style guide §6: camera-facing orb or pill, white-hot center, hostile red, dark rim, on top).
- **Guard:**
  - Keeps mid range.
  - 30-frame muzzle-glow wind-up, then a 3-round burst along a short aim line.
- **Sniper drone:**
  - Hovers near the edge of the frame.
  - 60-frame laser sight plus a 12-frame flash, then a heavy shot.
  - Its line of sight is blocked by obstacles.

### How to verify

- **Manual**: spawn both; dodge the Guard's burst by strafing; break the sniper's line with a wall or dash on the flash.
- **Automated**:
  - enemy bullets hit players and stop at walls;
  - the sniper only fires after the full 72-frame sight;
  - a wall between them cancels or retargets the shot;
  - bullet counts render 1:1 (engine self-test);
  - "medium bullet density" stays under the bench budget with 20 Guards.

### Acceptance criteria

- [ ] Given a Guard, then it telegraphs, then fires a 3-round burst that obstacles block.
- [ ] Given a Sniper drone, then its shot is preceded by a 72-frame sight line, and a blocked line means no hit.

### User stories addressed

- User story 7: telegraphs before every attack

---

## Issue 10: Enemies: Sentry, Shield projector (enemy shields)

**Type**: AFK
**Blocked by**: Issue 7

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

- **Sentry:**
  - Static (spawned or placed).
  - 30-frame spin-up, then a rotating spread fan that turns at most 60°/s.
- **Shield projector:**
  - Follows a pack and puts a bubble on nearby enemies.
  - The bubble absorbs damage up to its shield value.
  - Overload strips shields later (Issue 13).
- **Shield system:** enemy shield HP, a damage-absorb step in the damage formula, and a client bubble visual.

### How to verify

- **Manual**: spawn a Shield projector with crawlers; shots hit bubbles first; kill the projector and the bubbles fade. Flank a Sentry.
- **Automated**:
  - shield absorbs before HP (damage breakdown shows it);
  - bubbles drop when the projector dies;
  - the Sentry's fan never turns faster than 60°/s;
  - contract tests for the new behaviours.

### Acceptance criteria

- [ ] Given a shielded enemy, then damage reduces its shield first, and the overlay breakdown shows the absorb.
- [ ] Given a Sentry, then its spread telegraphs for 30 frames and rotates no faster than 60°/s.

### User stories addressed

- User story 7: telegraphs before every attack

---

## Issue 11: Statuses: Cryo, Shock, Toxic

**Type**: AFK
**Blocked by**: Issue 2

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

The three missing element statuses, per interactions.md §4 and weapons.md (elements):
- **Chill:** stacks slow; a stack threshold triggers **freeze** (stopped, with the animation frozen through per-instance animation time). The freeze rule is an `IStatusLogic` plug-in.
- **Jolt:** Shock's status.
- **Corrode:** armor shred into one pool per enemy with an armor floor of 0.
- **Applied from data:** an elemental hit applies its element's status (from the element registry). The systems-designer confirms the rule in Issue 1.
- **Boss resist flags:** data for freeze and stun.
- **Client:** greybox status looks from the style guide (frost on top, yellow strobe, green pulse).

### How to verify

- **Manual**: hit crawlers with a Cryo debug weapon until they freeze; corrode lowers armor in the overlay; each status reads differently in grayscale.
- **Automated**:
  - chill slows by the data amount and freezes at the threshold;
  - frozen enemies don't move or attack;
  - corrode from 2 players sums in one pool and never takes armor below 0;
  - `enemy:boss` never freezes;
  - status contract tests cover all four.

### Acceptance criteria

- [ ] Given enough chill stacks, then the enemy freezes for the data duration and its animation stops.
- [ ] Given corrode from several players, then armor shred sums in one pool and armor never goes below 0.
- [ ] Given an `enemy:boss`, then freeze is capped to max chill.

### User stories addressed

- User story 9: I can see which element an enemy carries

---

## Issue 12: Reactions part 1: registry, cooldowns, Shatter, Combust, Thermal shock

**Type**: AFK
**Blocked by**: Issue 11

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

**Reactions registry** (`registries/reactions.json`): element pair, effects (verbs), cooldown, boss flag. The rules (interactions.md §4.1–4.2):
- Applying the second element **consumes both statuses**.
- **Cooldown:** 0.5 s per target, per reaction type, shared by all players.
- **Damage:** a reaction deals a share of the triggering hit, scaled by the triggering player's stats (steps 3–4 and 6–7 of the damage formula, no crit).
- **Depth:** reactions run as follow-ups at depth +1 through the effect queue.
- **Credit:** goes to the player who triggered the reaction.

**Three reactions:**

| Reaction | Elements | Effect |
|---|---|---|
| **Shatter** | Cryo + Shock | burst damage; needs frozen |
| **Combust** | Thermal + Toxic | explosion that spreads burn at depth +2 |
| **Thermal shock** | Thermal + Cryo | armor break, subject to the floor |

New verbs as needed (`verb/burst`, `verb/explode`, `verb/spread-status`).

**Client and debug:** greybox reaction VFX per style guide §9; the proc log shows reaction chains.

### How to verify

- **Manual**: freeze then shock a crawler pack: Shatter; burn then corrode: Combust spreads; the proc log shows applier, trigger and credit.
- **Automated**:
  - the second element consumes both statuses and triggers once;
  - the same type is blocked for 0.5 s but a different type isn't;
  - Combust spreads at depth +2 and obeys the depth limit and budget;
  - credit goes to the triggering player even when an ally applied the first element;
  - golden-hash scenario includes a reaction.

### Acceptance criteria

- [ ] Given two elements on one enemy, then their reaction triggers, both statuses are consumed, and the triggering player gets credit.
- [ ] Given a reaction type on cooldown on that target, then the second element just adds its status.
- [ ] Given a cascade larger than the per-tick budget, then it finishes over the next ticks.

### User stories addressed

- User story 9: I can see when a reaction triggers
- User story 62: big cascades finish over several ticks

---

## Issue 13: Reactions part 2: Conduct, Overload, Frostbite

**Type**: AFK
**Blocked by**: Issue 10, Issue 12

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

The other three reactions:

| Reaction | Elements | Effect |
|---|---|---|
| **Conduct** | Shock + Toxic | corrosion jumps along shock chains |
| **Overload** | Thermal + Shock | an EMP burst: brief stun, strips enemy shields (Issue 10); bosses only lose shields and take burst damage |
| **Frostbite** | Cryo + Toxic | a lingering acid-ice patch that slows and corrodes enemies |

- **Frostbite's patch:** the first sim **friendly ground zone**, drawn with the friendly edge rule (soft, element tint), never hostile red.
- **Status of all reactions:** all six are now in the registry, and the add-on fixture adds a test reaction to prove a new one needs only data.

### How to verify

- **Manual**: Overload a shielded pack: bubbles pop and enemies stun briefly; Frostbite leaves a soft-edged patch next to a hostile acid strip that reads clearly differently.
- **Automated**:
  - Overload strips shields and stuns (×0.5 on elites, none on bosses);
  - Conduct jumps follow the chain and the depth limit;
  - Frostbite patch slows and corrodes enemies and never hurts players;
  - the add-on test reaction works with no code change.

### Acceptance criteria

- [ ] Given all six reactions, then each triggers from its element pair with its own cooldown.
- [ ] Given a Frostbite patch, then it affects enemies only and uses the friendly visual.
- [ ] Given a new reaction in an add-on's registry, then it works with no core code change.

### User stories addressed

- User story 9: I can see when a reaction triggers
- User story 8: friendly ground effects look different from enemy hazards
- User story 65: elements and reactions via registries

---

## Issue 14: Weapons: Railgun, Flare Pistol

**Type**: AFK
**Blocked by**: Issue 1, Issue 6

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

**Railgun** (aimed firearm):
- **Beam:** a `delivery:beam` plug-in that pierces (`effect:pierce`).
- **Charge:** a charge shot when aimed; no charge on fallback.
- Heavy aimed hits trigger hit-stop once Issue 23 lands.

**Flare Pistol** (aimed firearm, Thermal):
- **Burn:** it keeps burn.
- **Mark:** a lit target takes more damage from allies; it goes into the shared vulnerability pool, capped at +60%.
- Mark only applies when aimed.

**Client:** a beam visual and a mark indicator.

### How to verify

- **Manual**: line up crawlers and pierce them with a charged Railgun shot; mark a Brute and watch allies' damage rise in the breakdown.
- **Automated**:
  - the beam hits every enemy on the line up to pierce count;
  - no charge or mark on fallback shots;
  - mark adds vulnerability within the +60% cap;
  - eDPS aimed vs fallback numbers are logged for `/balance-pass`.

### Acceptance criteria

- [ ] Given an aimed Railgun charge, then it pierces in a line; given fallback, then it fires uncharged.
- [ ] Given a marked enemy, then all players' damage to it rises, capped by the shared pool.

### User stories addressed

- User story 3: aimed weapons have burst and unique effects

---

## Issue 15: Weapons: Cryo Grenade, Cattle Prod, Bone Saw

**Type**: AFK
**Blocked by**: Issue 6, Issue 11

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

Three weapons, each with a new delivery plug-in:
- **Cryo Grenade** (aimed firearm, Cryo):
  - A lob that arcs over cover to the aim point, with a landing marker.
  - A chill burst on landing.
- **Cattle Prod** (auto melee, Shock):
  - A short-range strike that zaps the nearest enemy and applies jolt.
- **Bone Saw** (auto melee):
  - Saws orbit the player and hit what they touch.

### How to verify

- **Manual**: lob grenades over a wall; prod crawlers; orbit saws through a pack.
- **Automated**:
  - the lob lands at the aim point (or the nearest enemy on fallback) and ignores walls in flight;
  - the prod only hits within reach;
  - the saws hit each enemy at most once per spin;
  - per-weapon damage and kill credit are correct.

### Acceptance criteria

- [ ] Given the Cryo Grenade, then it lands where aimed and chills enemies in its radius.
- [ ] Given the Bone Saw, then the saws orbit and damage what they pass through; each saw hits an enemy at most once per revolution (bone-saw.md).

### User stories addressed

- User story 2: auto weapons fire on their own
- User story 3: aimed weapons fire where I point

---

## Issue 16: Weapons: Spore Pod, Acid Sprayer, Incinerator

**Type**: AFK
**Blocked by**: Issue 4, Issue 6, Issue 11

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

Three bio weapons and the area deliveries:
- **Spore Pod** (auto bio, Toxic):
  - Drops a toxic cloud on the nearest enemy.
  - The cloud is a **friendly zone**, so it never hurts players.
- **Acid Sprayer** (aimed bio, Toxic):
  - A stream cone that pierces.
  - Leaves a friendly acid pool.
- **Incinerator** (aimed bio, Thermal):
  - A flame cone that pierces and applies burn.

Area zones tick using Issue 4's zone rules (on entry, then every 30 frames), applied to enemies.

### How to verify

- **Manual**: spray a corridor; pools and clouds read as friendly next to the hostile acid strip; flames burn a pack.
- **Automated**:
  - cone hits match the cone shape;
  - friendly zones never damage players;
  - zone ticks follow the 30-frame rule;
  - Acid + Incinerator on one target can trigger Combust (from Issue 12) once it's there.

### Acceptance criteria

- [ ] Given a cone weapon, then only enemies inside the cone are hit, through others (pierce).
- [ ] Given a friendly pool or cloud, then it hurts enemies only and uses the friendly visual.

### User stories addressed

- User story 8: friendly ground effects look different from enemy hazards

---

## Issue 17: Weapons: Attack Drone, Tesla Coil, Cryo Mine Layer

**Type**: AFK
**Blocked by**: Issue 5, Issue 11

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

Three tech weapons and their deliveries:
- **Attack Drone** (auto tech):
  - A summon that shoots the nearest enemy.
  - Summon rules (interactions.md §5.6): a cap of 6 per player; weapon summons are kept first; credit goes to the owner; a 5 s grace when the owner goes out, then dormant.
- **Tesla Coil** (auto tech, Shock):
  - An aura (`effect:aura`) that arcs to the nearest few enemies.
- **Cryo Mine Layer** (auto tech, Cryo):
  - A deployable that places mines in enemy paths.
  - Mines arm, trigger and chill.

### How to verify

- **Manual**: a drone follows and shoots; the coil arcs to up to N enemies; mines chill crawler lines.
- **Automated**:
  - the summon cap holds at 6 (extras refresh the oldest by the rules);
  - a summon's kills credit the owner;
  - drones go dormant 5 s after the owner goes out;
  - the aura hits at most N targets per tick;
  - mines trigger once.

### Acceptance criteria

- [ ] Given more summons than the cap, then the cap holds as interactions.md §5.6 describes.
- [ ] Given a summon or mine kill, then the owner gets the credit.

### User stories addressed

- User story 2: auto weapons fire on their own

---

## Issue 18: Characters as data + Baseline, Bulwark + character select

**Type**: AFK
**Blocked by**: Issue 1, Issue 3

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

**Characters content kind** (`characters/`, ADR-0003 example): stat modifiers, family restrictions, weapon slots, starting weapons, role, an optional mechanic plug-in ID, and an unlock flag (all available in M1).

**Two characters:**
- **Baseline:** no modifiers.
- **Bulwark:** +armor, +Threat, −move speed. Threat's solo damage reduction applies against enemies targeting the player.

**Solo character select:** before the run, navigable with pad and keyboard. It shows each character's role and rule from data.

**Restriction rule:** applied when giving weapons; a restricted family can't be held, and the console says so.

### How to verify

- **Manual**: pick Bulwark; the overlay shows its armor and speed; enemies' damage is reduced.
- **Automated**:
  - a character file validates (bad stat or tag references are errors);
  - its modifiers apply to the player;
  - a restricted family is refused;
  - Threat reduction applies in solo;
  - a bot run with each character completes.

### Acceptance criteria

- [ ] Given a new character file, then it appears in character select with no code change.
- [ ] Given Bulwark, then its modifiers and the Threat rule apply.

### User stories addressed

- User story 64: content by data files only

---

## Issue 19: Overclocked: heat-gauge mechanic plug-in

**Type**: AFK
**Blocked by**: Issue 18

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

**Plug-in:** `ICharacterMechanic`, registered by ID with a contract test, plus the Overclocked character.

**Heat:**
- Firing builds heat, which gives more fire rate.
- From 80% the gauge flashes and an audio tick plays.
- At 100% the character **vents**: weapons stop and −50% move speed for 36–45 frames (capped at 45; overclocked.md replaces the earlier ~0.8 s). The dash still works at full distance.

**Self-disable rules:**
- At least a 30-frame warning first.
- At most 45 frames long.
- It can't start during a dash.
- After a vent, heat can't pass 90% for 300 frames (the global self-disable lockout; replaces the earlier 6 s).

**Client:** a heat gauge in the HUD.

### How to verify

- **Manual**: play Overclocked; heat rises with fire; the 80% warning shows; the vent stops weapons briefly.
- **Automated**:
  - fire rate scales with heat as in data;
  - a vent never starts during a dash;
  - the warning always comes ≥ 30 frames before a vent;
  - the post-vent cap holds;
  - contract test passes.

### Acceptance criteria

- [ ] Given sustained fire, then heat rises, warns from 80%, and vents at 100% with the documented limits.
- [ ] Given a dash at 100% heat, then the vent waits until the dash ends.

### User stories addressed

- User story 66: new mechanics as plug-ins

---

## Issue 20: Cryo Failure: element fill

**Type**: AFK
**Blocked by**: Issue 11, Issue 18

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

**Cryo Failure** (characters.md):
- **Element fill:** element-less weapons get Cryo. This is a character fill, first in fill order.
- **Cryo bonus:** +1 chill stack per Cryo application and +30% freeze duration.
- **Cost:** −damage.
- **Native elements stay:** weapons with a native element keep it. Reactions still obey the per-type cooldown.

**Fill rule:** this is the first piece of the fill rule that serums reuse in M2 (progression.md §3.3). The fill is data on the character.

### How to verify

- **Manual**: Cryo Failure's SMG chills and freezes crawlers; a Shock weapon stays Shock.
- **Automated**:
  - element-less weapons apply chill (+1 stack);
  - native-element weapons don't;
  - freeze lasts 30% longer;
  - the projectile core color shows Cryo for filled weapons.

### Acceptance criteria

- [ ] Given Cryo Failure with an element-less weapon, then that weapon acts and looks as Cryo.
- [ ] Given a weapon with a native element, then it keeps its element.

### User stories addressed

- User story 9: I can see which element a weapon and enemy carries

---

## Issue 21: Elite traits: armored, hasted, explosive

**Type**: AFK
**Blocked by**: Issue 1, Issue 8

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

**Elite traits content kind** (`elite-traits/`). Each trait is stat modifiers plus optional effects, with resist rules for `enemy:elite` (enemies.md):
- **Armored:** more armor.
- **Hasted:** moves faster, but its wind-ups never shorten.
- **Explosive:** on death, a 30-frame fuse with a ring decal, then a burst.

**Rules:**
- One trait per elite.
- Spawns choose traits with the EliteTraits random stream.

**Client:** an elite ring and a trait overlay through the per-instance bitfield (style guide §15).

**Console:** `spawn <enemy> <count> elite <trait>`.

### How to verify

- **Manual**: spawn each elite; armor shows in the breakdown; hasted enemies move faster but telegraph the same; explosive elites telegraph their death burst.
- **Automated**:
  - a hasted elite's wind-ups match the base enemy's frames;
  - an explosive elite always shows its ring 30 frames before bursting;
  - a new trait file works with no code change;
  - traits use only the EliteTraits stream.

### Acceptance criteria

- [ ] Given a hasted elite, then its movement is faster and every telegraph keeps its base length.
- [ ] Given an explosive elite's death, then a ring decal shows for 30 frames before the burst.

### User stories addressed

- User story 64: content by data files only
- User story 7: telegraphs keep their floor

---

## Issue 22: Survive wave: spawn budget + alive cap

**Type**: AFK
**Blocked by**: Issue 8, Issue 9, Issue 10, Issue 21

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

PRD module 5 (encounters), Survive only. The placeholder wave becomes a real one:
- **Spawn budget:** a budget curve over a 40–55 s timer, spent on the enemy pool by `threatCost` (difficulty.md "Spawn budget"), with the player-count multiplier.
- **Alive cap:** by player count; the proposal is 120 / 160 / 200 / 240 for 1–4 players.
- **Elites:** an elite chance.
- **Spawning:** at arena spawn zones away from players.
- **HUD:** the objective timer at the top of the screen.
- **Data:** the budget numbers live in data.
- **Bots:** bot runs report spawned threat over time.

### How to verify

- **Manual**: play a full Survive wave with the 8 enemies; pressure ramps over the timer.
- **Automated**:
  - spent budget matches the curve within one enemy's cost;
  - the alive cap holds;
  - 1–4P multipliers follow difficulty.md;
  - `run --seeds 50 --players 1` and `--players 4` complete with summaries;
  - the golden hash is updated on purpose.

### Acceptance criteria

- [ ] Given a Survive wave, then enemies spawn by the budget curve from the pool, never above the alive cap.
- [ ] Given 1–4 players, then the budget scales by the run's player count.

### User stories addressed

- User story 25: each wave shows a clear objective (Survive)

---

## Issue 23: Hit feedback + placeholder sounds

**Type**: AFK
**Blocked by**: Issue 3, Issue 7

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

**Hit feedback** (presentation only; combat-and-controls.md):
- **Hit-stop:** freezes only the hit entity's visuals, for 0–3 frames, on heavy aimed hits and reactions. Limits: once per entity per 20 frames, and at most 8 frozen at once.
- **Damage numbers:** merged above 10 per second per player.
- **Player hurt flash:** when the player takes damage.
- **Screen shake:** small, with a reduce option.

**Placeholder sounds** for hits, kills, telegraph start, the dash, player hurt, reactions and the overheat warning, with mix priority so telegraphs are always audible (audio direction).

### How to verify

- **Manual**: play a wave: heavy hits pause the target only; numbers stay readable in crowds; every telegraph has an audible cue.
- **Automated**:
  - the sim hash is identical with feedback on or off (presentation only);
  - the hit-stop limit (8 at once) holds in the crowd scene;
  - each sound event maps to a cue by ID, with a greybox fallback for missing files.

### Acceptance criteria

- [ ] Given a heavy hit, then only the hit entity's visuals pause, and the sim is unaffected.
- [ ] Given a telegraph, then its sound plays even in a crowded mix.

### User stories addressed

- User story 11: hit feedback (flash, small hit-stop on heavy hits)
- User story 12: placeholder sounds for important events

---

## Issue 24: AI art pipeline proof

**Type**: HITL
**Blocked by**: Issue 1

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

Prove `docs/art/pipeline.md` on 3 assets: the Bulwark character, the Brute enemy and the Railgun weapon.
- **Tool and license:** a tool licensed for worldwide commercial use (Q-068). The user confirms its terms before generating.
- **Pipeline steps:** generate, clean up in Blender (poly budget, palette atlas, rig or sockets), export, import into Godot.
- **Presentation data:** files by content ID (`presentation/`, ADR-0003 §8), with greybox fallback when an asset is missing.
- **Ledger:** every asset logged in `docs/art/licenses.md`.
- **Sign-off:** the user approves the style.

### How to verify

- **Manual**: the three assets appear in game in place of greybox; the squint test (style guide §3) passes; the user signs off.
- **Automated**:
  - removing an asset file falls back to greybox with a logged warning, not an error;
  - the bench shows no drop beyond the art budget;
  - each asset has a license-ledger row (lint).

### Acceptance criteria

- [x] Given the three assets, then they render in game through presentation data, and the bench and squint test pass.
- [x] Given a missing asset, then the content still shows as greybox.
- [x] Given each asset, then its tool, license and prompt are in `docs/art/licenses.md`.

### User stories addressed

- User story 52: the AI art pipeline is proven early

---

## Issue 25: M1 playtest

**Type**: HITL
**Blocked by**: Issues 1–24

### Parent PRD

`docs/plan/first-playable-prd.md`

### What to build

- **Build:** an exported Windows build of M1, with a run of Survive waves for each character and the 12 weapons available through a start loadout picker or the console.
- **Play and debrief:** the user plays solo, then `/playtest-debrief` sorts the notes.
- **Balance pass:** `/balance-pass` reviews the aim-vs-idle numbers from Issues 6 and 14, the weapon eDPS and the enemy TTK.
- **Bench:** a bench run on the integrated GPU, recorded in `docs/tech/performance-baselines.md`.

### How to verify

- **Manual**: the user plays and files notes; the debrief has owners and priorities.
- **Automated**: the export self-test, a 50-seed bot run for 1 and 4 players, and the bench smoke pass on the build.

### Acceptance criteria

- [ ] Given the M1 build, then the user has played it, and the debrief and balance report exist in `docs/playtests/` and `docs/balance/`.
- [ ] Given the integrated GPU bench, then the result is recorded against the M0 baseline.

### User stories addressed

- User story 50: a playtest build at the end of every milestone

---
