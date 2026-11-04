# Weapons

Status: Draft · Owner: combat-designer · Last updated: 2026-11-04

Units and frame conventions: `combat-and-controls.md`. Numbers are proposals; real values go in data (ADR-0003).

## Direction (decided)
- **Four families** (`family:firearm`, `family:melee`, `family:bio`, `family:tech`). Each sets which family damage stat applies (`characters.md`).
- Every base weapon is **`mode:auto` or `mode:aimed`** (Q-005). Auto + aimed fusions are **`mode:hybrid`** (Q-015).
- **Aimed weapons get burst damage and unique effects**, not weak points (Q-035).
- **4 elements:** `element:thermal`, `cryo`, `shock`, `toxic` (Q-040). At most one per base weapon.
- **4 base slots**; some characters have more or fewer. Fusion frees a slot.
- **About 30 base weapons at launch** (Q-049) → ≈35–45 Evolved weapons.
- **No reloads.** Weapons run on cooldowns and **keep firing during a dash**. Dash attacks come only from `trigger:on-dash` mutations (proposal).

## Tags every weapon declares (shared vocabulary)
| Namespace | Weapon values | Notes |
|---|---|---|
| `mode:` | `auto`, `aimed`, `hybrid` | Hybrid counts as both modes for mutations, at half strength each (proposal) |
| `family:` | `firearm`, `melee`, `bio`, `tech` | Family = theme + damage stat. **Not** how it hits |
| `delivery:` | `projectile`, `beam`, `area`, `strike`, `summon`, `deployable` | `strike` = close-range hit. So the melee-family Harpoon is `delivery:projectile`, and the tech-family Gravity Gun is `delivery:beam`. A base weapon carries a second `delivery:` only when both are real (Cryo Grenade: `projectile` + `area`; `interactions.md` §1) |
| `element:` | one of four, or none | Evolved weapons may carry two if their recipe keeps both. The element's status is implicit (no tag, no verb; `interactions.md` §4.3) |
| `effect:` | e.g. `pierce`, `status`, `aura`, `support` | `pierce` is the only unique-effect tag so far. `status` = an **explicit extra** status only (e.g. the Flare Pistol's `status/mark`, §4.5), never the element's own. Charge, ricochet, lob, pull and knockback are mechanics, not tags |
| `tier:` | `1`–`4`, `evolved` | |

## Aimed vs. auto: the trade-off
| | Auto | Aimed |
|---|---|---|
| Attention | none | right stick (or RT focus, or LMB) |
| Damage profile | steady, spread across targets | **higher burst** per shot |
| Effects | standard | **1–2 unique effects** from: pierce · charge · ricochet · knockback lane · pull · lob over cover · mark |
| Safety | covers you while you dodge | when idle, falls back to **−55% rate** with no unique effects |

### eDPS targets (proposal; balance-analyst confirms with the aim bench)
Relative to an auto of the same tier (= 1.00). Hit efficiency *h* = damage landed by hand ÷ damage auto targeting would land.
| Use | *h* | Aimed eDPS | Reads as |
|---|---|---|---|
| Idle (fallback) | auto targeting at 0.45× rate | **≈ 0.85** | a fair, slightly weaker "chill" choice |
| Low skill | 0.5 | **≈ 0.95** | beats idling; about par with an auto |
| Median | 0.7 | **≈ 1.30** | clear reward (+25–40%) |
| High | 0.9 | **≈ 1.70** | big reward, paid for in attention |

This implies a paper DPS of **≈1.9× an auto's**. Aiming beats idling at every *h* above 0.45. Unique effects (pierce multi-hits, charge) come on top, and only when aimed. **Guard:** high-skill aimed DPS mustn't make autos pointless in 4-player crowds. Coverage and safety are what autos are for, so balance checks eDPS per wave, not against a single target.

### Hybrid (Evolved only)
Fires its auto part all the time (no fallback penalty). Aiming **adds** the aimed bonus. Power target: ≈1.3–1.5× one tier-4 weapon, which is less than two separate weapons, but it frees a slot (proposal). Full rules: `combat-and-controls.md`.

## Targeting, range and caps (defaults)
| Item | Rule (proposal) |
|---|---|
| Auto targeting rules | `nearest` (default) · `densest-cluster` · `lowest-hp` · `random-in-range`, set per weapon in data. Only targets on screen |
| Range bands | short ≤ 4 units · mid 4–9 · long 9–16 |
| Summons | **max 6 `delivery:summon` per player** (drones from weapons, implants and character rules together); weapon summons are kept first, extra spawns refresh the oldest mutation/character summon (`interactions.md` §5.6) |
| Deployables | data `deployableCap` per weapon, **default 2** (Cryo Mine Layer **4**), and **8 per player** across all sources. At either cap the oldest runs its data `atCap` behaviour (`detonate` \| `fizzle`; Mine Layer detonates) (§5.6) |
| Summon / deployable stats | the owner's **live** stats at hit time; tag filters match the source weapon's tags; owner-body stats never apply. Each drone shot, aura pulse, pod lob and mine **placement** is an Overclocked attack cycle (builds heat, stops during a vent) (§5.6). Continuous cycles (saw revolution, aura pulse) heat only if they hit ≥ 1 enemy (§5.11) |
| Dropping a weapon (G24) | summons despawn at once; auras stop at once; placed mines, clouds, pools and applied DoT **persist** to their lifetime or wave end, credited by **owner + weapon ID** (never slot index); projectiles in flight finish (`interactions.md` §5.6) |
| Multi-part strikes (G16) | each part (a saw) hits a given enemy at most once per cycle (revolution, swing) (`combat-and-controls.md` Weapon hit rules) |
| Aim-state changes mid-cycle (G08) | the remaining cooldown rescales by the rate ratio (fallback → by hand × 0.45, back ÷ 0.45); if grace ends mid-charge the charge is lost and an uncharged fallback shot follows (`combat-and-controls.md`) |
| Thrown / knocked enemies | Gravity Gun throws, Sledge lanes and similar effects **damage the enemies they hit**, credited to the player (it's a player effect, not an enemy attack; `enemies.md`) |

## Element coverage rule (applied to the ~30 slate)
**Each element has ≥1 auto and ≥1 aimed weapon, across ≥3 families.** The slate below has 16 elemental and 14 neutral weapons. The neutral ones are where element serums fill an element (fill-empty rule, `progression.md`).
| Element | Auto | Aimed | Families |
|---|---|---|---|
| Thermal | Plasma Cutter, Burner Drone | Flare Pistol, Incinerator | 4 |
| Cryo | Nitro Flask, Cryo Mine Layer | Cryo Grenade, Cryo Lance | 4 |
| Shock | Cattle Prod, Tesla Coil | Taser Rifle, Eel Lash | 4 |
| Toxic | Needle Gun, Spore Pod, Rust Drone | Acid Sprayer | 3 |

### Draft slate (30; names are working titles)
| # | Weapon | `family:` | `mode:` | `delivery:` | `element:` | Unique effect (aimed) / job (auto) |
|---|---|---|---|---|---|---|
| 1 | Security SMG | firearm | auto | projectile | — | steady stream at nearest |
| 2 | Auto-Shotgun | firearm | auto | projectile | — | short-range spread |
| 3 | Needle Gun | firearm | auto | projectile | toxic | fast needles, corrode |
| 4 | Railgun | firearm | aimed | beam | — | pierce (`effect:pierce`), charge |
| 5 | Revolver | firearm | aimed | projectile | — | ricochet, big crit |
| 6 | Flare Pistol | firearm | aimed | projectile | thermal | mark (`status/mark`: lit target takes more damage from all players, owner included) |
| 7 | Cryo Grenade | firearm | aimed | projectile, area | cryo | lob over cover, chill burst |
| 8 | Taser Rifle | firearm | aimed | projectile | shock | charge: a tether that chains jolt |
| 9 | Bone Saw | melee | auto | strike | — | orbiting saws |
| 10 | Riot Shield | melee | auto | strike | — | bashes nearest, knockback |
| 11 | Cattle Prod | melee | auto | strike | shock | zaps nearest |
| 12 | Plasma Cutter | melee | auto | strike | thermal | fast cuts |
| 13 | Sledge | melee | aimed | strike | — | knockback lane, charged slam cone |
| 14 | Harpoon | melee | aimed | projectile | — | pull, pierce |
| 15 | Cryo Lance | melee | aimed | strike | cryo | charged thrust, pierce |
| 16 | Spore Pod | bio | auto | area | toxic | cloud on nearest |
| 17 | Leech Swarm | bio | auto | summon | — | leeches latch on, lifesteal |
| 18 | Nitro Flask | bio | auto | area | cryo | chill puddle (friendly zone) |
| 19 | Acid Sprayer | bio | aimed | area | toxic | stream cone, pierce, friendly pool |
| 20 | Incinerator | bio | aimed | area | thermal | flame cone, pierce |
| 21 | Eel Lash | bio | aimed | strike | shock | knockback lane sweep, chains |
| 22 | Tendril Lash | bio | aimed | strike | — | pull (sweep yanks enemies in) |
| 23 | Attack Drone | tech | auto | summon | — | drone shoots nearest |
| 24 | Auto-Turret | tech | auto | deployable | — | placed turret (enemy version is the **Sentry**) |
| 25 | Tesla Coil | tech | auto | area (`effect:aura`) | shock | arcs to the nearest few |
| 26 | Burner Drone | tech | auto | summon | thermal | short flame bursts |
| 27 | Cryo Mine Layer | tech | auto | deployable | cryo | mines in enemy paths |
| 28 | Rust Drone | tech | auto | summon | toxic | corrodes armor |
| 29 | Gravity Gun | tech | aimed | beam | — | pull + throw (thrown enemy hits others) |
| 30 | Laser Designator | tech | aimed | beam | — | mark: your and allies' autos prefer the target |

Totals: 16 auto / 14 aimed. Per family: firearm 8 · melee 7 · bio 7 · tech 8. All five recipe parents in `progression.md` are on the slate.

## Readability: "where are MY bullets?" (reconciled with art)
| Channel | Rule (proposal; art-director and ui-ux confirm) |
|---|---|
| **Core color** | the **element** (neutral = pale off-white) |
| **Owner** | thin **trail or outline** in the player's color, plus the owner-color aim line (`combat-and-controls.md`) |
| **Shape** | codes the **element**, so it reads without color: thermal = teardrop flame · cryo = long crystal shard · shock = zigzag bolt · toxic = round droplet · neutral = slim capsule. Avoid the player markers ● ▲ ■ ◆ |
| **Enemy bullets** | a reserved shape (e.g. hollow ring) and hue that **no player projectile ever uses** |
| **Strike arcs** | element fill with an owner-color edge |
| **Friendly zones** (pools, puddles, Frostbite) | soft or dashed owner-color edge; never the hostile edge style (`enemies.md`) |
| **Global setting** | player-VFX opacity (art), with Q-043 visual settings |

This replaces the earlier per-player tint proposal.

## Elements and reactions (draft; status and cascade rules owned by systems)
Every element hit applies its status implicitly (`interactions.md` §4.3): weapon data sets only `statusStacks` (default 1) and `statusEvery` (default 1); the proc coefficient gates (> 0) but never scales it, and aimed fallback shots still apply it. Freeze threshold, duration and the re-freeze lockout live in §4.4 (`freezeAt` **5**), not here.

| Element | Status on hit | Combat-side number proposals (status rows are systems' data) | Lab flavor |
|---|---|---|---|
| Thermal | burn (DoT) | **hit snapshot**: `dotFraction` **0.10** (range 0.08–0.12) of the applying hit after step 4, per stack per second; cap 5, 180 f (§4.6, §4.9) | incinerators, plasma |
| Cryo | chill → freeze at `freezeAt` (§4.4) | slow per stack: §4.4 | coolant, liquid nitrogen |
| Shock | jolt (chains to nearby) | chain: 1 jump, 2.5 u, 30–50% of the hit, coefficient ×0.5; chain hits don't react (Volt 3 lifts it) | tesla, stun tech |
| Toxic | corrode (armor down, DoT) | shred **2** armor per stack (range 2–3; cap 5 stacks, floor 0) plus a **0.04** `dotFraction` snapshot DoT (0.03–0.05) (§4.6, §4.9) | acids, pathogens |

| Combo | Reaction | Effect (draft) |
|---|---|---|
| Cryo + Shock | **Shatter** | big burst on frozen targets |
| Thermal + Toxic | **Combust** | explosion that spreads burn |
| Shock + Toxic | **Conduct** | corrosion jumps along shock chains |
| Thermal + Cryo | **Thermal shock** | armor break |
| Thermal + Shock | **Overload** (proposal) | EMP burst: brief stun, strips shields |
| Cryo + Toxic | **Frostbite** (proposal) | lingering acid-ice patch (friendly zone) that slows and corrodes |

Statuses, stacking, consumption, the reaction cooldown and cascade limits follow the cross-cutting rules (`interactions.md` §4). A full slot: a strictly stronger damaging stack replaces the weakest (§4.7). **One application fires at most one reaction**, picked by `priority` (Shatter → Overload → Combust → Thermal shock → Conduct → Frostbite; §4.8). Reaction and status numbers (damage fractions, radii, jumps, Frostbite patch) are in §4.9. Elite and boss resists (bosses never freeze → Frosted; elites ×0.5) are one table in `interactions.md` §5.8. Every element and reaction gets its own visual and sound (art, audio).

## Weapon progression
- Tiers 1–4 from the shop; two copies combine into one tier higher.

### Shared tier curve (balance, 2026-11-03 slice sanity report)
| Rule | Value |
|---|---|
| Per-hit damage | **×1.0 / 1.5 / 2.2 / 3.0** of T1 (T1–T4). A T4 is worth 0.375 of its 8 T1 copies: combining trades slots, not raw power |
| Attack rate | **flat** across tiers |
| Count scalers (pierce, arcs, saws, targets, radius) | at most **+1 per tier** (radius: small % steps). One per weapon where possible |
| Pack check | a weapon with a count scaler keeps its **T4 pack eDPS within 3.0–3.6× its T1**, measured with every count saturated (worst case). If not, lower its damage steps |
| DoT stacks | snapshot the hit (`interactions.md` §4.6), so they follow the curve automatically |

Slice weapons that deviate from ×3.0 (all because of a count scaler):
| Weapon | Damage steps | Count | T4 pack × T1 |
|---|---|---|---|
| Railgun | shared | pierce 5 / 5 / 6 / 6 | 3.6 |
| Bone Saw | ×1.0 / 1.5 / 1.5 / 2.0 | saws 2 / 2 / 3 / 3 | 3.0 |
| Tesla Coil | ×1.0 / 1.5 / 1.7 / 2.1 | arcs 3 / 3 / 4 / 5 | 3.5 |
| Incinerator | ×1.0 / 1.3 / 1.6 / 1.8 | pierce 3 / 4 / 5 / 6 (max 6) | 3.6 |
| Acid Sprayer | ×1.0 / 1.2 / 1.3 / 1.4 | pierce 2 / 3 / 4 / 5 | 3.5 |
| Cryo Grenade, Spore Pod, Cryo Mine Layer | shared | radius ×1.0 / 1.0 / 1.04 / 1.08 | ≈ 3.5 |

Cones (Incinerator, Acid Sprayer) sit **below the 1.9× aimed paper target** on purpose: their hit efficiency is far higher than a bullet's.
- **Fusion** (Q-015): specific recipes only, both parents tier 2+, plus a fee. The result is an **Evolved** weapon (`tier:evolved`), which never fuses again. The recipe decides the tags and elements it keeps. Auto + aimed → `mode:hybrid`.
- **Evolved weapons get unique models** (Q-057), plus their own VFX and sound, designed to read as children of both parents.
- **Dual-family Evolved** (e.g. Coilgun: firearm + tech) uses the **higher** of the two family damage stats, never both. It still catches family-filtered mutations from both families.
- **Mutations** change weapons by tag (`progression.md`).

## Weapon spec checklist (`docs/design/content/weapons/<name>.md`)
Fire mode · targeting rule · damage profile · rate · range band · projectile behavior · tags (namespaced) · upgrade hooks · feel (recoil, shake within budget, hit-stop yes/no) · readability (shape, element core, owner trail) · 1–4P notes.

## Open / TBD
- Overload and Frostbite still need a paper test.
- Balance confirms the eDPS table and hybrid power. Art confirms the element shapes.
- Balance check: the lowered damage steps leave T4 single target at 1.4× (Acid), 1.8× (Incinerator) and 2.1× (Tesla) of T1. If those read as dead upgrades, the alternative is slower count growth (e.g. +1 only at T3 and T4) with steeper damage.

## Review notes

### 2026-11-03 whole-design review: **Revise** (full report: `docs/reviews/2026-11-03-whole-design.md`)
- Aimed-vs-auto eDPS target contradicts the −40% fallback at low skill (see combat notes).
- Element coverage: 12 elemental weapons can't fill 4 families × 2 modes × 4 elements; rule proposed: each element gets ≥1 auto and ≥1 aimed across ≥3 families.
- `melee` tag says "no projectile" (harpoon, gravity gun). Projectile color rule: element core color + owner trail (art) vs per-player tint (combat).
- Evolved weapons: VFX-led instead of unique models (Q-057). Dual-family Evolved weapons double-dip family stats (e.g. Coilgun).

**Revision 2026-11-03:** resolved namespaced tags and `delivery:strike`, element coverage applied to a 30-weapon slate (16 elemental), color rule (element core, owner trail, element shapes), eDPS targets rewritten for −55%, unique Evolved models (Q-057), dual-family uses the higher stat, summon cap; still open: balance confirmation of eDPS and hybrid power, art sign-off on shapes, Overload/Frostbite paper test.

### 2026-11-03 systems-designer (M1 Issue 1, registration; `interactions.md` §4.4, §5.6, §9)
- **Deployable cap:** "max 2 per weapon; the oldest is replaced" should become: per-weapon data `deployableCap` (default 2; Cryo Mine Layer 4), a **per-player cap of 8**, and a data `atCap` behaviour (`detonate` | `fizzle`; Mine Layer detonates). Please align the Deployables row (combat-designer).
- **Freeze threshold** now lives in `interactions.md` §4.4 (`freezeAt` 5, range 4–5; 60–120 f; global re-freeze lockout), not here; the Cryo row "chill → freeze at stacks" can point there.
- Base weapons may carry a second `delivery:` only when both are real (Cryo Grenade `projectile`+`area`); slate row #7 can add `area`.
- Boss/elite resists: one aligned table in `interactions.md` §5.8 (bosses never freeze → Frosted; elites ×0.5).

**Revision 2026-11-04:** systems registration notes applied: Deployables row = `deployableCap` (default 2, Mine Layer 4) + 8 per player + `atCap`; Cryo row points to §4.4 (`freezeAt` 5); slate #7 gets `delivery:area`; resists point to §5.8. Also: shared tier curve section with the slice's count-scaler exceptions; element statuses implicit per §4.3 (`statusStacks`/`statusEvery`); `effect:status` = explicit extras only; mark = `status/mark`, all players; summon/deployable live stats and heat row; jolt chain and corrode shred proposals in the element table (QA G22 data gap, combat side); spec-path typo fixed. No qa-lead note was on this doc; QA gaps G03, G08 and G24 are left as TBD lines.
**Revision 2026-11-04 (gaps):** applied QA gap decisions G01, G03, G04, G06, G08, G16, G22, G24: burn snapshot 0.10, corrode shred 2 + 0.04 DoT, pointers to §4.7–§4.9, aim-state rescale, saw hit rule, drop rules.

### 2026-11-04 systems-designer (M2 Issue 1: Evolved specs)
- The 6 Evolved specs are in `docs/design/content/evolved/` (Proposed). I own the recipe/tag side; each spec ends with **feel questions for you** in its Review notes (hybrid auto-part aim direction, Shatter Baton slam shape, Napalm Lance stream width and alternation VFX, Cryoflare Beacon `deployableCap` 2 vs 4, Gunship leash).
- Proposed Evolved power target for all: per-wave eDPS ≈ 1.3–1.5× the stronger parent at T4, one slot (extends the Hybrid paragraph above to auto/aimed Evolved weapons). New rule options: elements **split by part** (Shatter Baton jabs Shock / slams Cryo; Cryoflare flares Thermal / mines Cryo) and a single-element fallback (Napalm Lance: Toxic only) (`interactions.md` §5.4).
- Shatter Baton drops the Cryo Grenade's `family:firearm`; Napalm Lance changes `delivery:area` → `beam`; Coilgun drops `delivery:area` and `effect:aura`.
