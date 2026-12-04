# Enemy: Crawler

Status: Proposed · Owner: combat-designer · Last updated: 2026-11-04

Units: 1 u = 1 m; frames at 60 fps (`combat-and-controls.md`). Numbers are ranges; data holds the value (`game/content/base/enemies/crawler.json`: HP 20, speed 3, radius 0.4, contact 5, threat 1).

## Job
**Chaser: fill space.** The baseline body. It makes area damage, pierce and positioning matter, and it is fodder for spreads and reactions.

## Behavior
- Flow-field chase toward its target, with separation from other enemies. No attack except contact.
- Target rule: re-pick every 60 f and at once when the target goes out; score = distance ÷ Threat + crowding penalty. 1P: always you. 2–4P: crowding splits the swarm; a high-Threat player (Bulwark) pulls more of it.
- Contact damages a player whose body it overlaps. **Repeat delay is per Crawler, shared across players** (G12, `enemies.md`): after touching anyone it deals no contact damage to anyone for `contactCooldownSeconds` 0.5 s (30 f); one player per contact (first in slot order it overlaps). **Player-side grace:** after any contact hit, further contact hits on that player are ignored for `contactGraceFrames` 10 (6–12); ignored contacts don't consume the Crawler's delay.

| Attack | Wind-up @Normal | Danger shape | Damage (kind) | Recovery | Counterplay |
|---|---|---|---|---|---|
| Contact | — (low contact damage, `enemies.md`) | — | 4–6 (hit) | — | kite (half player speed), area damage, pierce; dash through (i-frames skip contact frames; still overlapping when they end → it hits then, G11) |

## Numbers (ranges)
| Stat | Range | Data now | Notes |
|---|---|---|---|
| HP | 16–24 | 20 | ≈1 s of a tier-1 Security SMG (24 DPS); before co-op HP × |
| Move speed | 2.5–3.5 u/s | 3 | ≤ 60% of player base speed, so walking always outpaces it |
| Radius | 0.4 u | 0.4 | |
| Contact damage | 4–6 | 5 | |
| Armor | 0 | — | |
| Threat cost | 1 | 1 | the budget unit |

## Tags
None (`tags: []`). An elite adds `enemy:elite` plus one trait ID from the `elite-traits` registry (`elite-trait/<id>`, not a tag). Enemy attacks carry data fields, not `delivery:` tags (`enemies.md`):

| Attack | `form` | `damageKind` | `targeted` |
|---|---|---|---|
| Contact | `contact` | `hit` | true |

## Wave role
- Biome 1 Survive: every wave. ~50–70% of the budget in W1–W2, ~30–50% by W5 (proposal; difficulty-designer owns composition).
- Pairs with Lungers (punish standing still in the swarm), Bloaters (hidden area denial) and Shield projectors (cheap bodies to bubble).
- `maxAlive`: none; only the global alive cap applies (proposal 120 / 160 / 200 / 240 for 1–4P, `difficulty.md` G23: at the cap spending pauses, no banking; spawns ≥ 8 u from every alive player).

## Readability
- Swarm class (0.6–0.7× player height). Low, wide, many-legged "escaped lab animal" with two hostile-red eye dots. It reads as a carpet, not as individuals.
- No telegraph. Audio: no per-unit cue; a crowd skitter bed that scales with count (audio-designer).

## Co-op scaling
| | 1P | 2P | 3P | 4P |
|---|---|---|---|---|
| HP × (`difficulty.md`) | 1.0 | 1.1 | 1.2 | 1.3 |
| Count | spawn budget × `playerMult` 1.0 / 1.4 / 1.75 / 2.1 | | | |
| Contact damage | unchanged | | | |

## Statuses
- Chill slows (enemy move-speed pool, `interactions.md` §5.1); freeze and stun stop movement **and contact damage** (§4.4, registered). Knockback, pull, throw: full; thrown Crawlers hurt enemies (`enemies.md`).
- **Frozen enemies don't block players** (registered, `interactions.md` §6; now a shared rule in `enemies.md`), so a Cryo build can't wall its own team in at the camera edge.
- Armor 0: corrode only adds its DoT. Ideal Shatter / Combust / Conduct fodder.

## Elite traits
Armored ✓ (0 → 8 armor = 35%; a speed bump) · hasted ✓ (3 → 4.2 u/s, under the 5.4 u/s pool cap) · explosive ✓ (the dangerous one in a swarm). Elite HP ×2.25 (range 2.0–2.5), threat cost ×3 (`difficulty.md` G23).

## Worst case
**4P at max zoom, 200+ Crawlers with hasted elites mixed in, pinning a player against the hard camera wall.** The wall stops the player but not the enemies, so a player can be boxed in; without a guard, 6–8 overlapping contacts would deal 60–80 DPS. Guards: the **10 f player-side contact grace** (≤ 1 contact hit per 10 f from all sources → ≤ 30 DPS pinned, G12), dash through (contact is a hit), Crawler speed ≤ 60% of the player's, frozen enemies don't block.

## Open / TBD
- Separation strength vs pinning `(tune in prototype)`.
- Alive cap final value (art squint test, `difficulty.md`).
- Smallest test: 4 bots, max zoom, 240 Crawlers, bots hug the wall; log contact damage per second and boxed-in time.

## Review notes

### 2026-11-03 balance-analyst (M1 batch check)
- **Plausible:** TTK 0.8 s (1P) / 1.1 s (4P) vs a T1 SMG; 0.2 s vs a 4×T1 loadout. At 20 HP per threat point it's a sound budget unit.
- **Risk:** contact 5 per 30 f per Crawler means 6–8 overlapping = 60–80 DPS when pinned. Support the player-side contact grace (≤1 contact hit per 10 f from all sources → ≤30 DPS).
- An armored elite Crawler (×2.5 HP, 40%) takes ≈3.5 s vs an SMG: fine. (report: `docs/balance/2026-11-03-m1-slice-sanity.md`)

### 2026-11-03 qa-lead (M1 batch check)
- Edge: wall pin, contact cap G12 (TP-m1-89).
- Co-op: 240 alive at 4P (TP-m1-73).
- Tools: `bot hug-wall`.

**Revision 2026-11-04:** attack data fields (`form: contact`, `hit`, targeted) replace tags; elite trait = `elite-trait/<id>` registry; freeze/stun stop contact and frozen-don't-block marked registered (shared rule now in `enemies.md`); armored example 0 → 8 (35%); elite HP ×2.0–2.5 pending G23. Still open: G12 contact delay and player-side cap (balance supports ≤ 1 contact hit per 10 f), G23 alive cap.
**Revision 2026-11-04 (gaps):** applied QA gap decisions G11, G12, G23: contact delay per Crawler shared across players + 10 f player-side grace; i-frames skip contact frames; `maxAlive` name, alive-cap rules; elite HP ×2.25, ×3 threat.
