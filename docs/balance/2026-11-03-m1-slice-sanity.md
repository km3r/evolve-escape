# Balance report: M1 slice sanity (12 weapons, 8 enemies, 4 characters, 3 elite traits)

Status: Proposed · Owner: balance-analyst · Last updated: 2026-11-03

Date: 2026-11-03 · Analyst: balance-analyst · Data source: Proposed specs in `docs/design/content/` + M0 data `game/content/base/` @ 096dca7 · Seed(s): none (closed-form model, no RNG)

## Summary
1. **Flat burn (M0 `statuses.json`: 4/s per stack, cap 5, shared refresh) can be the biggest damage source on a weapon.** Any Thermal source landing 1 hit per 0.6 s holds 20 DPS (0.83 of an SMG) on every enemy it touches. This inflates Incinerator, Flare fallback and Thermal fills. Fix: snapshot each stack from the hit that applied it.
2. **Freeze-lock is unbounded** (Cryo Failure fill on high-rate autos, or any 2+ Cryo sources): a single target stays frozen about 80% of the time solo and about 100% in co-op. This blocks M1 until a re-freeze lockout exists.
3. **The Spore Pod + Thermal Combust loop scales with crowd density** (N²) when the explosion hurts neighbours. A per-victim cap is needed.

## Assumptions
- Reference: T1 Security SMG = 24 paper DPS = 1.00. Crit ignored (5% × 1.5 affects every weapon equally).
- Aim hit efficiency *h*: 0.5 / 0.7 / 0.9 (low / median / high skill). Fallback = 0.45× rate.
- Burn as coded in the sim (`World.cs` ApplyStatus/DamageTick): a flat per-stack DPS scaled by the owner's damage stats, not by the weapon's tier. Chill, jolt and corrode have no data yet; their numbers here are proposals.
- Armor factor = 1 − a/(a+15). Enemy HP = range midpoints; 4P = ×1.3.
- "4×T1 loadout" ≈ 100 single-target DPS (assumption).
- Dash cooldown 90 f.

## Method
Closed-form eDPS: base × rate × crowd targets × *h* × uptime. TTK = EHP ÷ DPS. Freeze uptime = duration ÷ (duration + lockout + rebuild). Overclocked heat balance per dash cooldown. Combust crowd damage = 2/s × neighbours (density 1.2/u²) × explosion damage. Script: scratch only (stdlib Python). The numbers are reproducible from the formulas in this report.

## Batch verdicts
**Weapons (12).** Most land in plausible bands: SMG 1.00, Railgun 1.88× (fallback 0.84), Cryo Grenade 0.86× single and about 2.2× in packs, Cattle Prod 1.08×, Bone Saw 0.67× single and about 3× in a crowd, Drone 0.86×, Tesla 0.5× single and 1.5× vs 3, Mine Layer about 1× per wave. Outliers:
- **Incinerator** reaches about 12× an SMG vs a pack (pierce 5 × 10 pulses/s + 5 × 20 burn). Fallback is 1.54×.
- **Flare 15–18** reaches 2.2× aimed, 2.7× with the mark, and 1.45× on fallback: burn saturates even at fallback rate.
- **Acid Sprayer** is 1.46× single and 4.4× in a line.
- Count scalers (Tesla arcs, Bone Saw saws) push T4 above any curve.

Cones do need less than 1.9× paper.

**Enemies (8).** TTK vs a T1 SMG at 1P / 4P:
| Enemy | TTK (s) |
|---|---|
| Crawler | 0.8 / 1.1 |
| Guard | 1.4 / 1.8 |
| Lunger | 1.6 / 2.0 |
| Bloater | 2.1 / 2.7 |
| Projector | 2.5 / 3.2 |
| Sentry | 5.8 / 7.6 |
| Brute | 11.7 / 15.2 (2.8 vs a 4×T1 loadout) |

All plausible. Threat cost outliers:
- **Shield projector** is underpriced: it adds 100–200 EHP of bubbles for 5–7 threat.
- **Sniper drone** is pricey at 4–6 threat for 30 HP, though that pays for forcing movement.
- **Bloater** burst grace of 12 f is too short against DoT-staggered mass deaths.

