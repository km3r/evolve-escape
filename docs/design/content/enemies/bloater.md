# Enemy: Bloater

Status: Proposed · Owner: combat-designer · Last updated: 2026-11-04

Units: 1 u = 1 m; frames at 60 fps (`combat-and-controls.md`). Numbers are ranges; data holds the value (ADR-0003).

## Job
**Area denial on death.** It punishes killing things in your own face, and it rewards range and aimed long shots.

## Behavior
- Slow flow-field chase. Standard target rule (60 f re-pick, distance ÷ Threat + crowding penalty).
- **Two ways to start the fuse:** (a) body contact with a player: it roots and swells; (b) death by any cause: the fuse starts on its corpse. Only one fuse per Bloater.
- **The fuse is committed** (proposal): once it starts, freeze, stun, knockback and death do not pause, move or cancel it. The corpse is an inert husk: untargetable, not solid, doesn't block shots.
- **Burst:** hits each player overlapping the circle once. **Never hurts enemies** (enemy attack), so Bloaters never chain each other.
- **Off screen:** a Bloater whose **centre is not ≥ 1 u inside the sim's camera frame** when its fuse would start **fizzles** (small puff, no burst): the shared on-screen test and off-screen fizzle rule (`enemies.md`, G13). A fuse already running finishes even if the camera moves.
- **Burst grace** (shared rule, `enemies.md`): a player hit by any death/fuse burst ignores further such bursts for **30 f** (was 12 f; balance, G15).
- Kill credit, XP and drops happen at death, not at the burst.

| Attack | Wind-up @Normal | Danger shape | Damage (kind) | Recovery | Counterplay |
|---|---|---|---|---|---|
| Fuse burst (death or contact) | **30 f** fuse (swells) | circle, r 2.5, the whole fuse | 15–25 (hit) | — (it's gone) | kill it beyond 2.5 u; if touched, walk 1.5–2 u out (≤ 20 f) or dash (a burst checked on an i-frame is spent for you, G11) |

## Numbers (ranges)
| Stat | Range | Notes |
|---|---|---|
| HP | 40–60 | before co-op HP × |
| Move speed | 1.8–2.4 u/s | slowest chaser |
| Radius | 0.6 u | |
| Burst radius | 2.25–3 u (2.5 start) | |
| Contact damage | 0 | contact starts the fuse instead |
| Armor | 0 | |
| Threat cost | 3–4 | |

## Tags
None. An elite adds `enemy:elite` + one `elite-trait/<id>`. Enemy attacks carry data fields, not `delivery:` tags (`enemies.md`):

| Attack | `form` | `damageKind` | `targeted` | `heavy` |
|---|---|---|---|---|
| Fuse burst | `area` | `hit` | false (Threat DR doesn't reduce it) | false (death bursts are never heavy, G17) |

## Wave role
- Biome 1 Survive: from **W2**. Hidden inside Crawler swarms (punishes melee and close-range autos), in front of Brutes (choose: kill the Bloater or dodge the arc).
- `maxAlive` (proposal): **6 / 8 / 10 / 12** for 1–4P. **Husks mid-fuse don't count** toward the type cap or the alive cap (dying, untargetable; `difficulty.md` G23).

## Readability
- Mid class (1.2–1.3×). Round translucent sac body with a glowing hostile-red core; bigger than Crawlers so it pops out of the swarm.
- Fuse: body scales ×1.0 → 1.4, circle decal with progress fill, white flash on the last 6 f. Audio: rising gurgle over 30 f, wet pop.

## Co-op scaling
HP × 1.0 / 1.1 / 1.2 / 1.3 (`difficulty.md`); count via spawn budget. Burst damage and radius unchanged. In 2–4P, a Bloater killed by an ally can burst next to you: the circle is the warning, and the grace caps the damage.

## Statuses
- Alive: chill slows; freeze/stun stop the chase. A **contact fuse already running isn't stopped** (committed).
- Killed while frozen, by Shatter, or by any reaction: the **same 30 f fuse** (the ice shell cracks off as the circle appears). One rule, no exceptions.
- Knockback/throw: full while alive; a thrown Bloater hurts enemies on impact (player effect), and its burst still hurts players only.

## Elite traits
Armored ✓ (0 → 8 armor = 35%) · hasted ✓ (chase only, 2 → 2.8 u/s; fuse unchanged) · **explosive ✗**: a second burst on the same death is unreadable; the trait roll rerolls (registered, `elite-explosive.md`). Elite HP ×2.25 (range 2.0–2.5), threat cost ×3 (`difficulty.md` G23).

## Worst case
**A Combust or Conduct spread kills 6–8 Bloaters packed around a melee player** (Bone Saw, Cattle Prod) in one tick: overlapping circles cover every escape, and without grace that's 90–200 damage. The 30 f burst grace caps it at one burst per 30 f, even when DoT ticks (every 6 f) stagger the deaths: ≤ 2 bursts per player per mass-death event (QA C6); the dash still clears it. Grace is load-bearing: test it first.

## Open / TBD
- Burst grace (30 f), the on-screen test and the off-screen fizzle now live in `enemies.md`.
- Smallest test: 1 player, Bone Saw vs Railgun, 40 Crawlers + 8 Bloaters; log burst damage taken and dash use per wave.

## Review notes

### 2026-11-03 balance-analyst (M1 batch check)
- **Plausible:** 50 HP, TTK 2.1 s; threat 3–4 is fine for a spike threat.
- **Adjust burst grace 12 f → 30 f.** Burn ticks every 6 f, so DoT/Combust mass deaths are staggered across ticks. With 12 f a player can eat a burst every 12 f (up to 5/s × 15–25). With 30 f it's ≤2/s. (report: `docs/balance/2026-11-03-m1-slice-sanity.md`)

### 2026-11-03 systems-designer (registration, `interactions.md` §1)
- **Registry gap closed differently:** enemy attacks carry **no `delivery:` tags**. Use data fields: burst `form: area`, `damageKind: hit`, `targeted: false` (Threat DR doesn't reduce it). The "Tags" section stays none.

### 2026-11-03 qa-lead (M1 batch check)
- Edge: committed fuse on frozen/reaction kills; off-screen fizzle (TP-m1-25, 96).
- Co-op: an ally's kill bursts beside you; grace G15.
- Tools: `spawn … offscreen`.

**Revision 2026-11-04:** burst grace 12 f → 30 f (balance, G15); grace and off-screen fizzle moved to `enemies.md` shared rules; Tags section uses data fields (`form: area`, `hit`, not targeted) and the registry gap is closed; per-type cap counts alive enemies; elite HP ×2.0–2.5 pending G23. Still open: G13 on-screen definition, G23 husks vs alive cap.
**Revision 2026-11-04 (gaps):** applied QA gap decisions G11, G13, G17, G23: fizzle test = centre not ≥ 1 u inside the sim frame; burst `heavy: false`, spent on an i-frame; `maxAlive` name, husks don't count; elite HP ×2.25, ×3 threat.
