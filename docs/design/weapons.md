# Weapons

Status: Draft (section "Plain shot vs hand shot": **Approved** (user, 2026-12-04)) · Owner: combat-designer · Last updated: 2026-12-29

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
| Safety | covers you while you dodge | when idle, fires its **plain shot** at **−55% rate**: no burst, no unique effect; fast ones fire it as paired volleys (`combat-and-controls.md` "third pass") |

### Plain shot vs hand shot (Q-165 (b); Status: Approved (user, 2026-12-04) · Last updated: 2026-12-04)
The idle fallback fires the **plain shot**; the **burst** and the **unique effect** need hand aim. The element status always applies. State machine, cues and data: `combat-and-controls.md` "Aimed vs idle fallback, third pass". "Built" = in `game/` on 2026-11-24.
| Weapon | Plain shot (idle fallback) | Hand shot: burst + unique effect | Built? | Issue 23 change (data key) |
|---|---|---|---|---|
| **Railgun** | uncharged instant beam at the lock, stops at the first enemy, ×1.0, every 133 f, thin grey-edged streak | beam along the aim, **pierces to 5 enemies**, ×1.05, every 60 f, 3 f hit-stop, laser sight | yes (`unchargedPierce` 0, `chargedPierce` 4, `chargedDamageScale` 1.05) | presentation only: the laser fills over the last 40 f of the cooldown (`aimState.chargeFillFrames`). A real sim charge stays `TBD:` |
| **Flare Pistol** | flare at the lock, burn only, pairs 6 f apart (`fallback.volley` 2) | 2/s along the aim, burn **+ mark** (`status/mark`, halo + tag sound) | yes (`effects[].if.aimed`) | channels only (reticle on the first enemy on the line) |
| **Cryo Grenade** | lob onto the lock's spot, burst + chill, **only targets in line of sight**, every 147 f | lob to the aim point (**over cover**), **flash-freeze core** +1 chill within 0.9 u, landing + core ring in flight | core yes; **sight rule no** | `delivery/lob` `fallbackNeedsSight` (bool, default true) |
| **Incinerator** | **narrow jet** at the lock: `fallbackHalfAngleDegrees` 6, `fallbackTargets` 2 (proposal), 4.5 pulses/s in pairs | **wide 28° cone, 3 targets** (pierce), 10 pulses/s | **no**: fallback fires the full cone | `delivery/cone` `fallbackHalfAngleDegrees` (4–10), `fallbackTargets` (1–3); balance-analyst sets the final pair against the trap line |
| **Acid Sprayer** | **thin stream** at the lock: 5°, 1 target (proposal), no pools, pairs | 20° cone, 2 targets, **friendly pools** every 10 pulses | pools gated yes; **cone no** | same cone keys |
| **Napalm Lance** (Evolved, `mode:aimed`) | jet 4°, 2 targets (proposal), **Toxic only** | 7° lance, 6 targets, **Toxic / Thermal alternation** (self-Combust) | alternation gated yes; **cone no** | same cone keys; Evolved spec owner updates `content/evolved/napalm-lance.md` |
| Coilgun, Shatter Baton, Cryoflare Beacon (hybrid) | the auto part, full rate (no fallback penalty) | adds the aimed part (charge beam / slam / flare) | yes | Live/Idle cues only; no pattern change |

