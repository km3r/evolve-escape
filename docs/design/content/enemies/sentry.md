# Enemy: Sentry

Status: Proposed · Owner: combat-designer · Last updated: 2026-11-04

Units: 1 u = 1 m; frames at 60 fps (`combat-and-controls.md`). Numbers are ranges; data holds the value (ADR-0003). Renamed from Turret: never shares a name or silhouette with the player's **Auto-Turret** (`weapons.md`).

## Job
**Ranged: static threat.** A fixed hazard that rewards flanking and aimed shots from range, and gives autos a job.

## Behavior
- **How it enters a wave (slice): spawned, not placed.** It's bought from the spawn budget like any enemy, then spawns **inside the current camera frame**, ≥ 8 u from every player, ≥ 3 u inside the frame edge, on open floor. It rises from a floor hatch over 60 f (can't attack while rising). If no point fits, it uses a normal spawn zone. **A rising Sentry counts toward the alive cap** and its `maxAlive` (it's about to act); the ≥ 8 u is the shared `minPlayerDistance` (range 6–10) (`difficulty.md` G23). The 60 f rise is longer than the 30 f in-frame spawn marker, so it never pops in. Arena-authored sockets ("placed") come later and need an arena data field (level-boss-designer).
- **Target:** on-screen players in LOS; score = distance ÷ Threat + crowding; re-pick every 60 f, never mid-volley.
- **Cycle:** spin-up → firing → recovery → cooldown. It turns toward its target at **≤ 60°/s** at all times, including while firing.
- **Firing:** 5–8 volleys (6 start) every 12 f, each a 3-bullet fan (±20°). Orb bullets, 6–8 u/s, stop at obstacles, fade after 14 u.

| Attack | Wind-up @Normal | Danger shape | Damage (kind) | Recovery | Counterplay |
|---|---|---|---|---|---|
| Rotating spread | **30 f** spin-up | spread fan (3 rays, ±20°, 8 u), drawn through the spin-up and kept on the current aim while firing | 4–6 per bullet (hit; bullets met during dash i-frames pass through and can't hit that player afterwards, G11) | 45 f | **flank**: inside ~5.5 u you out-turn it (6 u/s walking beats 60°/s); shoot it from range; use cover |

## Numbers (ranges)
| Stat | Range | Notes |
|---|---|---|
| HP | 80–130 | before co-op HP × |
| Armor | 3–8 (5 start) | 25% reduction at `armorConstant` 15 |
| Move speed | 0 | anchored |
| Radius | 0.7 u | solid; blocks movement |
| Cycle cooldown | 90–150 f | ≈ 4–5 bullets/s per Sentry |
| Threat cost | 5–7 | |

## Tags
None. An elite adds `enemy:elite` + one `elite-trait/<id>`. Resist flag: **`resist.displace: immune`** (`interactions.md` §5.8). Enemy attacks carry data fields, not `delivery:` tags (`enemies.md`):

| Attack | `form` | `damageKind` | `targeted` | `heavy` |
|---|---|---|---|---|
| Rotating spread | `bullet` | `hit` | true | false |

## Wave role
- Biome 1 Survive: from **W3** (Containment's turrets). Pairs with Crawlers (flank through them), Guards (crossfire), Shield projectors.
- `maxAlive` (proposal): **2 / 3 / 3 / 4** for 1–4P; rising Sentries count.

## Readability
- Mid class (1.0×), low and wide: a **squat angular dome** with a hostile-red lens on a notched hostile ring. The Auto-Turret is a rounded **tripod** on a soft owner-color ring, glowing in friendly colors.
- Spin-up: lens glow ramps and the fan decal appears on frame 0, white flash on the last 6 f. Audio: a rising servo whir, steady thumps per volley, a power-down whine in recovery (the "go" cue).

## Co-op scaling
HP × 1.0 / 1.1 / 1.2 / 1.3 (`difficulty.md`); count via spawn budget. With 2–4P one player draws the fan while another flanks; Threat decides who draws it.

## Statuses
- Interrupt rule (`enemies.md`; `interactions.md` §6): freeze or stun cancels the spin-up and stops a volley in progress; the cycle restarts. It can't be force-moved, so displacement never interrupts it.
- **Anchored** (registered): `resist.displace: immune` to knockback, pull and throw, since it's bolted down.
- Corrode and Thermal shock shred its armor (floor 0).

## Elite traits
Armored ✓ (5 → 13 armor = 46%; total cap 15) · explosive ✓ · **hasted ✗** (it doesn't move, so the trait is blank; the roll rerolls, `elite-hasted.md`). Elite HP ×2.25 (range 2.0–2.5), threat cost ×3 (`difficulty.md` G23).

## Worst case
**Two armored elite Sentries under a Shield projector bubble, in a corner, at 4P.** Crossing fans plus Guards, with flanking cut off by the hard camera wall, and an auto-only team that can't out-range them. Guards: the 60°/s turn limit, slow bullets, the per-type cap, spawning ≥ 3 u inside the frame.

## Open / TBD
- Fan width and volley count `(tune)`.
- Smallest test: 1 player, flat arena, 1 Sentry + 20 Crawlers; log how often players flank vs tank the fan, at 45 / 60 / 75°/s turn rate.

## Review notes

### 2026-11-03 balance-analyst (M1 batch check)
- **Plausible:** EHP 140 (armor 5), TTK 5.8 s / 7.6 s vs an SMG; 6.7–20 DPS if tanked; threat 5–7 fits.
- An armored elite Sentry (15 armor, ×2.5 HP) is ≈525 EHP, about 22 s vs an SMG. Static and capped at 2–4, so fine. (report: `docs/balance/2026-11-03-m1-slice-sanity.md`)

### 2026-11-03 systems-designer (registration, `interactions.md` §1, §5.8)
- **"Anchored" registered** as resist flag `resist.displace: immune` (knockback, pull, throw).
- Bullets: data `form: bullet`, `damageKind: hit`, `targeted: true` (no `delivery:` tags on enemy attacks).

### 2026-11-03 qa-lead (M1 batch check)
- Edge: turn ≤ 60°/s property; displace immune (TP-m1-29).
- Co-op: spawn point at 4P max zoom.
- Tools: `spawn … at`.

**Revision 2026-11-04:** "Anchored" is now `resist.displace: immune` (registered); Tags section uses data fields (`form: bullet`, `hit`, targeted); interrupt pointer now `enemies.md`; armored example 5 → 13 (46%), cap 15; per-type cap counts alive enemies; elite HP ×2.0–2.5 pending G23. Still open: G11, G23.
**Revision 2026-11-04 (gaps):** applied QA gap decisions G11, G17, G23: bullets pass through i-frames; fan `heavy: false`; rising Sentries count toward the alive cap and `maxAlive`; shared 8 u spawn distance; elite HP ×2.25, ×3 threat.
