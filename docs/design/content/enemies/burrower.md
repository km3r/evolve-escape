# Enemy: Burrower

Status: Proposed · Owner: combat-designer · Last updated: 2026-12-23

1 u = 1 m; frames at 60 fps. Ranges, bold = start value, before the biome multiplier (difficulty-designer). All numbers `(tune in prototype)`.

## Job
**Ambush: no spot is safe for long.** It travels underground where you can't hurt it, comes up under you, then sits there exposed.

## Behavior
1. **Dig in:** 24 f, still hittable.
2. **Tunnel:** underground for at most **180 f** (150–210), following the flow field at **4.8 u/s** (4.2–5.2), so it goes round walls. It can't be targeted or hit, doesn't touch anyone and doesn't block. A **raised dirt trail** follows it the whole time.
3. **Surface:** within 1 u of its target (with a free token), it stops and cracks the ground for 42 f, then bursts out. If the 180 f run out first, it comes up where it is, so outrunning it gives you a free kill.
4. **Exposed:** **100 f** (80–120) above ground, not moving. Then it digs in again.

| Attack | Wind-up | Danger shape | Damage (kind) | Recovery | Counterplay |
|---|---|---|---|---|---|
| Surface burst | **42 f** (crack decal, fixed in place) | circle r **2** | **14** (12–18), `hit`, 1 u push | **100 f** | watch the trail and walk off: 2.4 u from dead centre = 24 f, which leaves 18 f to react |

It has no contact damage.

## Numbers
| Stat | Start (range) | Notes |
|---|---|---|
| HP | **55** (45–70) | killable in one exposed window by a tier 1–2 loadout |
| Armor | 0 | |
| Radius | 0.55 u | |
| Threat cost | **3** (3–4) | |
| `maxAlive` 1–4P | **3 / 5 / 6 / 8** | |
| `tokensPerTarget` | **1**, in the shared **`pin`** group (below) | |

Attack data: `form: area`, `damageKind: hit`, `targeted: true`, `heavy: true`. Tags: none.

**Shared token group `pin`** (new, used by Burrower, Slammer and Snare Vine): one of these three attacks per player at a time. A Snare Vine's leash keeps the token until it ends.

## How each build answers it
| Build | Answer |
|---|---|
| **Melee** | it delivers itself. Step off the crack, step back in, 100 f of free hits |
| **Aimed** | pre-aim the crack; full burst into the exposed window |
| **Auto** | autos ignore it underground, so they never waste shots, and shoot it as soon as it's up |

## Statuses and knockback
- Underground: no new hits or statuses; damage over time already on it **keeps ticking** (a real Toxic / Thermal payoff). Zones and mines ignore it.
- The 42 f crack can't be interrupted (nothing can reach it). That is why it's 42 f and not 30.
- Exposed: everything works in full. Freeze or stun during dig-in keeps it up.

## Wave role
- Biome 2 from **W1**: its signature enemy, so it teaches early. Pairs with Spitter and Stalkers (they move you while the trail closes in).
- **Not as a Hunt target:** it can be hit for only about a third of its cycle, so the hunt would take three times as long.
- Acid and spores don't hurt it underground. Collapsing floors: it can't surface on a warned or missing cell; it uses the nearest safe one.

## 1–4 players
HP × 1.0 / 1.1 / 1.2 / 1.3; count by spawn budget. It never re-targets underground, so the trail always means one person. A burst on a reviver pauses the revive.

## Elites
Armored yes · hasted yes (tunnels at 5.4, never faster than you walk) · explosive yes · regenerating **no** (healing while untouchable is pure waiting).

## Worst case
**8 Burrowers at 4P as the last enemies of a Purge:** the team waits for them to come up. **Limits:** 180 f underground at most, then 100 f exposed; `maxAlive`; the alive minimum keeps other targets around. Second worst: a crack while you're leashed. The `pin` group rules it out.

## Readability
- Mid class. A blunt, armoured mole-worm with **two big digging claws**; only its top half is ever above ground.
- At 48 px: the trail is a line of raised, moving clods (motion and height, not colour) with a hostile-red glint at its head. The crack is the normal hostile circle.
- Never hide the trail under hazards or fog (same rule as telegraphs).
- Audio: a low rumble that follows the trail, a crack at frame 0, a burst of rubble.

## Build: reuse and new
| Piece | |
|---|---|
| Movement and attack | **new `behaviour/burrow`** (tunnel, crack, burst, exposed). Circle, hit and recovery use the same calls as `leap-slam` |
| Core | **new: an "underground" enemy state** (not targetable, no hits, no contact, no separation). Biggest item here; bosses can use it too |
| Core | **new: `tokenGroup`** in behaviour data, so several enemy types share tokens |
| Client | trail effect |

## Open / TBD
- Smallest test: 1 player, 2 Burrowers + 10 Crawlers. Log bursts taken (pass: under 1 in 5) and whether players hit it in the exposed window.

## Review notes
