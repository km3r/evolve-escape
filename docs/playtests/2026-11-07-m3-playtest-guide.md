# M3 playtest guide (Run structure: Biome 1)

Status: Draft · Owner: qa-lead · Last updated: 2026-11-08

About 45–60 min, solo (2P if a second pad is handy). The goal is the **run**: objectives, choices, limits, bosses, results. It also covers the deferred M2 build-craft checklist. Build checks all pass (self-test in the exported build, 564 sim tests, 50-seed bot sweep).

## 1. Launch
- Build: `game\build\windows\Evolve.exe` (content folder next to it).
- **Fastest path: the main menu's PLAYTEST section** (ui-ux §18.10): "How to playtest" plus 8 scenarios, each starting at the right slot with a matching build (data: `game/content/base/presentation/playtest.json`). Play them in list order; the rest of this guide still applies.
- Plain launch: join (pad **A** / **Enter**), pick a character, ready. **Joined play now starts the Biome 1 run** (`run/biome-1`); no flags needed.
- With the debug overlay: `game\build\windows\Evolve.exe -- --overlay`
- Results screen: **A / Enter** = same team again (back to select), **Start / Esc** then hold **A** = main menu.

**The run:** W1 Survive → W2 Purge → **Choice 1** → W3 → **Warden Unit** (mini-boss) → W4 Hold → **Choice 2** → W5 → **Lockdown AI** (boss). A shop after every fight.
| Choice | Branches (wave + reward) |
|---|---|
| 1 | Hunt + Bonus item · Lockdown + Extra money · Survive + Normal (default) |
| 2 | Escape + Extra XP (default) · Lockdown (hardened) + Special shop · Hunt (2 targets) + Exchange (2P+ only) |

**Two runs see all six wave types:** Run A: Hunt at Choice 1, Escape at Choice 2. Run B: Lockdown at Choice 1, Lockdown (hardened) at Choice 2.

## 2. What's new on screen
- **Objective block** (top centre): where you are, the goal and progress, and the **LIMIT** track: a rail filling toward a fail. ◆ = full quick-clear bonus up to here, ┊ = soft limit (more enemies after it, hatched), ✗ = the wave fails (the run goes on, only the branch reward is lost). The chip on its right shows the bonus (◎ +6 · 0:22) or, near the end, **✗ FAILS IN 0:18**.
- **Vote board** at a choice break: everyone moves a bracket and votes with A; B = later. 2P+: a 20 s board timer, then a LAST CALL if someone readies without voting.
- **Boss block:** HP with phase ticks, the damage state (SHIELDED, CORE SEALED, CORE OPEN, OVERHEATED), the Lockdown AI's sync map ("needs n").
- **Solo second wind:** the pip next to "Lv"; going down shows a ring and "SECOND WIND", then "LAST LIFE".
- **Results** after the boss (cleared or survived) or a loss.

## 3. Console shortcuts (`` ` `` key)
| Command | Does |
|---|---|
| `run goto 4` | win every wave up to slot 4 and start it (1 = W1 … 4 = Warden, 5 = W4 Hold, 7 = boss) |
| `wave time 60` | set the running wave's clock (see the limit track, the fail chip) |
| `wave win` / `wave lose` | end the wave; **`wave lose` is a wipe (the run ends)**. For a hard-limit fail (run goes on) use `wave time` near the limit |
| `branch force 2` | in a choice break: play branch 2 |
| `god on`, `give weapon railgun 1 2` (P1, tier 2), `give currency 300` | as before; the number after a weapon ID is the **player**, the tier comes after it |

## 4. Checklist
Use **[the M3 playtest checklist](../qa/test-plans/m3-run-structure.md#m3-playtest-checklist-issue-18-by-hand-in-the-exported-build)** and its **deferred M2 checklist** right under it. Note your biome time from the results screen (target ~11.7 min including breaks).

## 5. Known gaps (don't report these)
- Greybox everything; no attack audio or VFX beyond telegraphs.
- No tie-sweep animation on the vote; the wave intro says "tie · random".
- 2P+ revives arrive in M5 (out players return at wave end).
- Bot sweep says the **hardened Lockdown** is the hardest W5 at 1P (fails ~40–50% for bots): tell us if it felt unfair.

New since the first export (2026-11-08): the wave intro and first-time "how to" lines, breakable pillars (Warden yard) and crates (Escape), Hunt targets pay a reward, a boss clear pays a free item pick (Q-103), a fixed camera in boss fights, results Build details (Y / Tab).

## 6. After
Keep `%APPDATA%\Godot\app_userdata\Evolve\replays\last.replay.json` (the pre-export one is backed up as `last.replay.pre-m3-export.json`). Paste your notes into `/playtest-debrief`.
