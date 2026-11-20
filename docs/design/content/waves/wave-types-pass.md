# Wave types pass: a richer Escape, and a check of the others

Status: Proposed (option B chosen by the user 2026-11-17, Q-125; built) · Owner: level-boss-designer (drafted by the wave-types session, with difficulty-designer's numbers from `m3-wave-types.md`) · Last updated: 2026-11-20

Playtest 2026-11-16 F4 (P0): *"Escape stage type doesn't seem right. Not sure what to do beyond stand on the circle."* This doc says why, gives four options for Escape with a recommendation, and does a lighter pass on the other types. **Decided (Q-125, 2026-11-17): B.** The user also wants C (push the lift cart) kept as an idea for a separate wave type later (§5). Values here are intent and ranges; data holds the numbers (rule 6).

## 1. Why Escape reads as "stand on the circle"

How it works today (`objective/escape`, `waves/freight-escape.json`): gas seals the arena in 4 timed steps (12/24/36/48 s) from the west toward a lift pad at the east edge. The pad opens after step 3 (36 s). An up player who steps on it is locked, invulnerable and still firing. The wave ends when every up player has exited.

| Problem | Effect on the player |
|---|---|
| **Nothing the team does changes the clock.** Steps and the pad are pure timers | For 36 s the job is "kill what's near and drift east", which is Survive. Playing well or badly ends the wave at the same time |
| **The pad is drawn as a goal ring from tick 0**, but it's closed until 36 s | The only visible goal is a circle that does nothing when you stand on it. Players stand there and wait |
| **The finish is "stand in a circle"**, the same verb and the same ring as Hold | It doesn't feel like its own wave type |
| **No decision points.** One lane, no reward for going faster, nothing to grab before the gas | No choices during the wave; the gas is only a wall that pushes |
| **The HUD says "SEAL 2/4 · next 0:07"** | It tells you when the wall moves, not what to do |

So the gas is fine as **pressure**, but Escape has no **job**. The fix is to give the team something to do that the clock depends on.

## 2. Escape options

Every option keeps what works: the gas steps with a 90 f warning, pursuers from the gas side, exited players covering stragglers, one shared frame, out players don't block the end.

| | **A. Clarity only** | **B. Bulkhead breakout** (recommended) | **C. Push the lift cart** | **D. Fuses for the lift** |
|---|---|---|---|---|
| The job | Same as now, explained better | Break each bulkhead's release panel to open the door ahead, before the gas reaches you; the last one calls the lift | Stay next to a cart carrying the lift's power core; it rolls toward the exit only while someone escorts it | Pick up fuses that appear in the bands about to seal and carry them to the lift; the lift opens when it has enough |
| HUD line | "OUTRUN THE GAS · LIFT IN 0:12" | "OPEN BULKHEAD 1 / 3" → "LIFT OPEN · GET ON" | "ESCORT THE CORE · 40%" | "FUSES 2 / 3" |
| Choices during the wave | none new | burst the panel vs. clear the pursuers; split (one shoots, others cover) vs. stack; go fast for the time bonus vs. play safe | escort vs. clear ahead; stack (faster) vs. spread | dive into the warned band for a fuse vs. stay safe; who carries |
| Does play change the clock? | no | **yes**: a fast team reaches the lift at ~25 s, a slow one is pushed by the gas to ~48 s | yes | yes |
| Distinct from the others? | no (still Hold's ring at the end) | yes: the only type where the team **moves forward through a sequence** | partly: a moving Hold zone ("stand in the circle" again) | yes, but "carry" is a new verb for one wave |
| What failing costs | — | a closed bulkhead is forced open when the gas seals its band: the team takes gas while it walks through. Damage, never a trap | the gas catches the cart: same as B | lift opens at the last step anyway (old Escape), no bonus |
| 1–4P | unchanged | panels by N (1/1/2/2, total HP × playerMult, split like Lockdown vents); 2 panels at 3P+ sit at the north and south ends of the bulkhead, so the team spreads across the band but stays in frame | cart speed by escorts present (Hold's `min(k, A)/A` curve) | fuses by N (Hunt's +1 at 3P+) |
| Build cost | small: HUD text, pad hidden until open | **medium, plug-in + data only**: uses the existing doors (`SetDoors`, as the Lockdown AI), terminal targets (`SpawnObjective`) and gas. No core-loop edit | medium: moving zone + gas tied to it; client needs a cart | large: a carry state is new world API (core-adjacent) |
| Risk | doesn't answer F4 | panels look like Lockdown vents (mitigated: one at a time, on the door, in your path) | still "stand in the circle" | new mechanic for the slice; carry rules (dash, out with a fuse) |

### 2.1 B in detail (Freight Dock)

```
x: -20.5     -11      -3       5        14   20.5
   |  band 1  |  band 2 |  band 3 |  band 4 | lift |
   |  start   B1        B2        B3       pad   |
   gas steps S1..S4 seal x < -11, < -3, < 5, < 14 (unchanged)
```
| Rule | Value (range) | Note |
|---|---|---|
| Bulkheads | **3** full-depth doors at x −11, −3, 5 (the step lines). Bodies blocked, shots pass (door rules, `interactions.md` §11.7) | data: `bulkheads[]` with x and panel sockets |
| Panel | the next bulkhead's panel is lit; the rest are dark. Shoot it to 0 → the door opens and the next panel lights | `enemy/terminal` body; low-priority auto target, so **aimed weapons are the fast way to open it** (pillar 1) |
| Panel HP (1P) | **~6 s** of half the median loadout's DPS: ~160 / 200 / 240 for B1/B2/B3 at W5 (120–300) | × playerMult(N), split over the panels (Q-097 pattern). difficulty-designer tunes |
| Forced open | if the gas seals the band in front of a closed bulkhead, the door opens at that seal tick | worst case is today's Escape plus a gas tick; never a trap |
| Lift | **opens when B3 opens** (not on a timer). Pad drawn as a closed lift (no goal ring) until then | removes the "circle that does nothing" |
| Ambush | the wall vents (V3–V6) in the open stretch ahead (past the gas, before the first closed door) join the gas-side spawn points, paid from the same budget | going fast isn't free; pressure from ahead as well as behind |
| Time bonus | Escape becomes eligible (the existing `timeBonus`): target **~32 s**, bonus below it | speed pays; resolves the `interactions.md` §11.9 TBD |
| Soft limit | **48 s** (the last step reaches the pad ring), now in data: it ends the time bonus and starts the shared soft-limit ramp (+10%/10 s spawns, rewards shrink) for the last 12 s | gives the soft limit the job `interactions.md` §11.9 asked for |
| Expected length | fast team ~25–30 s, median ~35–40 s, slow ≤ 48 s + walk | today: always 36–48 s |

**Co-op:** at 1–2P one panel per bulkhead (centre). At 3–4P two (north and south end), both needed: the team naturally splits across the 24 u band and regroups at the door, inside one frame. Exited players still cover the last ones. Out players don't block a panel or the lift.

**Other arenas later:** any Escape arena declares its bulkhead lines and panel sockets in data; a layout with no bulkheads plays as today (the `cellblock-escape` test fixture keeps working).

## 3. The other wave types

| Type | Player's job | Readable? | Distinct? | Suggestion | Pri |
|---|---|---|---|---|---|
| Survive | stay alive until the timer ends | yes (timer) | it's the baseline (W1 only) | none | — |
| Purge | kill the quota | yes (counter) | weakly: Survive with a counter, where speed matters | **option:** elites count 3 toward the quota and keep their outline, so "focus the elite" is a choice (data field `eliteCount`, default 1). Wait for the next playtest first | P2 |
| Hunt | find and kill the marked elites | yes (markers, camera frames them) | yes | none | — |
| Hold | stand in the zones; split or stack | yes (meters) | yes, **once Escape stops ending on a ring** | none | — |
| Lockdown | shoot the vents shut | yes, after the vent HP bar (M3 F06) | yes; Escape B's panels are one at a time and on a door, vents are spawners | none | — |
| Mini-boss / biome boss | kill the boss | — | — | out of scope (lockdown-boss session, F1/F2) | — |

**Verb check (after B):** Survive endures, Purge kills fast, Hunt chases, Hold stands, Lockdown shoots fixed things to stop spawns, **Escape breaks through and moves**. Without B, Escape and Hold share "stand in a ring".

**Common clarity fix (any option):** the HUD goal line names the next action, not the timer, and a goal ring is drawn only while standing in it does something.

## 4. Recommendation

**B, Bulkhead breakout**, with the Purge elite-count idea parked until the next playtest. It gives Escape a clear one-step-at-a-time goal, makes speed and positioning matter, plays on one shared screen at 1–4P, and builds as plug-in + data on existing door, terminal and gas mechanics. If the user wants the smallest change now, A is a half-day fix but leaves F4 mostly open.

## 5. As built (2026-11-17) and follow-ups

- **Plug-in + data only.** `objective/escape` takes optional `bulkheads` (x, hp, panel sockets), `panels` by N, `panelEnemy`, `panelHpMultiplier`, `doorThickness`, `forceOpenMargin`. No bulkheads = the old timed pad (`wave/cellblock-escape` fixture unchanged). Doors use the existing door rules (bodies blocked, shots pass), panels are `enemy/terminal` objective targets, both already drawn by the client. No core-loop edit.
- **Freight Dock data:** bulkheads at x −11 / −3 / 5, panel HP 180 / 220 / 260 at 1P (assumption), sockets alternate north/south (the solo panel is the first), `targetSeconds` 32, `softLimitSeconds` 48.
- **Bots (Biome 1 run, Escape forced, 8 seeds, perfect bots):** waves cleared avg 1P 12.1 (was 11.5), 4P 15.0 (was 14.0). Wave-only 4P: 10/10 cleared at ~19.5 s (was 7/10 at ~35 s). Kills per run fall ~15–20% because the wave is shorter.
- **Follow-ups (owners):** difficulty-designer: panel HP and the 32 s target against the human-strength profile (perfect 4P bots clear in ~20 s); `m3-wave-types.md` Escape table. level-boss-designer: `containment.md` freight-dock table and `levels-and-bosses.md` Escape section. systems-designer: register bulkheads and release panels in `interactions.md` §11.5 (review note left there). ui-ux / art: the doors reuse the Lockdown AI's red door draw; a bulkhead look of their own is TBD.
- **Playtest 2026-11-17 G7 (2026-11-20):** "still a little too easy" → small step in data: spawn rate 4.4 → 4.84 (+10%), panel HP 180/220/260 → 210/250/300 (~+15%); bots in the full Biome 1 run with Escape forced: 1P waves cleared 13.4 → 13.0, 4P unchanged (15.0). "Jumpy when moving to the next door" → the camera: Escape frames the lit panel, and the next panel appears ~8 u ahead on the other side, so the camera target jumped 8–9 u in one tick and the 0.3 s ease snapped to it (players, gas and doors don't move anyone). Fix: `camera.json` `maxPanSpeed` 16 u/s and `maxZoomSpeed` 10/s (client), so objective changes glide. Not yet felt by a human.
- **Idea kept (user): "push the lift cart"** (option C) as a separate wave type later: a moving escort zone, gas tied to the cart's progress. Would be its own `objective/<id>` plug-in.

## Review notes