**Characters + elites (7).** Baseline is a fine reference. Problems:
- **Bulwark's** −8 to −15% speed lets hasted elites (5.4 u/s cap) outrun it.
- Bulwark's armor +5 to +10 overshoots its 20–30% intent.
- **Overclocked's** dash shed of 10–20% lets 1–2 heat weapons hover at max bonus forever. Its drones-don't-heat proposal is an exploit.
- **Cryo Failure** is blocked until the freeze lockout exists.
- **Armored** with elite HP ×2–3 gives 3.3–5× EHP (an armored elite Brute takes 44 s vs an SMG). Narrow the elite HP range.

## Findings (most severe first)
| # | Severity | Finding | Evidence | Number or design problem? |
|---|---|---|---|---|
| 1 | Blocker | Freeze-lock: no post-freeze immunity for normal enemies | Cryo Failure SMG 2 stacks/hit → refreeze in 0.33 s; freeze 1.3 s → 80% uptime solo, about 100% with 2+ sources | Design (systems: §4 rule) |
| 2 | Blocker | Combust loop via cloud/pool ticks scales with density | Each tick is a root and matches the 0.5 s cooldown; 8–15 neighbours × 2/s × 4.5–9 dmg = 75–270 DPS per enemy with no input | Design (systems: per-victim cap) |
| 3 | High | Flat burn is weapon-independent and saturates | 20 DPS per enemy at ≥1.7 hits/s; Flare fallback 1.45×; Thermal-filled SMG 1.83×; filled Bone Saw 6.75× crowd | Number model (data: snapshot from hit) |
| 4 | High | Incinerator pack DPS | 3.75 × 10 × 5 + 100 burn ≈ 290 DPS ≈ 12× SMG at T1 | Number |
| 5 | High | Overclocked dash hover | 1–2 heat weapons build 6–18% heat per 90 f dash; shed 10–20% → permanent max bonus | Number (+ drone-heat conflict: design) |
| 6 | Medium | Flare 15–18 too high once burn counts | 2.2× aimed, 2.7× with mark; M0's 6 is already 1.33× | Number |
| 7 | Medium | Elite HP ×2–3 stacked with armored | Armored elite Brute about 1,050 raw EHP at 1P (+160 with bubble) | Number |
| 8 | Medium | Bulwark slower than hasted cap | 6 × 0.85–0.92 = 5.1–5.5 u/s vs 5.4 | Number |
| 9 | Medium | Shield projector threat cost | +100–200 EHP of bubbles on a mixed pack for 5–7 threat | Number |
| 10 | Medium | Explosive/Bloater burst grace 12 f | Burn ticks every 6 f → staggered deaths → up to 5 bursts/s | Number |
| 11 | Low | Tier count scalers above curve | Tesla T4 pack = 5.6× T1; Bone Saw T4 single = 3.6–4.2× T1 | Number |
| 12 | Low | Coilgun from a Cryo-filled Railgun self-Shatters | §3.3 rule 5 vs "the recipe decides" | Design (systems) |

