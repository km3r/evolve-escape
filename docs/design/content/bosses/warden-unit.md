# Boss: Warden Unit

Status: Approved (user, 2026-11-07); **revision Proposed 2026-11-13** (playtest F05; C1): wall-slam Jammed window, Overdrive at 35% with armor 0, 1 pod solo; **Pattern form (N1) Approved (user, 2026-12-04)** · Owner: level-boss-designer · Last updated: 2026-12-04

Biome 1 mini-boss, a fixed slot right after W3 (`levels-and-bosses.md`, Q-037). Units: 1 u = 1 m, frames at 60 fps (`combat-and-controls.md`). Numbers here are ranges; data holds the values (ADR-0003). Damage values are combat-designer's to tune; this spec gives only tiers: **light** 6–10, **medium** 12–18, **heavy** 20–30 (for scale, a Guard round is 6 and a Brute sweep is 25).

## Fantasy and purpose
A riot-control mech that walks out of the yard gate to put you back in your cell. It is a **pattern** boss with no co-op mechanic. **Its job in the run is to teach the dash.** Each attack teaches one dash lesson that the Lockdown AI tests later:

| Attack | Dash lesson | Used again by the Lockdown AI |
|---|---|---|
| Sweep beam | dash **across** a line (toward the side it has already passed) | Sweep laser |
| Ram charge | dash or step **sideways** out of a lane; bait it into walls | — |
| Shock ring | dash **through** a ring instead of running from it | Purge ring |
| Sentry deploy | priority targets: kill turrets or move out of their arc | Turret deploy |

It also introduces the **Sentry** to the biome as "the Warden's turrets" (`sentry.md` has Sentries from W3 onward).

## Arena: Exercise yard (`arena/warden-yard`)
36 × 24 u (x ±18, y ±12), inside F (46 × 33; playable ≤ 41 × 26). **Fixed arena-fit camera** for the whole fight (boss rule), so every telegraph is on screen.
```
+-----------------G-----------------+   G = gate (spawn vent, inside F)
|                                   |   P = pillar, 2x2, cover (blocks shots and beams
|       P                   P       |       both ways), breakable by the ram charge
|                                   |   W = Warden start (walks in from the north gate)
G                 W                 G
|                                   |
|       P                   P       |
|                                   |
+-----------------G-----------------+
```
- **Pillars** at (±8, ±5), 2 × 2, `cover`. Their HP is high (assumption: 600–1,000, so players rarely break them by accident). **A ram charge that hits a pillar breaks it** and stops there. The yard loses cover as the fight goes on, and **players choose which pillars go** by where they stand when the Warden targets them.
- **Gates** at (0, ±12) and (±18, 0) are the add spawns (30 f spawn marker, ≥ 8 u from players, `difficulty.md` G23).
- No floor hazards. One feature (breakable cover) keeps the test matrix small.

