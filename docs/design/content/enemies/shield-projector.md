# Enemy: Shield projector

Status: Proposed · Owner: combat-designer · Last updated: 2026-11-04

Units: 1 u = 1 m; frames at 60 fps (`combat-and-controls.md`). Numbers are ranges; data holds the value (ADR-0003). **The slice's only shield source** (the shielded elite is cut, Q-071).

## Job
**Support: protect.** A priority target that makes a pack tougher until someone focuses it or Overloads it.

## Behavior
- **Follows a pack:** picks the densest cluster of non-projector enemies within 12 u and stays 3–5 u **behind** it (away from that cluster's target player). Backs off if a player comes within 4 u. No attack, no contact damage.
- It doesn't target players itself; its position uses the pack's targets, so Threat moves it indirectly.
- **Projects bubbles** onto enemies within range (rules below), with a pale tether line to each.

## Enemy shield (`status/shield`, registered in `interactions.md` §4.5)
| Rule | Value |
|---|---|
| What it is | Non-element status `status/shield` (kind `absorb`, one instance per enemy): a **damage pool**, not a projectile blocker. Shots still hit, pierce on, crit and trigger `on-hit` |
| Formula step | **Step 8**, after armor and vulnerability (step 6) **and the min-1 clamp** (step 7), so the clamp never pushes 1 damage through a full bubble; overflow carries into HP (`interactions.md` §2). The breakdown shows the absorbed amount (Issue 10) |
| Shield HP | **30–50% of the target's max HP** (40% start), min 10, max 80. Uses co-op-scaled max HP, so it scales with player count by itself |
| Range / leash | applies within 4–6 u (5 start); drops if the target is > 8 u from its projector for 60 f |
| Targets | up to **3–5 enemies** (**4 start**; was 4–8, 6 start); priority: elites, then highest max HP, then nearest. Never itself, never another projector, never `enemy:boss` |
| Forming | grows over 30 f (absorbs from the start) |
| Regen | **none**. A broken or stripped bubble can't come back on that enemy for **240–360 f** (300 start) |
| Two projectors | **no stacking**: one bubble per enemy; a second projector skips shielded enemies (2 projectors cover up to 8) |
| Projector dies | its bubbles vanish at once in the sim (12 f fade visual) |
| DoT, reaction damage | hit the bubble first (they're in the damage pool) |
| Statuses | **apply through the bubble** (chill, burn, jolt, corrode stack normally); this is what makes Overload reachable |
| Control | freeze, stun, knockback, pull and throw apply normally |
| **Overload** | `verb/strip-shield`: strips the bubble **fully** on every enemy the Overload hits, and they get the re-shield lockout. **Hitting the projector** with Overload collapses all its bubbles (accepted, systems), and its stun (×0.5 if elite) stops new bubbles. Bosses never carry projector bubbles; their own shields lose 25–50% to Overload (`interactions.md` §5.8) |

**Why 4 targets instead of a higher cost** (balance offered cost 7–9 *or* 3–5 targets): at 6 targets the projector bubbled almost its whole escort, ≈ 25–35 EHP per threat. Cutting to 4 brings it to ≈ 20–30 EHP per threat, inside the Crawler (20) to Brute (35) band, at the same price.
- **Readability:** at most 4 tethers and bubbles per projector, 8 with two. Raising the cost would leave 12 on a 4P screen.
- **It keeps its job:** the priority rule (elites, then highest max HP) still puts the bubbles on the Brute or elite that matters.
- **Budget fit:** at 5–7 it still fits W4 budgets next to its ≥ 4-enemy escort. At 7–9 the escort would shrink while one projector still covered all of it.

## Numbers (ranges)
| Stat | Range | Notes |
|---|---|---|
| HP | 45–75 | before co-op HP ×; no bubble on itself |
| Move speed | 2.8–3.4 u/s | keeps up with packs |
| Radius | 0.5 u | |
| Armor | 0 | |
| Threat cost | 5–7 (kept; target count cut instead, see above) | plus the pack it escorts; difficulty-designer sets the final value |

| Attack | Wind-up | Danger shape | Damage | Recovery | Counterplay |
|---|---|---|---|---|---|
| none | — | — | — | — | focus it first (aimed long shots over the pack); Overload strips; corrode/burn still stack under bubbles |

## Tags
None. **No `effect:support`** on enemies (it's player-side only and scales with Support power). An elite adds `enemy:elite` + one `elite-trait/<id>`. Data: applies `status/shield` (`interactions.md` §4.5); Overload strips it via `verb/strip-shield`. No attack entries.

## Wave role
- Biome 1 Survive: from **W4**, always with an escort pack of ≥ 4 enemies (proposal for difficulty-designer). Pairs with Brutes, Guards, Lunger packs.
- `maxAlive` (proposal): **2 / 2 / 3 / 3** for 1–4P. Bubbled enemies count toward the alive cap like any live enemy (`difficulty.md` G23).

## Readability
- Mid class (1.1×), tall and thin: a stalking pylon with a dish crown and a hostile-red emitter. Odd silhouette, so it's easy to find.
- Bubbles: smooth fresnel (not hexes, which mean Cryo); tethers pale white-blue. Audio: a steady hum, a chime when a bubble forms, a glassy crack when one breaks (a success cue).

## Co-op scaling
HP × 1.0 / 1.1 / 1.2 / 1.3; shield HP follows its targets' scaled max HP. With 2–4P, one player diving the projector while the others hold the pack is the intended co-op play.

## Statuses
Freeze or stun on the projector: no new bubbles while it lasts (existing ones stay). Knockback full; pulling it away from its pack (> 8 u for 60 f) drops the bubbles.

## Elite traits
Armored ✓ (0 → 8 armor = 35%) · hasted ✓ (≈ 3 → 4.2 u/s) · explosive ✓ (all allowed; armored is the worst, see below). Elite HP ×2.25 (range 2.0–2.5), threat cost ×3 (`difficulty.md` G23).

## Worst case
**Two projectors + armored elite Brute + Guards vs a Cryo Failure team** with no native Thermal (no Overload, no Thermal shock) and no Toxic (no corrode). Guards: 4 targets per projector (8 total), no regen, the 300 f lockout, the max-80 cap, no stacking, the armor cap 15, and the projector is fragile and has no attack. Statuses and marks still apply through bubbles.

## Open / TBD
- TBD (systems, §4.5): HP% checks (low-HP, execute) ignore the shield (proposal).
- Smallest test: 1 player, 1 projector + 1 Brute + 10 Crawlers; Railgun vs SMG vs a Thermal + Shock pair; log time to kill the projector and shield damage absorbed.

## Review notes

### 2026-11-03 balance-analyst (M1 batch check)
- **Adjust (underpriced):** 60 HP plus bubbles at 40% max HP on 6 targets (cap 80) add ≈100–200 EHP to a mixed pack. That's ≈25–35 EHP per threat. Proposed **threat 7–9, or 4 targets at start (3–5)**.
- Low-damage builds aren't punished extra: the bubble is a flat pool after armor, not per-hit reduction. Not an unbounded stack.
- Worst case (armored elite Brute + bubble, no shred) ≈1,200 raw EHP at 1P: 12 s vs 4×T1, 50 s vs a lone SMG. Acceptable at W4+ with T2 weapons; watch solo. Full Overload strip: plausible. (report: `docs/balance/2026-11-03-m1-slice-sanity.md`)

### 2026-11-03 systems-designer (registration, `interactions.md` §2, §4.5, §9)
- **Registration: the bubble is `status/shield`** (non-element status, kind `absorb`). Your rules table is adopted as written, with one change: it absorbs at **step 8, after the min-1 clamp** (not 6.5), so the clamp never pushes 1 damage through a full bubble. Armor and vulnerability (marks) apply first.
- Overload collapsing all bubbles when it hits the projector: **accepted**. Bosses' own shields: §5.8.
- **No `effect:support`** on enemies (player-side only). Tags stay none.

### 2026-11-03 qa-lead (M1 batch check)
- Edge: statuses through a full bubble; min-1 clamp (TP-m1-86, 97).
- Co-op: C4.
- Tools: `shield`.

**Revision 2026-11-04:** targets 4–8 (6 start) → 3–5 (4 start), threat cost kept at 5–7 (reason in the rules section: readability, keeps its job, budget fit); two projectors now cover 8. Shield is `status/shield` absorbing at step 8 after the clamp (was 6.5); Overload on the projector collapsing its bubbles is accepted; no `effect:support`; per-type cap counts alive enemies; elite HP ×2.0–2.5 pending G23. Still open: HP% checks vs shield (systems).
**Revision 2026-11-04 (gaps):** applied QA gap decision G23: `maxAlive` name, bubbled enemies count toward the alive cap; elite HP ×2.25, ×3 threat.
