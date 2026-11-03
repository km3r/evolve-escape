# Combat and controls

Status: Draft · Owner: combat-designer · Last updated: 2026-11-02

## Default controls (draft, gamepad)
| Input | Action |
|---|---|
| Left stick | Move |
| Right stick | Aim aimed weapons |
| RT | TBD: force-fire aimed weapons / hold to focus (see below) |
| LT / RB | Prototype both: no active vs. one character-specific active (Q-007) |
| A | Interact (menus, pickups if needed) |
| Start | Pause (any player) |
| Keyboard + mouse | WASD to move, the cursor aims; abilities on mouse buttons and Space |

The rule: no action may require taking the right thumb off the stick during combat.

## Aiming models (Q-005: decided 2026-11-03, model C+)
**Decision:** weapon-defined (C), with the fallback (C+). Each weapon is `auto` or `aimed` and players mix them freely. When the right stick is idle, aimed weapons auto-fire at a reduced rate. Weapons that fuse an auto and an aimed parent become hybrids (see `progression.md` §3). The comparison below is kept for reference.

| | A. Slot split | B. Any weapon, either mode | C. Weapon-defined | D. Focus point |
|---|---|---|---|---|
| Rule | X auto slots + 1–2 aimed "hand" slots | The right stick redirects all weapons and grants an aiming bonus | Each weapon is `auto` or `aimed`; mix freely | The stick places a point that `aimed` weapons fire at |
| Build decision | Fixed split, so less | Small (aim or not, any time) | **Large**: how many aimed weapons do I commit to? | Medium |
| Clarity | High | Medium | High | Lower (an extra on-screen point) |
| Weapon identity | Good | Weak (every weapon does both) | **Strong** | Good |
| Chill-player friendly | Medium (hand slots sit idle) | High | High (go full-auto) | Medium |
| Balance difficulty | Medium | High (two modes per weapon) | Medium | Medium |

**Recommendation: C+.** C, plus: when the right stick is inside its deadzone, aimed weapons fall back to auto-targeting at reduced effectiveness (assumption: −40% fire rate, tune in prototype), so they're never dead weight. Holding RT could fire them at full rate in the last aimed direction ("focus" mode), which helps keyboard-and-mouse parity and accessibility.

### What aimed weapons get in return for attention
Pick from these per weapon (each weapon chooses 1–2): longer range, piercing lines, weak-point crits (precision zones on elites and bosses), charge shots, slower and heavier projectiles that need leading, and on-hit effects auto weapons can't carry.

### Aim assist (controller)
Cone magnetism (assumption: ±8° at the default setting, scaling with an accessibility option) toward the nearest enemy in the cone; stronger toward weak points. Off for keyboard and mouse.

## Combat feel budget (draft)
| Effect | Per event | Stacking cap when 4 players overlap |
|---|---|---|
| Hit-stop | 0–3 frames, only on heavy aimed hits and crits | max 1 per 10 frames globally |
| Screen shake | small, only for your own heavy hits and the big boss attacks | global cap; option to reduce or turn off |
| Flash | enemy hit flash 2 frames | — |
| Damage numbers | setting: off / own / all / merged | merge above N per second |

## Co-op combat rules (draft)
- Friendly fire: off by default; optional modifier.
- Enemy targeting: nearest player, with a "spread" bias so that one player doesn't pull everything (tune).
- Kills and procs: credit goes to the player who dealt the final hit. Currency is per player, plus some shared team pickups (Q-008).
- 0 HP: the player is out until the wave ends and returns at the next shop. Everyone out = run over (Q-011). Spectating ideas: Q-017.
- Camera: top-down 3D, angle and zoom range to be tuned in the spike (perspective vs. orthographic TBD with art-director).
- Camera: shared, zooms out to fit all players up to a maximum zoom, then gently pulls back players who stray past the edge (TBD: leash vs. invisible wall).

## Enemy archetypes (starter set to design)
Chaser · Charger (telegraphed dash) · Ranged spitter · Tank · Splitter · Area-denial (leaves hazards) · Support (buffs or shields others) · Elite modifier (applies to any of the above).

## Open / TBD
- Q-007 active abilities (prototype both), Q-017 spectating while out.
- Should team-wide pressure ease a little while a player is out? (with difficulty-designer)
- Does moving reduce accuracy or rate for aimed weapons? (a skill trade-off vs. frustration)
- Weapon slot count (Brotato uses 6).

## Review notes
