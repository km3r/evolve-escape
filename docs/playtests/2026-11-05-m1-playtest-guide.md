# M1 playtest guide (Combat feel)

Status: Draft · Owner: qa-lead · Last updated: 2026-11-04

About 30–40 min, solo. The goal is **combat feel**, not progression. Build checks all pass (see the end).

## 1. Launch
- Build: `game\build\windows\Evolve.exe` (content folder is next to it).
- Plain launch: join screen → **pad A** or **Enter** to join → **Start** / **Enter** to begin → pick a character.
- Skip character select (game args go after `--`):
  ```
  game\build\windows\Evolve.exe -- --character character/bulwark
  ```
  Ids: `character/baseline`, `character/bulwark`, `character/cryo-failure`, `character/overclocked`.
- Each run is the **Cellblock A Survive** wave (45 s). At 0 HP or wave end, **A / Enter** restarts with a new seed.
- Quit: close the window. Unplugging the pad pauses until it's back.

**Controls**
| | Pad | Keyboard + mouse |
|---|---|---|
| Move | left stick | WASD |
| Aim (aimed weapons) | right stick | mouse, only while LMB is held |
| Focus (hold last aim) | RT | (LMB held) |
| Dash | LT | Space |
| Interact | LB | E |

**Handy extras**
- Debug console: `` ` `` key. `give weapon railgun`, `spawn brute 1 elite armored`, `spawn lunger 4`, `god` (toggles), `help`.
- Railgun from the start: `-- --character character/baseline --weapon weapon/railgun --weapon weapon/security-smg`
- F3 overlay (stats, damage); `--shake 0.5`, `--mute`.

## 2. What to play
| # | Character | Starts with | Try |
|---|---|---|---|
| 1 | baseline | Security SMG (auto) | 2–3 waves; then add Railgun or Flare Pistol (aimed) |
| 2 | bulwark | Bone Saw (auto) | tanky, slow, enemies want you |
| 3 | cryo-failure | SMG firing Cryo | freezes; less damage |
| 4 | overclocked | Flare Pistol (aimed) | heat builds fire rate; vent at 100% |

Optional: try a few of the 12 weapons with `give weapon <id>` (acid-sprayer, attack-drone, auto-shotgun, bone-saw, cattle-prod, cryo-grenade, cryo-mine-layer, flare-pistol, incinerator, railgun, security-smg, spore-pod, tesla-coil).

## 3. What to watch for
**Aiming**
- Stick aiming feels direct? Owner-color aim line shows where you shoot?
- Let go of the stick: 12-frame grace, then **fallback** (auto-fires at the nearest enemy, ~45% rate). Is the drop noticeable? Is aiming clearly worth it?
- RT focus: holds the last direction. Useful or ignored?
- Mouse: aims only while LMB is held.

**Dash**
- Distance and cooldown (~1.5 s) feel right? I-frames: do bullets pass through you when the dash is timed well? Same dash while slowed or venting?

**Enemies (all 8 can spawn)** — can you see each attack coming and react?
- Crawler (swarm), Lunger (crouch + line, then lunge), Guard (bullet bursts), Bloater (bursts on death), Brute (big club sweep, punish window after), Sentry (turret fan), Shield projector (bubbles allies), Sniper drone (laser line, then shot).
- **Elites** (rare, ~4%; force with the console): armored (+armor), hasted (faster walk), explosive (ring, then burst on death).

**Hit feedback and sound**: hit flash, small shake, damage numbers, placeholder sounds. Too much, too little, unclear?

**Art (new minimalist toon look)**
- Dark outlines on players, enemies, held weapons. Thick enough? Does Bulwark (dot eyes), Brute (club in hand) and Railgun (chunky) read zoomed out?
- **Railgun faces your aim** (and the body faces the weapon).

**Squint test** (style guide §3): mid-fight, squint (or blur your eyes). Can you point to every enemy attack, yourself, the enemy mass and pickups within ~1 s?

## 4. Optional M2 preview (early, not the focus)
`Evolve.exe -- --run run/test-3`: three waves with a break after each (stat/mutation picks, shop, combine, fusion). Rough and unbalanced; a line or two of notes is plenty.

## 5. Notes template (copy, fill, paste back)
```
Character / weapons:
Good:
Bad:
Confusing:
Aiming (stick vs fallback, focus):
Dash:
Enemies (readable? unfair?):
Feedback / sound:
Art / outlines / squint test:
Bugs (what you did -> what happened):
M2 preview (optional):
```

## Build checks (2026-11-04)
Export self-test PASS · 381 sim tests pass · validate / smoke / golden PASS · bots 50 seeds: 1P 16/50, 4P 20/50 cleared, 0 crashes · iGPU bench 1280×800: 154 fps avg, 140 1% low (M0: 165 / 160).