New aimed weapons declare their plain shot by data alone: a cone gets the jet defaults (6°, 1 target), a lob gets the sight rule, a beam sets `unchargedPierce`, and unique effects use `if.aimed`. **Lint ask (Issue 11, tech-architect):** warn when a `mode:aimed` weapon's hand shot and plain shot are identical (no `if.aimed` effect and no delivery fallback key differs).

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
| Fallback volley (M3 C10) | weapon data `fallback.volley` (default 1) and `fallback.volleyGapTicks` (default 6): on fallback, `mode:aimed` weapons with volley 2 fire pairs 6 f apart at the same average rate. Slice: Flare Pistol, Incinerator, Acid Sprayer = 2. Rule: a weapon whose fallback interval is ≤ 90 f gets 2; slower ones stay 1 (a 4 s gap reads as broken) |
| Aim-state changes mid-cycle (G08) | the remaining cooldown rescales by the rate ratio (fallback → by hand × 0.45, back ÷ 0.45); if grace ends mid-charge the charge is lost and an uncharged fallback shot follows (`combat-and-controls.md`) |
| Thrown / knocked enemies | Gravity Gun throws, Sledge lanes and similar effects **damage the enemies they hit**, credited to the player (it's a player effect, not an enemy attack; `enemies.md`) |

## Roster and fusion plan to 1.0 (Status: Proposed · 2026-12-29 · Q-210)
**All three batches are built** (user 2026-12-29: "Build batch 1", "Work on next batch", "Start batch 3"): 24 base weapons and 24 fusions, the 1.0 minimum. Measurements: `docs/balance/2026-12-29-weapon-batch-1.md`, `-2.md` and `-3.md`. The designs still wait for a playtest and the user's approval.

From 15 base weapons and 9 recipes to the 1.0 minimum of 24 and 24 (Q-160 (b)). Built and measured one batch at a time; the user approves each batch first. Names are working titles. The rest of the 30-weapon slate below stays for updates after 1.0.

### New base weapons (9)
| Batch | Weapon | `mode:` | `family:` | `element:` | What it does | New mechanic |
|---|---|---|---|---|---|---|
| 1 | **Revolver** | aimed | firearm | — | one heavy shot; by hand it ricochets to a second enemy | none (`verb/bounce-hit`) |
| 1 | **Eel Lash** | aimed | bio | shock | a long, wide whip crack; jolt chains through the pack | none (`delivery/cone`) |
| 1 | **Plasma Cutter** | auto | melee | thermal | very fast cuts on the nearest enemy that stack burn | none (`delivery/strike`) |
| 2 | **Frost Harpoon** | aimed | melee | cryo | spears a line of enemies and yanks them to you, chilled (merges the slate's Harpoon and Cryo Lance) | pull |
| 2 | **Auto-Turret** | auto | tech | — | plants a gun that holds a spot, and follows once you've moved on | placed gun |
| 2 | **Needle Gun** | auto | firearm | toxic | fast needles that pass through and weaken | none |
| 3 | **Leech Swarm** | auto | bio | — | leeches jump on enemies and feed you health | latching summon |
| 3 | **Gravity Gun** | aimed | tech | — | drags a pack into one ball at the aim point | pull to a point |
| 3 | **Fumigator** | auto | tech | toxic | leaves a gas trail where you walk (replaces the slate's Rust Drone, a third drone) | trail |

### New recipes (15)
| Batch | Evolved | Parents | `mode:` | `element:` | What it does |
|---|---|---|---|---|---|
| 1 | **Sunlance** | Railgun + Flare Pistol | aimed | thermal | a beam that burns and marks everyone on the line |
| 1 | **Permafrost Mortar** | Acid Sprayer + Cryo Grenade | aimed | toxic + cryo | a lobbed bomb that chills, then leaves acid: Frostbite by itself |
| 1 | **Arc Saw** | Bone Saw + Cattle Prod | auto | shock | circling saws that chain lightning into the pack, and throw it a little further |
| 1 | **Crop Duster** | Attack Drone + Spore Pod | auto | toxic | a drone that drops spore clouds on the crowd |
| 1 | **Dragon's Breath** | Auto-Shotgun + Plasma Cutter | auto | thermal | short-range fire blasts |
| 1 | **Stormshot** | Revolver + Eel Lash | aimed | shock | one heavy round that bounces and chains lightning |
| 2 | **Whaler** | Revolver + Frost Harpoon | aimed | cryo | the harpoon skips between enemies and drags them together |
| 2 | **Trapline** | Frost Harpoon + Cryo Mine Layer | hybrid | cryo | mines lay themselves; you yank enemies onto them |
| 2 | **Tesla Tower** | Tesla Coil + Auto-Turret | auto | shock | a planted tower that zaps everything near it |
| 2 | **Viper** | Security SMG + Needle Gun | auto | toxic | fans of piercing needles |
| 3 | **Storm Well** | Eel Lash + Gravity Gun | aimed | shock | pulls a pack into a ball, then lightning runs through it |
| 3 | **Vacuum** | Gravity Gun + Fumigator | hybrid | toxic | gas trail always; you pull enemies into it |
| 3 | **Backdraft** | Plasma Cutter + Fumigator | auto | toxic + thermal | the trail you leave blows up behind you (Combust) |
| 3 | **Parasite** | Leech Swarm + Needle Gun | auto | toxic | what the needles kill hatches leeches |
| 3 | **Leech Nest** | Leech Swarm + Auto-Turret | auto | — | a planted nest that keeps hatching leeches |

### Coverage at 24 and 24
| Check | Result |
|---|---|
| Partners | every base weapon has exactly 2 (a test checks it) |
| Families | firearm 7 · melee 6 · bio 5 · tech 6 |
| Modes (base) | 14 auto / 10 aimed |
| Modes (Evolved) | 11 auto / 7 aimed / 6 hybrid (a quarter; guideline: a third or fewer) |
| Elements (base) | thermal 3 · cryo 3 · shock 3 · toxic 4 · none 11; each has an auto and an aimed weapon and at least 3 families. Today thermal has no auto and shock has no aimed weapon; batch 1 fixes both |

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

### Element identity: one verb each (M3 C13 / F24; Proposed)
F24: "Elements need a little more fleshing out to feel more intuitive/useful." What the M3 build shows the player:
- **Statuses blend into one tint.** The enemy shader averages the colors of every status it holds, so burn + corrode reads as olive, not "two elements primed". The per-element looks in the style guide (§5, §10) aren't built yet.
- **Every reaction looks and sounds the same:** one generic ring in a blended color for 0.4 s, one shared cue and no name. The style guide §9 shapes aren't built yet.
- **Reaction damage follows the triggering hit**, so fast, low-damage triggers make tiny payoffs: an Incinerator tick (2.7) triggers a Combust for ≈ 2 damage, a Tesla arc (6) a Shatter for 12.
- **Two verbs do nothing on most slice enemies.** Corrode's job is armor shred and Thermal shock's is armor break, but only the Brute (5) and armored elites have armor.
- **The slow is too small to see:** chill is −7% per stack.

Each element gets **one verb** the player can say out loud, one job against enemies, and one read on the enemy:
| Element | Verb | What it does (player line, `elements.json` `blurb`) | Job (which enemies) | Read on the enemy (art, style guide §5) |
|---|---|---|---|---|
| Thermal | **Burn** | "Burns: damage over time that stacks to 5." | high-HP targets; keeps hurting while you dodge | flames climb from the feet; taller with stacks |
| Cryo | **Freeze** | "Slows; 5 stacks freeze it and cancel its attack." | chargers and wind-ups (Lunger, Brute): a freeze breaks a telegraph | frost on the top surfaces; ice shell when frozen |
| Shock | **Chain** | "Each hit arcs to 2 nearby enemies." | packs | yellow strobe + jitter; visible arcs |
| Toxic | **Weaken** | "Weakens: +3% damage taken per stack, and melts armor." | armored enemies, elites, bosses; it helps the whole team | darkened body, green drip |

**Readability requirements** (combat asks; art-director and ui-ux own the looks):
| # | Requirement | Value |
|---|---|---|
| R1 | Statuses are **layered, never averaged**: two statuses on one enemy are both visible | 4 shader channels (burn, chill, jolt, corrode = stacks ÷ max, chill 1.0 = frozen), per style guide §15 |
| R2 | Stack count reads at 1 / 3 / 5 | intensity steps, not hue |
| R3 | Each reaction has its **own shape and sound**, plus its **name** | shapes: style guide §9; name popup 36 f (feel budget, `combat-and-controls.md`); one cue per reaction ID |
| R4 | Reaction damage numbers stand out | 1.3× size, in the reaction's color pair |
| R5 | Shop and detail cards show the element **glyph + verb** ("Thermal · Burn") | `elements.json` `verb`, `blurb` (ui-ux) |

**Number proposals** (combat side; the status and reaction rows are systems-designer's data, `interactions.md` §4.9, so these need their OK before they're built):
| Row | Today | Proposal | Why |
|---|---|---|---|
| Chill `slowPerStack` | 0.07 | **0.10** (range 0.08–0.12) | −7% isn't visible. 4 stacks during the lockout = −40%: clearly slowed, still not a near-stop (floor 0.5× and boss cap 0.3 unchanged) |
| Jolt chain `jumps` / `damageShare` | 1 / 0.4 | **2 / 0.3** | two arcs read as "chain". Total chain damage 0.4 → 0.6 of the hit in packs (+14% for a shock weapon in a pack); 0 change on a lone target |
| Corrode | shred 2/stack + 0.04 DoT | **+ `vulnerabilityPerStack` 0.03** (5 stacks = +15%, into the vulnerability pool, cap +60%) | gives Toxic a verb that works on every enemy and on bosses, and makes it a team element (allies cash in). **Rule change: systems + balance** |
| Thermal shock `damageFraction` | 0.5 | **1.0** (range 0.8–1.2) | its armor break is invisible on 0-armor enemies, so the burst has to be the payoff. Still below Shatter (2.0, needs a freeze) |
| Reaction damage base | the triggering hit after step 4 | **max(that, `reactionBaseFloor` 10 × the triggering slot's tier damage)** | fast or zone triggers (Incinerator 2.7, Acid 2.7, Spore tick 4.5, Tesla 6) make payoffs worth noticing; Railgun, Flare, Grenade are unchanged. The per-target 0.5 s cooldown and per-victim blast cap still bound it. **Formula change: systems + balance** (watch the Spore + Incinerator Combust loop, §8) |

Burn, Combust, Overload, Conduct, Frostbite and Shatter numbers stay. Conduct gets better for free: it now spreads Weaken.

| Element | Status on hit | Combat-side number proposals (status rows are systems' data) | Lab flavor |
|---|---|---|---|
| Thermal | burn (DoT) | **hit snapshot**: `dotFraction` **0.10** (range 0.08–0.12) of the applying hit after step 4, per stack per second; cap 5, 180 f (§4.6, §4.9) | incinerators, plasma |
| Cryo | chill → freeze at `freezeAt` (§4.4) | slow per stack: §4.4; proposal **0.10** (above) | coolant, liquid nitrogen |
| Shock | jolt (chains to nearby) | chain: **2 jumps** (was 1), 2.5 u, **30%** of the hit (was 40%), coefficient ×0.5; chain hits don't react (Volt 3 lifts it) | tesla, stun tech |
| Toxic | corrode (weaken, armor down, DoT) | shred **2** armor per stack (range 2–3; cap 5 stacks, floor 0) plus a **0.04** `dotFraction` snapshot DoT (0.03–0.05) (§4.6, §4.9); proposal **+3% damage taken per stack** (above) | acids, pathogens |

| Combo | Reaction | Effect (draft) |
|---|---|---|
| Cryo + Shock | **Shatter** | big burst on frozen targets |
| Thermal + Toxic | **Combust** | explosion that spreads burn |
| Shock + Toxic | **Conduct** | corrosion jumps along shock chains |
| Thermal + Cryo | **Thermal shock** | burst + armor break (proposal: burst 0.5 → 1.0, above) |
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
- C13 number proposals (chill 0.10, jolt 2 × 0.3, Weaken 3%/stack, Thermal shock 1.0, reaction floor 10) wait on systems-designer and a balance pass.
- At 1P a reaction needs two element sources (two element weapons, or a serum fill). Systems-designer to consider whether the early shop should nudge a second element (Q-076 rule).
- Overload and Frostbite still need a paper test.
- Balance confirms the eDPS table and hybrid power. Art confirms the element shapes.
- Balance check: the lowered damage steps leave T4 single target at 1.4× (Acid), 1.8× (Incinerator) and 2.1× (Tesla) of T1. If those read as dead upgrades, the alternative is slower count growth (e.g. +1 only at T3 and T4) with steeper damage.

## Review notes

**Revision 2026-11-24 (N1 Issue 1, Q-165 (b)):** new "Plain shot vs hand shot" table (Proposed): per aimed weapon, the idle plain shot vs the hand burst + unique effect, what's built, and the Issue 23 data keys (`delivery/cone` `fallbackHalfAngleDegrees` / `fallbackTargets`, `delivery/lob` `fallbackNeedsSight`). Safety row points to the third pass. Lint ask for Issue 11.

**Revision 2026-11-13 (M3 playtest C10 + C13, approved for build):** Fallback volley row (`fallback.volley`, slice Flare / Incinerator / Acid = 2). New "Element identity: one verb each" section: Burn / Freeze / Chain / Weaken, readability requirements R1–R5 (layered statuses, a shape, sound and name per reaction, glyph + verb on cards), and number proposals for systems-designer (chill 0.10, jolt 2 jumps × 0.3, corrode +3% damage taken per stack, Thermal shock 1.0, reaction base floor 10 × tier). Review note left in `interactions.md`.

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

**2026-11-16, main session (M4 playtest F9, `docs/playtests/2026-11-16-m4-debrief.md`):** the user said the text that appears when effects land on enemies isn't needed ("show don't tell"). The floating reaction names from "Element identity" R-rules (name per reaction, ×N merge) are removed from the client. Each reaction now reads only from its burst shape and colour (M6 B5 r2) and its sound. For combat-designer: update R1–R5 to drop the name requirement, or bring it back as an accessibility option if you want it.
- **2026-11-17 (build-legibility session, Q-141 decided (a)):** each base weapon gets **2 fusion partners** at launch, so recipes ≈ base weapons: **~30 Evolved** with Q-049's ~30 base weapons (up to ~40 if the base pool grows; TBD in `progression.md` Content math), not ~35–45. The "≈35–45 Evolved" line changes. Owner to update the body.
