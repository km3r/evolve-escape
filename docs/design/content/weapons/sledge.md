# Weapon: Sledge

Status: Proposed · Owner: combat-designer · Last updated: 2026-12-23

Slate row #13 (`weapons.md`). User (2026-12-23): "Start both, Sledge and Riot Shield". 1 u = 1 m; frames at 60 fps. Data holds the real values: `game/content/base/weapons/sledge.json`.

## Pitch
You wind up, point, and everything in front of you goes flying.

## Identity
| Field | Value |
|---|---|
| Fire mode | **aimed**. The first melee weapon you point yourself |
| Role | crowd control: opens a lane through a pack |
| Tags | `mode:aimed` · `family:melee` · `delivery:strike` · `tier:1`–`tier:4` |
| Attack type | `delivery/cone` with `knockback` |
| Held | +2 armor, and melee hits heal 1% of their damage (every melee weapon) |
| Power band | level with the Railgun: less damage, far shorter reach, but armor and healing |

## Behavior
| Item | Value |
|---|---|
| By hand | a 100° swing, 3.4 u deep, up to 4 enemies. Each is pushed 2.2 u **along the aim**, so a pack becomes a lane |
| Fallback (stick idle) | a narrow tap on the locked enemy: 1 target, 0.8 u push. The swing needs the hand (Q-165 b) |
| Interrupts | a push of 0.5 u or more stops a wind-up (`interactions.md` §5.8) |
| Limits | elites move half as far; bosses and anchored enemies (Sentry) not at all |
| Walls | block the swing and stop the pushed body |

## Base numbers (tier 1)
| Stat | Value | Range | Why |
|---|---|---|---|
| Damage | 40 | 34–48 | one swing kills a Crawler |
| Rate | 0.9/s | 0.8–1.1 | heavy, and each miss costs you |
| Reach | 3.4 u | 3–3.8 | a bit past the Cattle Prod |
| Push | 2.2 u | 1.5–3 | out of contact, still in range for guns |
| Proc coefficient | 0.9 | 0.8–1 | slow and heavy |

## Upgrade hooks
- Scales with damage, melee damage, attack speed, crit. Range stats widen the reach.
- Feeds the melee loop: each enemy hit can add a Scar Tissue stack, and Trigger Grip works on it.
- **Fusions (Proposed, Q-186):** Incinerator → Slag Hammer; Riot Shield → Siege Ram.

## Co-op
- 1P: your own breathing room. 2–4P: clears a teammate or a revive marker. It can also push enemies **toward** a teammate, or out of their saws.
- Kills go to the swinger. The swing arc carries the owner's colour.

## Feel
- Hand hits use the heavy-hit stop and shake. A low thump with a whoosh. No new camera effect.
- The aim arc shows the swing's real width and depth.

## Worst combo
**Two Sledges and Riot Shield on Bulwark with the melee loop:** nothing reaches you, and each swing refills armor and HP. **Limits:** slow swings, the 65% damage cut cap, the healing limit, and bosses and ranged enemies ignore the push.

## Open / TBD
- **Not built:** pushed enemies damaging what they hit (`weapons.md` Thrown / knocked enemies), and the charged slam. Add them if the swing feels flat.
- The swing draws as the same wedge as the flamethrower; a real swing animation is art work for later.
- Playtest: does aiming a short-range weapon feel good on a stick?

## Review notes