**Pathing and safe corners**
| Spot | Risk | Covered by |
|---|---|---|
| Behind a pillar | blocks the sweep, so it could be a turtle spot | if the target has no line of sight, the Warden **charges** instead (and breaks the pillar). Hiding works once per pillar |
| Yard corners (±18, ±12) | out of sweep reach (12 u) when the Warden is central | the Warden walks toward its target; a charge into a corner wall is allowed (it's the long punish, see below), and from phase 2 a Shock ring fires at the impact point next to you. Gates on every side bring adds |
| Gate mouths | Crawler pile-ups | the 8 u spawn distance moves spawns to another gate; unreachable-enemy recycle (`levels-and-bosses.md`) |
| Broken pillar rubble | none: a broken pillar leaves flat floor (no rubble collision) | flow field rebuilds when a pillar breaks (one cell block, cheap) |

## Phases
HP clamps at each threshold (overflow damage is lost), then the **breather**: 120 f (~2 s), the Warden is shielded, no new adds, alive adds keep acting. Cue: klaxon sting, yard lights shift (white → amber → red), PA voice line.

| Phase | HP | Teaches | Tests | Twist | Transition cue |
|---|---|---|---|---|---|
| 1 Teach | 100–65% | Sweep (180°), single Charge, one Sentry deploy at phase start; **a charge baited into a wall Jams it** | the three readings, one at a time, with long gaps | — | "Warden Unit online. Return to your cells." |
| 2 Test | 65–35% | Shock ring after every charge (at the impact point) | Sweep widens to 270°; deploy again on entry; Guards from the gates | the ring reaches a player beside the lane ~40 f after impact, but the dash cooldown is 90 f, so you can't dash both: **walk the charge, dash the ring** | klaxon ×2, amber, "Non-compliance logged." |
| 3 Twist | **35–0%** (was 30) | **Overdrive**: armor plates blow off (**armor 0**, was 2) | Charges come in **chains of 3** (2–3: difficulty sweep E3); Twin sweep replaces Sweep; Crawler streams from the gates | it's faster and meaner but **softer** (no armor), so pushing damage is the answer | red lights, plates fly off, "Lethal force authorized." |

Target length: the wave runs **55–80 s** (target ~70 s, `difficulty.md` budget), including ~5 s intro, **for a human-strength team** (C1), not the bots.

**Shortening the fight for a human without cutting HP (Proposed 2026-11-13, F05: "more than a minute"; reached phase 3 only).** A human loses uptime to dodging and chasing; the fix is to make the dash lesson pay out in damage, not to shrink the boss:
| Change | Why | Effect (estimate, human) |
|---|---|---|
| **Jammed** after a wall slam: recovery 60 → **90 f** and **+50% damage taken** for those 90 f | "bait it into the wall" becomes the fight's main punish; melee and autos get a still target | +8–12% average damage (a wall slam every ~8–10 s) |
| Overdrive at **35%** (was 30%) with **armor 0** (was 2) | more of the HP sits in the soft phase, the story's "plates blow off" made literal | ~5% less effective HP (armor 6 = −29%, 2 = −12%, 0 = none) |
| Sentry pods at A = 1: **1** (was 2) | a solo human spent ~8–10 s per deploy on two Sentries while dodging | ~5 s per fight at 1P |
Together ~15–20% shorter at the same HP. That doesn't close the bot-to-human gap alone; base HP is retuned by difficulty-designer after this lands (review note in `difficulty.md`).

## Limits (decided, Q-094; values in data)
| Limit | Value | What happens |
|---|---|---|
| Soft | **100 s** (`m3-wave-types.md`) | the shared add ramp only. **No enrage** (digest C7); rewards never shrink (Q-091) |
| **Hard** | **~150 s** | **the Warden withdraws**: on the limit tick it turns untargetable, fires its jump jets and leaves through the north gate (voice: "Recall order received."); adds despawn (wave-end order). The wave **fails**, the run continues |

- **Clock:** the wave clock includes the intro and keeps running through the 120 f breathers; a limit on a threshold tick fails the wave (a threshold clamp isn't the objective, qa G05). If the Warden dies on the limit tick, it's a clear (same-tick order, `core-loop.md`).
- **Cost** (Q-092): lost: the mini-boss clear reward (what it pays is TBD: systems-designer, qa G04). Kept: XP and currency earned, the floor pull-in, the break and its shop (Q-093).
- The withdraw never adds time: it plays under the 1.5 s "WAVE FAILED" banner.

## Attacks
All wind-ups ≥ 24 f at every difficulty (lint). Danger shapes are ground decals in enemy hue with hazard-stripe edges, on the top layer (`levels-and-bosses.md` layer order). The Warden is never interrupted (§5.8).

| Attack | Phase | Wind-up @60 | Danger shape | Counterplay | Audio cue |
|---|---|---|---|---|---|
| **Sweep beam** | 1–2 | **40 f** | sector r 12 from the Warden: 180° (P1) / 270° (P2), centred on the target; bright start edge + direction arrow. Beam 0.6 u wide rotates over 72 f (P1) / 90 f (P2) | move beyond 12 u, put a pillar between you, or **dash across the beam** toward the swept side (passing the beam takes ~5 f at 6 u from the pivot; i-frames are 8). Dashing *along* it fails | capacitor whine rising, a baton "clack" when rotation starts |
| **Overheat** (after each Sweep; kept, Q-095) | 1–3 | — | heat vents glow on its back; the body takes **+25% damage for 60 f** | the punish window for burst and charged aimed shots | steam hiss, cooling ticks |
| **Ram charge** | 1–3 | **45 f** | lane 2.4 u wide from the Warden to the first wall or pillar (≤ 26 u), arrow; a lock marker under the target player | step or dash sideways out of the lane (walking 6 u/s clears 2.4 u in the wind-up). **Bait it**: into a wall = **Jammed** (90 f recovery, +50% damage taken: the big punish); into a pillar = the pillar breaks, 40 f recovery, no Jam; max distance with no impact = 30 f | three accelerating lock-on chirps on the target, then a hydraulic hiss on "go" |
| **Jammed** (after a wall slam; Proposed 2026-11-13) | 1–3 | — | no danger shape (a state, not an attack): the ram arm sticks in the wall and the head sparks, a "stuck" pose readable by silhouette; self-status in the vulnerability pool (cap +60%), like Overheat | unload: charged aimed shots, melee, everything | metal crunch, then a grinding motor trying to pull free |
| **Chained charge** | 3 | **30 f** per re-aim (charge 2 and 3) | the next lane is drawn from where the last one stopped, at the start of its re-aim | same as the charge; the chain's last impact is followed by a Shock ring | one chirp per re-aim, pitch rising |
| **Shock ring** | 2–3 | **36 f**, starting on the charge's impact frame (it runs alongside the Warden's recovery) | circle at the charge's stop point: thin inner pulse + max-radius outline r 10. The ring is 1 u thick and expands from r 1.5 to 10 at 9 u/s (~63 f) | **dash through the ring** as it reaches you, or be > 10 u away | crackle building on the baton, a heavy thud on release |
| **Sentry deploy** | 1 (start), 2 (entry) | **45 f** | landing rings r 1.2 at each pod point (≥ 4 u from players, not on pillars or gates); pod impact inside the ring | leave the ring; then the Sentry rises (60 f, harmless) and spins up (30 f, `sentry.md`): kill it while it rises, or out-turn its fan | mortar thunk per pod, falling whistle |
| **Twin sweep** | 3 | **48 f** | two opposite beams, r 12; the decal shows both start edges and arrows; each turns 180° over 90 f, so every bearing is swept exactly once | as Sweep: one dash across, or a pillar if any are left | two whines at different pitches |

**Attack data fields** (`enemies.md`):
| Attack | `form` | `damageKind` | `targeted` | `heavy` | Damage tier |
|---|---|---|---|---|---|
| Sweep beam / Twin sweep | beam | hit (multi-frame; each sweep hits a player at most once) | yes | yes (recovery = the 60 f Overheat) | medium |
| Ram charge (each link) | strike | hit (multi-frame body) | yes | yes (30 / 40 / 90 f recovery: miss / pillar / wall + Jammed) | heavy |
| Shock ring | area | hit (one instance per player) | no | no | medium |
| Pod impact | area | hit | no | no | light |
| Contact (walking) | contact | hit | yes | no | light |

**Cadence (proposal):** one attack in flight at a time. ≥ 45 f from the end of one attack's active frames to the next wind-up (P3: ≥ 30 f). Choice: if the target has no line of sight → Charge; else if within 12 u → Sweep; else → Charge. Never the same attack 3 times in a row. Walk speed 2.5 u/s (slower than players). Charge speed 16 u/s: it's an attack parameter, **not movement**, so chill and Frosted don't change it (the lane stays learnable).

## Adds
Light, from the gates, out of the wave's budget: **TBD (difficulty)** (budget, per-type caps, timing; `docs/design/content/waves/m3-wave-types.md`).
| Phase | Adds |
|---|---|
| 1 | Sentry deploy (1 pod at A = 1, was 2), a trickle of Crawlers |
| 2 | Sentry deploy on entry, Guards, Crawlers |
| 3 | Crawler streams (fodder for auto builds, contact pressure during the chains); no new deploys |

Sentries deploy only up to the Sentry `maxAlive` (2 / 3 / 3 / 4). All adds despawn when the Warden dies (wave end, `core-loop.md`).

## Resist notes
Mini-bosses follow `interactions.md` §5.8 (and §4.4) exactly; nothing is restated or tuned here. What it means for this fight:
- Frosted slows its walk between attacks, never the charge or any wind-up.
- No knockback, pull or stun moves it or breaks a telegraph, so the patterns stay learnable.
- **Armor:** 5–8 (6 start) in phases 1–2, **0 in phase 3** (was 0–3, start 2; revised 2026-11-13). Armor shred (corrode, Thermal shock) has its job in phases 1–2.
- Shield projectors never bubble it (`enemies.md`).

## Co-op mechanics
None. The Warden is a pattern fight. Its count-based pieces scale the number of things by active players A, not just HP (Q-097): Sentry pods per deploy and chain targets. It uses A for **targeting**:
- Each attack picks a target among active players by the normal targeting score (Threat applies). With A ≥ 2 it never picks the same player for two charges in a row.
- A Chained charge targets min(A, 3) different players in turn; at A = 1 all three go after you.
- An out player is never a target; an attack already winding up on them finishes on its locked lane (`enemies.md` interrupt rule).

## Scaling 1/2/3/4 players
Numbers use the run's player count N; mechanics use active players A.

| | 1 | 2 | 3 | 4 | Basis |
|---|---|---|---|---|---|
| Warden HP × | 1.0 | 1.7 | 2.3 | 2.9 | N (`difficulty.md`) |
| Base HP (1P, Normal) | 3,500–5,500 (~4,500) | | | | assumes ~110–140 single-target DPS per player at W3 end and ~45–55 s of uptime (balance confirms) |
| Pods per deploy | **1** (was 2) | 2 | 3 | 3 | **A** at deploy time (was N), capped by Sentry `maxAlive` (by N) |
| Jammed (wall slam) | +50%, 90 f | same | same | same | flat (with A ≥ 2 the Warden never charges the same player twice in a row, so baiting rotates) |
| Add budget | TBD (difficulty) | | | | N |
| Soft / hard limit | 100 / ~150 s | same | same | same | flat |
| Attack cadence, wind-ups, shapes | same | same | same | same | patterns stay learnable |
| Chain targets | 1 player ×3 | 2 players | 3 players | 3 of 4 | min(A, 3) |
| Camera | fixed arena-fit at every count | | | | |

## Build checks
**Checks: dodging (dash timing and reading lanes).** Secondary: target priority (turrets).
| Build | Problem | Way through |
|---|---|---|
| Low mobility (Bulwark, slow builds) | no extra dashes | every attack can be walked out of in its wind-up (lane 2.4 u, sweep reach 12 u); pillars block the beams; Threat DR soaks the targeted hits |
| Low single-target damage (wide auto AoE) | one big target | the Warden is big (r 1.6), so AoE and pierce hit it; Overheat (+25%) and phase 3 armor drop; adds keep autos fed |
| Melee / short range (Bone Saw, Cattle Prod) | must stand close | Overheat and Jammed (90 f, +50%) are close-range punish windows; bait charges into walls |
| Pure aimed | turrets and Crawlers pull attention | aimed shots kill Sentries while they rise; fallback fire handles the Crawlers |
| DoT / Cryo | no freeze | DoT ticks normally; Frosted enables Shatter (§5.8) |

**Aimed-weapon moments:** time charged shots (Railgun) into the 60 f Overheat and the 90 f Jammed window; snipe Sentry pods while they rise. **Auto jobs:** Sentries, gate adds, Crawler streams in phase 3.

## Expected failure modes
- **Dash spam** dodges everything. Guard: the 90 f dash cooldown vs. phase 2's charge → ring combo (one of the two must be walked) and phase 3 chains.
- **Dying at the pivot:** near the Warden the beam crosses you slowly, so a dash *along* it fails. Intended lesson; check that the decal arrow makes "dash across" obvious (playtest).
- **Corner pin:** a charge into a corner wall, then the ring at the impact point, then Crawlers. A player who walked out of the lane still has the dash for the ring; one who dashed the charge has nothing left. Intended lesson, but test at 4P with Crawler streams; if it kills too often, push the ring wind-up to 45 f in data.
- **All pillars gone in phase 1:** players hide too early. Accepted (their choice), but if playtests show it every time, give pillars back between phases (TBD).
- **4P bullet density:** 3 Sentries + Guards + beams. Guard: the Sentry cap and one Warden attack at a time; art's squint test.
- **Bots** stuck hiding behind pillars or failing to dash across beams; bot behaviour must dash perpendicular to the beam.
- **Long fight for weak teams:** capped by the ~150 s hard limit (withdraw). Check: < 2% of Warden fights hit it (bot sim, **human-strength** setting, C1).
- **Jammed is too generous** (wall-hugging bait loops): the Warden charges only when the target has no line of sight or is > 12 u away, so a player can't force charges at will. If bot logs show > 50% of damage inside Jammed windows, drop it to +35%.
- **Corner Jam + ring:** a wall slam next to a cornered player still fires the Shock ring (P2+); the Jam rewards whoever is *not* pinned. Accepted.

## Smallest prototype
Grey-box yard (36 × 24, 4 breakable pillars), the Warden with Sweep, Charge and Shock ring only (no deploy, no adds), fixed camera, the hard-limit withdraw. 1 human + 1 bot. Log per attack: hits taken, dash used (yes/no, direction vs. the beam), pillars broken per phase. Test the three wind-ups at 30 / 36 / 45 f to find where the dash reads. Then add Sentry deploy and run bots at 1P and 4P to confirm the fight ends in 55–80 s at the HP range above.

## Decisions (user, 2026-11-06)
- **Q-094:** hard limit ~150 s; the Warden withdraws, the wave fails, the run continues (see Limits).
- **Q-095 (ii):** the Overheat window stays (+25% damage taken for 60 f after each sweep).
- **Q-097:** pods per deploy and chain targets follow A.
- Open: what a mini-boss clear pays (systems, qa G04).

## Needs registration (for systems-designer; `interactions.md`)
- **Boss attack pieces, steps and verbs** (plug-ins by ID, ADR-0004 §8; the Lockdown AI reuses them): `piece/sweep-beam` (rotating beam, sector decal, one hit per player per sweep, blocked by `cover`), `piece/ram-charge` (lane decal, impact → recovery by what it hit: outcomes `wall` / `cover` / `none`), `telegraph` strike `ring` (ring decal, one hit per player), `verb/spawn-enemy` (landing decals, spawns an enemy ID at each point).
- **Jammed** (2026-11-13): boss self-status `status/jammed` (+X% damage taken for the wall recovery), applied when a charge (or a chain's **last** link) stops on a wall, not on a pillar or a miss; joins the vulnerability pool with Overheat, mark and Brittle.
- **Charge breaks cover:** a `breaksCover` flag on an attack; the broken cell becomes floor and the flow field rebuilds.
- **Overheat:** a boss self-status `status/overheated` (+X% damage taken, fixed duration; not a player-applied status, so not a stun or freeze under §5.8). Proposal (qa G06): it joins the vulnerability pool (cap +60%) with mark and Brittle; systems confirms.
- **Boss withdraw at the hard limit** (shared with the Lockdown AI): the boss turns untargetable on the limit tick, the wave fails, the boss reward is skipped.
- **Phase armor change:** a phase may set boss armor (stacks with shred as normal, floor 0).
- **Charge speed is not movement:** an attack's travel speed ignores the enemy move-speed pool (chill, Frosted, haste).
- **Boss framework rules:** HP clamps at phase thresholds (overflow lost); 120 f breather (shielded, no new adds, alive adds act); fixed arena-fit camera for boss waves; attack scheduler with one attack in flight and a minimum gap.

## Pattern form (N1)
Status: **Approved** (user, 2026-12-04) · Last updated: 2026-12-04 · For N1 Issue 8 (the Warden spike: same bot clear rate, kill time ±5%, ≤ 2 new verbs, same screenshots).

The Warden **as the code plays it today** (`WardenBehaviour.cs`, `enemies/warden-unit.json`, `waves/warden-unit.json`), in the ADR-0004 §8 names (the one ID list, frozen 2026-12-04; `levels-and-bosses.md` "Boss pattern vocabulary (N1)" uses the same names). Where today's code differs from the body above, the pattern follows the code (Q-176 (b); see Spec vs code). P1–P3 = code phase index 0–2. Values: "(data)" = set in the JSON today; the rest are C# defaults that move into the pattern file unchanged. Names in the "Values (today)" column are today's C# parameter names.

**Framework (stays as is):** hp 2400 (data), `hpByPlayers` 1 / 1.8 / 2.6 / 3.3 (N), phases `fromHp` 1.0 / 0.65 / 0.35 with armor 5 / 5 / 0 (data), breather 120 f, walk 2.5 u/s, radius 1.6, contact 8; wave soft 100 s / hard 150 s (withdraw); spawns at socket `boss-start`.

**Scheduler**
| Field | Today | Data |
|---|---|---|
| `pick` | `priority`: **Sweep** if the nearest up player is in clear shot and within the sweep radius, else **Charge** | new |
| `maxStreak` | 2; a 3rd pick of the same attack flips to the other **regardless of its `if`** (so it can sweep a target that is out of reach or behind a pillar) | 2 |
| `gapFrames` by phase | 45 / 45 / 30 f after recovery ends | today's `gapTicks` |
| `usesAttackToken` | yes for Sweep and Charge (on screen + a free token); the deploy (`onEnter`) never takes one | new flag |
| `idle` | `"behaviour/chase"` (flow field) during the gap and while it can't start; it holds still in every wind-up, active and recovery frame (`wait` with `move: hold`) | new |
| `onEnter` | P1 (fight start) and P2 (after the breather): Sentry deploy (fragment `deploy`, by `ref`), once per phase, before any attack | today's `deployPhases` [0, 1] |

**Attacks**
| Attack | Phases | Telegraph (shape, wind-up) | Do | After | Values (today) |
|---|---|---|---|---|---|
| **Sweep** | P1–P2 | `arc` r 12, half-angle 90° / 135°, centred on the target, plus the beam `line` 0.6 wide at the start edge; 40 f | `piece/sweep-beam` (`aim: target`) from (aim − half) through 2 × half over 72 / 90 f; hit 18, targeted, once per player; **not blocked by pillars** | `verb/set-channel` `channel/vuln` +25% and `channel/jammed` 1, both for 60 f (Overheat; `channel/jammed` here is the as-coded quirk, kept for the port), then `wait` 60 f `move: hold` | `sweepWindup` 40, `sweepRadius` 12, `sweepHalfDegrees` [90, 135, 90], `sweepTicks` [72, 90, 90], `sweepWidth` 0.6, `sweepDamage` 18, `overheatBonus` 0.25, `overheatTicks` 60 |
| **Twin sweep** | P3 | `arc` full circle plus 2 opposite beams; 40 f | as Sweep, `piece/sweep-beam` `beams` 2 at 180° (`beams` `byPhase` [1, 1, 2]), each turns 180° over 90 f (2 telegraphs, each hits once) | Overheat, as Sweep | `twinFromPhase` 2 |
| **Charge** | P1–P2 one link; P3 chain | `line` 2.4 wide from the body to the first shot-blocking wall or pillar (≤ 26 − body radius); 45 f, chain re-aim 30 f (`chainWindupFrames`) | `piece/ram-charge` (`links` `byPhase` [1, 1, 2]; targets `target/not-last`, `target/spread`): 16 u/s (ignores slows), body reach = radius + width/2, hit 28 once per player per link; at the stop, a probe at radius + 0.6 ahead (r 0.7) breaks cover | **last link only** (`on` = the last link's outcome): `wall` (lane < max − 0.1, no cover broken) → `verb/set-channel` `channel/vuln` +50% and `channel/jammed` 1 for 90 f (Jammed), `wait` 90 f; `cover` → `wait` 40 f; `none` → `wait` 30 f (all `move: hold`). Mid-chain links: no recovery, straight into the next 30 f re-aim | `chargeWindup` 45, `chainWindup` 30, `chargeSpeed` 16, `chargeWidth` 2.4, `chargeMax` 26, `chargeDamage` 28, `wallRecovery` 90 (data), `pillarRecovery` 40, `missRecovery` 30, `jamBonus` 0.5 (data), `chainFromPhase` 2, `chainLength` **2** (data) |
| **Shock ring** | P2–P3 (`if: { phaseAtLeast: 1 }`; fragment `shock-ring`, by `ref` in every `on` branch), on the last link's stop tick | `circle` r 10 at the stop point, ring shown from r 1.5; 36 f, runs inside the recovery | `telegraph` strike `ring` (`async`), band ±0.5 u, 1.5 → 10 at 9 u/s (~57 f); hit 16 once per player | the recovery lasts until the ring is done (an attack ends when its `async` strike has finished) | `ringFromPhase` 1, `ringWindup` 36, `ringStart` 1.5, `ringMax` 10, `ringSpeed` 9, `ringDamage` 16 |
| **Sentry deploy** | `onEnter` P1, P2 | a spawn marker per pod; 45 f | `verb/spawn-enemy` `enemy/sentry` × `pods` (`byUp`) at `free-point` ≥ 4 u from players; **no `impact`** (no impact hit) | `wait` 45 f `move: hold`, then the gap | `deployWindup` 45, `pods` [1, 2, 3, 3] (data), `deployEnemy` (data); min distance 4 (hard-coded → new param) |

**Targeting and 1–4P (A = players up at the moment of the pick)**
| | A = 1 | A = 2 | A = 3 | A = 4 |
|---|---|---|---|---|
| Sweep target (`target/nearest`) | nearest | nearest | nearest | nearest |
| Charge target (`target/not-last`) | you | not the last charged player | same | same |
| Chain, 2 links (`target/spread`) | you ×2 | both players | 2 different players | 2 different players |
| Pods (`byUp`) | 1 | 2 | 3 | 3 |
Chain rule (`target/spread`): each link takes the nearest up player not yet hit in this chain; once all have been, a new round that excludes only the last one. So a chain covers min(A, links) players. Everything else is flat; HP follows N (`hpByPlayers`, a `byRun` value).

**Channels and rig:** `channel/vuln` (Overheat and Jammed share it today: one damage-taken pool), `channel/jammed` (the rig's lean; **port, Q-176 (b):** also set during Overheat, as coded, so the jammed lean still plays after a sweep; splitting it is a later change), `channel/phase`, `channel/breather` (both set by the runner, read-only); walk from velocity. Telegraphs carry the attack ID so the rig poses by ID (`ram`, `beam`, `baton`) instead of `MechDef.Poses` matching on shape and width. The rig's node names stay `leg_0`, `leg_1`, `arm_ram`, `arm_baton`.

**Arena features used:** 4 breakable pillars, 4 gate sockets, `boss-start` (list: `levels-and-bosses.md` "Arena features and layouts for Issue 6").

**Behaviour pieces, strikes and targets** (ADR-0004 §8 IDs)
| Kind | ID | Typed params | Contract test checks |
|---|---|---|---|
| Piece | `piece/ram-charge` (outcomes `wall` / `cover` / `none`; `on` = the last link's outcome) | `target`, `windupFrames`, `chainWindupFrames`, `links`, `speed`, `width`, `maxLength`, `damage`, `breaksCover`, probe offset and radius | lane = ray to the first shot-blocking wall; speed ignores the slow pool; each player hit once per link; outcome on three fixtures (open floor, wall, pillar); a broken cell becomes floor and the flow field rebuilds |
| Piece | `piece/sweep-beam` | `aim`, `windupFrames`, `radius`, `width`, `damage`, `halfDegrees`, `frames`, `beams` | no hit before impact; hits each player once per beam; wind-up ≥ 24 f after difficulty scaling |
| Step | `telegraph` strike `ring` | `start`, `speed`, `max`, `band`, `damage` | no hit before impact; hits only the band; wind-up ≥ 24 f after difficulty scaling |
| Targets | `target/not-last`, `target/spread` | none | scripted A = 1–4 runs: never the same slot twice in a row at A ≥ 2; a chain covers min(A, links) slots; out players skipped; A = 1 always the same player |

Count: all of these are in the ADR-0004 §8 baseline (frozen 2026-12-04), which spike check 3 counts from. Phase `onEnter`, the `on` branches and the `maxStreak` flip are format features covered by the pattern runner's tests.

**Spec vs code.** Q-176 (b), decided 2026-12-04: **the port keeps every difference below as coded** (so the ±5% spike comparison stays valid). Each fix to spec is a **later change of its own**, with goldens updated on purpose and the 1–4P bot sweep. Marked (Q-176) = one of the five listed there.
- (Q-176) Beams pass through pillars (body: pillars block beams). Pillars only steer the choice toward Charge.
- (Q-176) Pods land with no impact hit: no `impact` on `verb/spawn-enemy` (body: light hit).
- Chain length is 2 in data (body: 3).
- The ring expands in ~57 f (body: ~63 f).
- The `maxStreak` flip can fire a Sweep that can't reach, or a Charge at a target in sweep range.
- (Q-176) The jammed lean also shows during Overheat: for the port, `channel/jammed` is also set during Overheat, as coded (today one `vuln` field drives both). Splitting it is a later change.
- Hard-coded today: free-point distance 4, charge probe 0.6 / 0.7, wall tolerance 0.1, ring band 0.5. They become params with the same values.

**Parity checklist (Issue 8)**
- Draw from the same RNG stream in the same order: the enemy-AI stream, one free point per pod.
- Wind-ups scale through the same difficulty path.
- On a threshold, the attack in flight is interrupted: idle, with a gap of at least 30 f.
- Behaviours are skipped during the breather.
- Hit-once keys are per telegraph, so twin beams are 2 telegraphs.
- The deploy runs before the attack-token check.

## On the ladder (Q-239, built 2026-12-30)
- Every step: **Shows its move first:** health waits at a phase's end until its main move (the charge) has been played once; the move comes at once then, at most 8 s.
- **From Normal, longer chains:** two charges in phase 2, three in phase 3 (45 f, then 30 f each). Walk the first lanes, keep the dash for the last.
- **From Ascension 2, the live fence:** from phase 2 the outer 2.5 u of the yard is electric (120 f warning, all of it in the breather). 31 × 19 u stays safe. It hurts players only.

## Review notes

### 2026-12-04 level-boss-designer: Pattern form terms now follow ADR-0004 §8 (QA G01); rename only, no behaviour, number or decision changes; Spec vs code says the port keeps the quirks (Q-176 (b))

### 2026-11-06 game-director (M3 specs digest: `docs/reviews/2026-11-06-m3-specs-digest.md`): **Approve**
- Open questions 1 and 2 → Q-094 (mini-boss hard limit, rec (b)) and Q-095 (ii) (Overheat, rec keep).
- Soft limit for this fight = the shared add ramp; no enrage (digest C7).

### 2026-11-06 qa-lead (M3 QA plan, `docs/qa/test-plans/m3-run-structure.md`)
- **G05:** with Q-094 (a), say that the wave clock keeps running through the 120 f breathers, and that a limit on the threshold tick fails the wave (a threshold clamp isn't an objective). TP-M3-83.
- **G06:** Overheat (+25% damage taken) needs a `status/overheated` row in `interactions.md` §11, saying whether it joins the vulnerability pool (cap +60%) with mark + Brittle. Proposal: it joins the pool. TP-M3-94, charter C6.
- **G04:** the hard-limit row says "no mini-boss reward", but no doc says what clearing the Warden pays.

### 2026-11-13 level-boss-designer: playtest revision (F05; C1) — **Proposed**
- Structure, not HP: **Jammed** after a wall slam (recovery 60 → 90 f, +50% damage taken, vulnerability pool); Overdrive at 35% (was 30%) with armor 0 (was 2); 1 Sentry pod at A = 1 (was 2). Estimated −15–20% fight length at the same HP for a human. Needs a `status/jammed` row in `interactions.md` §11 (systems), same pool as `status/overheated`.
- Base HP stays with difficulty-designer (C1 retune against a human-strength baseline; note in `difficulty.md`).

### 2026-11-06 level-boss-designer: revised for Q-094, Q-095, Q-097
- Changed: new Limits section (soft 100 s add ramp only, no enrage, no reward shrink; **hard ~150 s → withdraw, wave failed, run continues**; clock runs through breathers, G05); Overheat marked kept; pods per deploy follow A (Q-097); `status/overheated` joins the vulnerability pool (G06 proposal); open questions replaced by a Decisions section. Still open: the clear reward (G04).
