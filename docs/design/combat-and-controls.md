# Combat and controls

Status: Draft (aiming, dash and revive decided 2026-11-03) · Owner: combat-designer · Last updated: 2026-11-03

## Default controls (draft, gamepad)
| Input | Action |
|---|---|
| Left stick | Move |
| Right stick | Aim aimed weapons |
| **RB (or LT)** | **Dash** (universal, decided; binding TBD in prototype) |
| RT | TBD: "focus" (aimed weapons fire at full rate in the last aimed direction) |
| LB | Item/mutation active, only if a mutation or item grants one (TBD) |
| A | Interact: revive a downed ally (channel), menus |
| Start | Pause (any player) |
| Keyboard + mouse | WASD to move, the cursor aims, Space to dash, mouse buttons for focus/actives |

The rule: no action may require taking the right thumb off the stick during combat.

## Dash (decided: universal, short, with i-frames; Q-039)
- Every character has the same dash on a cooldown. The **Dash cooldown** stat and some mutations modify it.
- **Feel (decided):** a short dodge with brief invulnerability that rewards timing against telegraphs. Starting numbers to tune: ~3 units, ~8 frames invulnerable at 60 fps, ~1.5 s cooldown, one charge (mutations may add a second).
- Enemy and boss attacks are designed around it (`enemies.md`): readable wind-ups that a well-timed dash beats.

## Aiming (Q-005: decided, model C+)
Each weapon is `auto` or `aimed`, and players mix them freely. When the right stick is idle, aimed weapons auto-fire at a reduced rate (−40% start value; tune). Fusing an auto and an aimed weapon makes a `hybrid` (`progression.md` §3).

### What aimed weapons get in return for attention (decided)
**Higher burst damage and unique effects** (pierce, charge, ricochet, knockback lanes, pull, lob over cover, mark for allies). See `weapons.md`. Weak points and precision zones are **not** part of the reward.

### Aim assist (controller)
Cone magnetism toward the nearest enemy in the cone (assumption: ±8°). Off for keyboard and mouse. Aim-assist strength is a per-player input setting (Q-043).

The original comparison of the four aiming models (slot split, any-weapon, weapon-defined, focus point) is in git history (commit 315ca13).

## Combat feel budget (draft)
| Effect | Per event | Stacking cap when 4 players overlap |
|---|---|---|
| Hit-stop | 0–3 frames, only on heavy aimed hits and reactions | max 1 per 10 frames globally |
| Screen shake | small, only for your own heavy hits and big boss attacks | global cap; option to reduce or turn off |
| Flash | enemy hit flash 2 frames | — |
| Damage numbers | setting: off / own / all / merged | merge above N per second |

## Co-op combat rules
- **Going down (decided):** at 0 HP a player is out. A teammate can revive them mid-wave by spending a **team revive charge** and channeling briefly next to them. Otherwise they return at wave end. Everyone out at once = run over. Charges are a run-wide team pool (1/2/3/3 by player count). Players who are out spectate. Details: `core-loop.md`.
- Friendly fire: off; only an ascension level turns it on (Q-042).
- Enemy targeting: nearest player with a spread bias; tank characters may draw aggro via a Threat stat (`characters.md`).
- Kill credit: the player whose hit killed (or triggered the killing reaction). XP goes to everyone anyway; credit matters for on-kill effects.
- Camera: shared top-down 3D; zooms out to fit all players up to a maximum, then gently pulls back players who stray (leash vs. invisible wall TBD).

## Enemies
See `enemies.md` (roster, telegraph rules, bullet density).

## Open / TBD
- Dash numbers and button (tune in prototype). Do mutations/items grant extra actives on LB?
- Does moving reduce aimed-weapon accuracy? (a skill trade-off vs. frustration)

## Review notes

### 2026-11-03 whole-design review: **Revise** (full report: `docs/reviews/2026-11-03-whole-design.md`)
- Revive on A breaks the thumb rule (Q-055). Proposed layout: LT dash · RT focus/fire · LB interact · RB reserved.
- "Idle stick" is undefined on mouse and keyboard (Q-056); it blocks the aimed eDPS check.
- Aim math: with the −40% fallback, low-skill aiming loses to idling. Needs ≈ −55–60% or a changed target (balance + combat).
- Kill credit for reactions is stated as decided here but TBD in `interactions.md` and `coop.md`: align them.
- Hybrid weapons: do they count as aimed, auto or both for mutations? Where does the auto half fire while aiming?
- Camera limits and team-splitting wave types (Q-059). Dash i-frames vs acid pools, tethers and floods; does damage or a dash interrupt a revive channel? Hit-stop only on the hit entity.