## Worst combos (ranked)
| # | Combo | Worst case | Proposed limit |
|---|---|---|---|
| 1 | **Freeze-lock**: Cryo Failure fills on SMG / Bone Saw / drones (or 2+ Cryo players) + any Shock (Tesla, Prod) | Crowd held frozen about 80–100% of the time; Shatter every 0.5 s per target | **Re-freeze lockout 90–120 f** after a freeze ends, also started when Shatter consumes the freeze (chill still slows). Freeze base 60 f; **freeze threshold 5** (= stack cap). Gives 36–42% uptime and about 1 Shatter per 2–2.5 s per target |
| 2 | **Spore Pod / Acid pools + any Thermal: Combust loop** | Self-sustaining for the cloud's life; N² explosion damage in packed 4P crowds | **Each enemy takes Combust explosion damage at most once per 0.5 s** (strongest; shared across players). **Burn applied by a Combust spread doesn't check reactions.** Sim it in a 4P 300-enemy pack once Issue 13 lands |
| 3 | **Incinerator (+ Acid Sprayer self-Combust, + Overclocked rate)** | About 290 DPS T1 pack, ×1.3 under heat, Combust on every target at cooldown | Incinerator 2.5–3 dmg, pierce 3; Acid 2.5–3 dmg, pierce 2; burn as a hit snapshot; victim cap from #2. Napalm Lance ≥1.3× the pair's pack eDPS in one slot |
| 4 | **Thermal fill / flat burn on multi-hit weapons** (Thermal Core on Bone Saw / SMG / drones; Flare fallback) | +20 DPS per enemy per weapon-contact, independent of tier and damage | **Burn per stack = 10% (8–12%) of the applying hit's damage per second** (after step 4), cap 5 |
| 5 | **Overclocked + 1–2 heat weapons + drones** (dash hover) | Permanent +40–60% rate on 4 weapons with no vents | **Dash shed 5–8%** heat. **Drone/aura/mine cycles build heat** (as rule 1 already says). Re-check if M2 adds a 2nd dash charge |

Watch, not top 5: armored elite Brute in a projector bubble vs a no-shred team. That's 12 s vs a 4×T1 loadout at 1P and is bounded. Intended "bring shred" pressure; fine at W4+ with T2 weapons.

## Recommended shared tier damage curve
**Per-hit damage ×1.0 / 1.5 / 2.2 / 3.0 (T1–T4); attack rate flat across tiers.**
- **Why:** it sits between the two drafts (×1/1.5/2.1/2.8 and ×1/1.6/2.4/3.5). A T4 is worth 0.375 of its 8 T1 copies, so combining is a slot trade, not a raw-power gain, and leaves headroom for stats and mutations (step-3 additive pool).
- **Count scalers** (pierce, arcs, saws, targets, radius) add at most +1 per tier. A weapon that has one must keep its **T4 pack eDPS within 3.0–3.6× its T1**. Lower its damage steps if needed (e.g. Bone Saw ×1/1.5/1.5/2.0 with 2/2/3/3 saws; Tesla arcs 3/3/4/5).
- **DoT stacks** snapshot the hit, so they follow the curve automatically.

## Recommended changes
| Target | Current | Proposed range | Reason | Metric that confirms it |
|---|---|---|---|---|
| Re-freeze lockout (normal enemies) | none | 90–120 f; Shatter starts it | caps freeze uptime ≤ 45% | freeze uptime per enemy ≤ 45% (sim log), 1P and 4P |
| Freeze threshold / base duration | undefined | 5 stacks / 60 f | Cryo Failure's +1 then saves 2 hits, not half | time-to-freeze per weapon in the bench |
| Burn per stack | flat 4/s | 8–12% of the applying hit per second | weapon-independent saturation | Thermal share of total damage ≤ 35% in Thermal builds |
| Combust victim cap | none | 1 explosion hit per enemy per 0.5 s | N² in packs | Combust DPS per enemy flat as density doubles (sim) |
| Flare Pistol damage | 15–18 (M0: 6) | 14–16 with snapshot burn; 10–12 if burn stays flat | 1.9× target incl. burn; fallback ≈0.95 | aimed / fallback eDPS on the aim bench |
| Incinerator dmg / pierce | 3.5–4 / 5 | 2.5–3 / 3 (+1/tier, max 6) | 12× SMG in packs | per-wave damage share vs other slots ≤ 1.5× median |
| Acid Sprayer dmg / pierce | 3–4 / 3 | 2.5–3 / 2 (+1/tier) | cone *h* is high | same |
| Railgun charged multiplier | ×1.0–1.2 | ×1.0–1.1 | ×1.2 = 2.25× before pierce | aim bench h=0.7 eDPS ≈1.3 |
| Overclocked dash shed | 10–20% | 5–8% | hover with 1–2 weapons | time spent ≥ 85% heat ≤ 50% of a wave |
| Elite HP × | 2–3 | 2.0–2.5 | armored stacks on top | elite TTK ≤ 6 s vs the team's median loadout at W4 |
| Armored trait / cap | +8–12, cap 20 | +6–10 (8), cap 15 total | 50% max | same |
| Bulwark move speed | −8 to −15% | −5 to −8% (or haste cap 85% = 5.1 u/s) | hasted elites outrun it | Bulwark hits taken from hasted elites vs others |
| Bulwark armor | +5 to +10 | +5 to +7 | intent 20–30% at k=15 | damage taken W1 vs Baseline −25 ±5% |
| Combined player DR (armor × Threat DR) | unclamped | clamp 65–70% (dodge separate) | late Bulwark reaches 69% + dodge | late-wave Bulwark damage taken > 0 |
| Shield projector | cost 5–7, 6 targets | cost 7–9, or 4 targets (3–5) | EHP per threat | wave stall time with a projector |
| Burst grace (Bloater, explosive) | 12 f | 30 f | staggered DoT deaths | burst damage taken per mass-death event ≤ 2 bursts |
| Sniper drone threat | 4–6 | 3–5 | 6 HP per threat | — (low priority) |
| Tesla arcs per tier | 3→6 | 3/3/4/5 | T4 pack 5.6× | tier curve check |
| Bone Saw damage steps | ×1.4–1.5/1.7–1.9/2.4–2.8 | ×1.0/1.5/1.5/2.0 (saws 2/2/3/3) | saw jump above curve | same |

## Routed to designers
- **systems-designer:** re-freeze lockout (§4); Combust per-victim cap, and spreads that don't check reactions (§4.2); burn as a hit snapshot (status data model); zone ticks as root events (§3); a filled element vs the recipe's elements in fusion (Coilgun); a combined DR clamp (§5.1); drones building heat (Overclocked vs attack-drone).
- **combat-designer:** cone numbers; tier count scalers; jolt chain numbers (proposal: 1 jump, 2.5 u, 30–50% of the hit); burst grace; corrode shred (proposal: 2–3 armor per stack).
- **difficulty-designer:** elite HP ×; target TTK bands (proposal: fodder ≤ 1 s vs one T1 auto; tanks 2–4 s vs a full loadout; elites ≤ 6 s vs a median loadout); projector threat cost.

## Raw tables / charts
| Weapon (T1) | Single ×SMG | + flat burn | + snapshot burn | Fallback (flat / snap) | Pack ×SMG |
|---|---|---|---|---|---|
| Railgun | 1.88 | — | — | 0.84 | 5.6 (lane of 3, h=1) |
| Flare 16.5 | 1.38 | 2.21 | 1.72 | 1.45 / 0.96 | — |
| Flare 6 (M0) | 0.50 | 1.33 | 0.62 | 1.06 / 0.35 | — |
| Cryo Grenade | 0.86 | — | — | 0.39 | 2.2 |
| Cattle Prod | 1.08 | — | — | — | 1.1 |
| Bone Saw | 0.67 | — | — | — | 3.0 |
| Spore Pod | 0.38 | — | — | — | 1.2–1.8 (sim) |
| Acid Sprayer | 1.46 | — | — | 0.66 | 4.4 |
| Incinerator | 1.56 | 2.40 | 1.64 | 1.54 / 0.78 | 12.0 |
| Attack Drone | 0.86 | — | — | — | 0.9 |
| Tesla Coil | 0.50 | — | — | — | 1.5 |
| Cryo Mine Layer | 0.31 | — | — | — | ≈1.0 |

Freeze uptime (Cryo Failure SMG, 1.3 s freeze) by lockout:
| Lockout | Uptime |
|---|---|
| 0 f | 80% |
| 60 f | 49% |
| 90 f | 42% |
| 120 f | 36% |

Overclocked heat gained per 90 f dash cooldown at +50% rate:
| Heat weapons | Heat gained |
|---|---|
| 1 | 5.6–9% |
| 2 | 11–18% |
| 3 | 17–27% |
| 4 | 22–36% |
